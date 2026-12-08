#!/usr/bin/env python3
"""Texture import must keep the alpha channel the original UE2 material chain reads.

The editor binder "Fix water / translucent" (L2InterludeMaterialBinder.FixTranslucent) used to set
TextureImporter alphaSource = None on every texture bound to a Shader with ZWrite=false + Opacity,
which also hit foliage, flags, candles, skeletons and corpses: the login lobby ferns rendered as
opaque square cards (#2049).

Rule (one, shared): a texture whose file carries non-trivial alpha (any texel alpha < 250) and
that an original UE2 props chain uses through a material whose output takes alpha as transparency
(Opacity slot, AlphaTest, OB_Masked, a blending OutputBlending / FrameBufferBlending, or a
ColorModifier with AlphaBlend; followed through TexPanner / TexOscillator / Combiner children)
must be imported with alphaUsage 1 (FromInput). alphaUsage 0 (None) on such a texture fails,
naming the texture and the props that need its alpha.

Textures with alpha in the file that no such props chain uses are reported as ambiguous
(--list-ambiguous) and are not required to change.

  python3 scripts/check-texture-alpha-import.py
  python3 scripts/check-texture-alpha-import.py --list-ambiguous
"""
from __future__ import annotations

import argparse
import collections
import re
import struct
import sys
import zlib
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
RES = REPO / "l2-unity/Assets/Resources"
LINE = re.compile(r"^\s*([A-Za-z_]\w*)\s*=\s*(.*?)\s*$", re.M)
REF = re.compile(r"(\w+)'([^']+)'")
ALPHA_USAGE = re.compile(r"^\s*alphaUsage: (\d+)", re.M)
IMAGE_EXT = (".png", ".tga")
ALPHA_CUT = 250


def _png_alpha(data: bytes):
    pos = 8
    idat = b""
    w = h = bd = ct = None
    trns = None
    while pos < len(data):
        ln = struct.unpack(">I", data[pos:pos + 4])[0]
        typ = data[pos + 4:pos + 8]
        chunk = data[pos + 8:pos + 8 + ln]
        if typ == b"IHDR":
            w, h, bd, ct = struct.unpack(">IIBB", chunk[:10])
        elif typ == b"IDAT":
            idat += chunk
        elif typ == b"tRNS":
            trns = chunk
        elif typ == b"IEND":
            break
        pos += 12 + ln
    if ct == 3:
        return trns is not None and any(v < ALPHA_CUT for v in trns)
    if ct not in (4, 6) or bd != 8:
        return False
    bpp = 4 if ct == 6 else 2
    stride = w * bpp
    raw = zlib.decompress(idat)
    prev = bytearray(stride)
    p = 0
    for _ in range(h):
        ft = raw[p]
        p += 1
        line = bytearray(raw[p:p + stride])
        p += stride
        for i in range(stride):
            a = line[i - bpp] if i >= bpp else 0
            b = prev[i]
            c = prev[i - bpp] if i >= bpp else 0
            if ft == 1:
                line[i] = (line[i] + a) & 255
            elif ft == 2:
                line[i] = (line[i] + b) & 255
            elif ft == 3:
                line[i] = (line[i] + ((a + b) >> 1)) & 255
            elif ft == 4:
                pp = a + b - c
                pa, pb, pc = abs(pp - a), abs(pp - b), abs(pp - c)
                pr = a if (pa <= pb and pa <= pc) else (b if pb <= pc else c)
                line[i] = (line[i] + pr) & 255
        if any(v < ALPHA_CUT for v in line[bpp - 1::bpp]):
            return True
        prev = line
    return False


def _tga_alpha(data: bytes):
    idlen, cmap, itype = data[0], data[1], data[2]
    w, h = struct.unpack("<HH", data[12:16])
    bpp = data[16]
    if bpp != 32:
        return False
    off = 18 + idlen
    if cmap:
        clen = struct.unpack("<H", data[5:7])[0]
        off += clen * ((data[7] + 7) // 8)
    n = w * h
    if itype in (2, 3):
        return any(v < ALPHA_CUT for v in data[off + 3:off + n * 4:4])
    if itype in (10, 11):
        p, cnt = off, 0
        while cnt < n and p < len(data):
            hdr = data[p]
            p += 1
            run = (hdr & 0x7F) + 1
            if hdr & 0x80:
                if data[p + 3] < ALPHA_CUT:
                    return True
                p += 4
            else:
                if any(v < ALPHA_CUT for v in data[p + 3:p + run * 4:4]):
                    return True
                p += run * 4
            cnt += run
        return False
    return None


def file_has_alpha(path: Path):
    data = path.read_bytes()
    if data[:8] == b"\x89PNG\r\n\x1a\n":
        return _png_alpha(data)
    return _tga_alpha(data)


def alpha_usage(meta: Path):
    m = ALPHA_USAGE.search(meta.read_text(encoding="utf-8", errors="replace"))
    return m.group(1) if m else None


class PropsGraph:
    def __init__(self) -> None:
        self.objs: dict[str, tuple[Path, dict[str, str]]] = {}
        self.parents: dict[str, list[str]] = collections.defaultdict(list)
        self.tex_users: dict[str, list[tuple[str, str]]] = collections.defaultdict(list)
        for p in RES.rglob("*.props.txt"):
            if p.name.startswith("._"):
                continue
            d = dict(LINE.findall(p.read_text(encoding="utf-8", errors="replace")))
            self.objs[p.name[: -len(".props.txt")].lower()] = (p, d)
        for n, (_, d) in self.objs.items():
            for k, v in d.items():
                for cls, obj in REF.findall(v):
                    cn = obj.split(".")[-1].lower()
                    if cls.lower() == "texture":
                        self.tex_users[cn].append((n, k))
                    else:
                        self.parents[cn].append(n)
        self._memo: dict[str, set[str]] = {}

    def _own(self, n: str) -> set[str]:
        p, d = self.objs[n]
        r: set[str] = set()
        ob = d.get("OutputBlending", "")
        fb = d.get("FrameBufferBlending", "")
        if d.get("Opacity", "None") != "None":
            r.add("Opacity")
        if d.get("AlphaTest", "").lower() == "true":
            r.add("AlphaTest")
        if "OB_Masked" in ob:
            r.add("OB_Masked")
        if any(x in ob for x in ("OB_Translucent", "OB_Modulate", "OB_Brighten", "OB_Darken")):
            r.add("OB_blend")
        if fb and "FB_Overwrite" not in fb:
            r.add("FB")
        if p.parent.name == "ColorModifier" and d.get("AlphaBlend", "").lower() == "true":
            r.add("ColorModifier.AlphaBlend")
        return r

    def need(self, n: str, depth: int = 0) -> set[str]:
        if n in self._memo:
            return self._memo[n]
        self._memo[n] = set()
        r = self._own(n) if n in self.objs else set()
        if depth < 8:
            for pn in self.parents.get(n, []):
                r |= self.need(pn, depth + 1)
        self._memo[n] = r
        return r

    def texture_need(self, tex_name: str) -> tuple[set[str], list[str]]:
        reasons: set[str] = set()
        users: list[str] = []
        for u, slot in self.tex_users.get(tex_name.lower(), []):
            reasons |= self.need(u)
            users.append(f"{u}:{slot}")
        return reasons, sorted(set(users))


def scan():
    g = PropsGraph()
    violations, ambiguous = [], []
    for meta in RES.rglob("*.meta"):
        img = meta.with_suffix("")
        if img.suffix.lower() not in IMAGE_EXT or not img.is_file():
            continue
        if alpha_usage(meta) != "0":
            continue
        if not file_has_alpha(img):
            continue
        reasons, users = g.texture_need(img.stem)
        rel = img.relative_to(REPO).as_posix()
        if reasons:
            violations.append((rel, sorted(reasons), users))
        else:
            ambiguous.append((rel, users))
    return violations, ambiguous


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--list-ambiguous", action="store_true")
    args = ap.parse_args(argv)
    violations, ambiguous = scan()
    for rel, reasons, users in violations:
        print(f"{rel}: alphaUsage 0 but the file has alpha and props need it ({', '.join(reasons)}; "
              f"{', '.join(users[:4])}); set alphaUsage 1 (FromInput)")
    if args.list_ambiguous:
        for rel, users in ambiguous:
            print(f"ambiguous (alpha in file, no props chain uses it as transparency): {rel}"
                  + (f" users: {', '.join(users)}" if users else ""))
    if violations:
        print(f"texture alpha import: {len(violations)} texture(s) lose alpha")
        return 1
    print(f"ok: texture alpha import (ambiguous, not required: {len(ambiguous)})")
    return 0


if __name__ == "__main__":
    sys.exit(main())
