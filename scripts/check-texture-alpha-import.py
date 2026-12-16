#!/usr/bin/env python3
"""Texture import must keep the alpha channel the original UE2 material chain reads.

The editor binder "Fix water / translucent" (L2InterludeMaterialBinder.FixTranslucent) used to set
TextureImporter alphaSource = None on every texture bound to a Shader with ZWrite=false + Opacity,
which also hit foliage, flags, candles, skeletons and corpses: the login lobby ferns rendered as
opaque square cards (#2049).

Rule (one, shared): the props graph is walked as DATAFLOW, not reachability. Every material node
is entered with the set of alpha uses its parent hands down ("demand"); each node class decides
which of its inputs receive which use:

  Shader        Opacity -> Transparency (+ AlphaTest when AlphaTest=true or OB_Masked).
                No Opacity: Diffuse alpha is used when OB_Normal (opacity fallback -> Transparency)
                or OB_Masked / AlphaTest=true (-> AlphaTest). OB_Translucent / OB_Modulate / others
                do not consume texture alpha (translucent uses RGB brightness).
                SpecularityMask -> SpecularMask, SelfIlluminationMask -> SelfIlluminationMask.
                Every other slot (NormalMap, Specular, Detail, ...) does not read alpha.
  FinalBlend    AlphaTest=true -> AlphaTest; FrameBufferBlending FB_AlphaBlend / FB_AlphaModulate /
                FB_Brighten -> Transparency; FB_Translucent and the rest do not consume alpha.
  Combiner      AlphaOperation routes the demand to the real inputs (AO_Use_Mask -> Mask,
                AO_Multiply / AO_Add -> both materials, AO_Use_Alpha_From_Material1/2 -> that one);
                a CombineOperation that blends with the Mask (CO_AlphaBlend_With_Mask,
                CO_Add_With_Mask_Modulation) makes the Mask alpha a CombinerMask.
  ColorModifier AlphaBlend=true adds Transparency; otherwise it passes the demand through.
  TexPanner / TexOscillator / TexRotator / TexScaler / TexEnvMap / MaterialSwitch /
  MaterialSequence / any other modifier: pass the demand to every referenced material.

A texture's alpha class is the union of the uses that reach it: Transparency, AlphaTest,
CombinerMask, SpecularMask, SelfIlluminationMask, or Unused. Import rule: any class except Unused
requires alphaUsage 1 (FromInput) when the file has alpha (any texel < 250); alphaUsage 0 there
fails, naming the texture, its class and the alpha statistics. The statistics are reported only,
there is no percentage cutoff. Unused textures with alpha are listed by --list-ambiguous and never
required to change.

References resolve like the runtime (L2Ue2MaterialApply.PickTexturePath): a qualifier (Pkg.Name)
matches the disk package or a group folder of the candidate, an unqualified reference prefers the
referencing object's own package. A reference that stays ambiguous while an alpha use reaches it
is an error (not guessed).

Second rule: a non-water .mat must not serialize the obsolete generic binder tint
_BaseColor/_Color (0.85, 0.95, 1, 0.55). The water tint belongs to the water material path
(L2Ue2ChainMaterialBind.KnownWaterMaterials, parsed from the C# source); those materials are skipped.

  python3 scripts/check-texture-alpha-import.py
  python3 scripts/check-texture-alpha-import.py --list-ambiguous
  python3 scripts/check-texture-alpha-import.py --table      # class of every alpha texture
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
WATER_CS = REPO / "l2-unity/Assets/Scripts/Fineage.Game/Rendering/L2Ue2ChainMaterialBind.cs"
LINE = re.compile(r"^\s*([A-Za-z_]\w*(?:\[\d+\])?)\s*=\s*(.*?)\s*$", re.M)
REF = re.compile(r"(\w+)'([^']+)'")
ALPHA_USAGE = re.compile(r"^\s*alphaUsage: (\d+)", re.M)
IMAGE_EXT = (".png", ".tga")
ALPHA_CUT = 250
TINT_LINE = re.compile(r"^\s*- (_BaseColor|_Color): \{r: 0\.85, g: 0\.95, b: 1, a: 0\.55\}\s*$", re.M)

TRANSPARENCY = "Transparency"
ALPHA_TEST = "AlphaTest"
COMBINER_MASK = "CombinerMask"
SPECULAR_MASK = "SpecularMask"
SELF_ILLUM_MASK = "SelfIlluminationMask"
UNUSED = "Unused"
CLASS_ORDER = (TRANSPARENCY, ALPHA_TEST, COMBINER_MASK, SPECULAR_MASK, SELF_ILLUM_MASK)


# --------------------------------------------------------------------------- alpha statistics
def _png_alpha(data: bytes):
    """(texels below ALPHA_CUT, texel count, min alpha), or None when the file has no alpha channel."""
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
        # Palette alpha: the palette entries are the statistic (per-texel counts need index decoding).
        if trns is None or not any(v < ALPHA_CUT for v in trns):
            return None
        return (-1, w * h, min(trns))
    if ct not in (4, 6) or bd != 8:
        return None
    bpp = 4 if ct == 6 else 2
    stride = w * bpp
    raw = zlib.decompress(idat)
    prev = bytearray(stride)
    p = 0
    below, lo = 0, 255
    for _ in range(h):
        ft = raw[p]
        p += 1
        line = bytearray(raw[p:p + stride])
        p += stride
        if ft:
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
        alphas = line[bpp - 1::bpp]
        below += sum(1 for v in alphas if v < ALPHA_CUT)
        lo = min(lo, min(alphas))
        prev = line
    return (below, w * h, lo) if below else None


def _tga_alpha(data: bytes):
    idlen, cmap, itype = data[0], data[1], data[2]
    w, h = struct.unpack("<HH", data[12:16])
    if data[16] != 32:
        return None
    off = 18 + idlen
    if cmap:
        clen = struct.unpack("<H", data[5:7])[0]
        off += clen * ((data[7] + 7) // 8)
    n = w * h
    below, lo = 0, 255

    def take(alphas, weight=1):
        nonlocal below, lo
        below += weight * sum(1 for v in alphas if v < ALPHA_CUT)
        lo = min(lo, min(alphas))

    if itype in (2, 3):
        take(data[off + 3:off + n * 4:4])
    elif itype in (10, 11):
        p, cnt = off, 0
        while cnt < n and p < len(data):
            hdr = data[p]
            p += 1
            run = (hdr & 0x7F) + 1
            if hdr & 0x80:
                take(data[p + 3:p + 4], run)
                p += 4
            else:
                take(data[p + 3:p + run * 4:4])
                p += run * 4
            cnt += run
    else:
        return None
    return (below, n, lo) if below else None


def alpha_stats(path: Path):
    data = path.read_bytes()
    if data[:8] == b"\x89PNG\r\n\x1a\n":
        return _png_alpha(data)
    return _tga_alpha(data)


def alpha_usage(meta: Path):
    m = ALPHA_USAGE.search(meta.read_text(encoding="utf-8", errors="replace"))
    return m.group(1) if m else None


# --------------------------------------------------------------------------- props dataflow
Node = tuple  # (disk package, class folder, object name), all lower-case except nothing else


def _disk_package(path: Path) -> str:
    # Resources/Data/<root>/<package>/...; Data/<package>/... (Clock, Effects) has one level less.
    parts = path.relative_to(RES).parts
    return (parts[2] if len(parts) >= 4 else parts[1]).lower()


def _qual_name(ref: str):
    parts = ref.lower().split(".")
    return (parts[0] if len(parts) > 1 else None), parts[-1]


class AmbiguousReference(Exception):
    pass


class PropsGraph:
    def __init__(self) -> None:
        self.props: dict[Node, dict[str, str]] = {}
        self.by_name: dict[str, list[Node]] = collections.defaultdict(list)
        self.tex_by_name: dict[str, list[tuple[str, tuple[str, ...], Path]]] = collections.defaultdict(list)
        for p in RES.rglob("*.props.txt"):
            if p.name.startswith("._"):
                continue
            parts = p.relative_to(RES).parts
            node = (_disk_package(p), parts[-2].lower(), p.name[: -len(".props.txt")].lower())
            self.props[node] = dict(LINE.findall(p.read_text(encoding="utf-8", errors="replace")))
            # StaticMesh / Wind props describe meshes, not materials: they hand nothing down.
            if node[1] not in ("staticmesh", "wind"):
                self.by_name[node[2]].append(node)
        for p in RES.rglob("*"):
            if p.suffix.lower() in IMAGE_EXT and not p.name.startswith("._"):
                groups = tuple(x.lower() for x in p.relative_to(RES).parts[3:-1])
                self.tex_by_name[p.stem.lower()].append((_disk_package(p), groups, p))
        self.uses: dict[Path, set[str]] = collections.defaultdict(set)
        self.users: dict[Path, set[str]] = collections.defaultdict(set)
        self.ambiguous: list[str] = []
        self._seen: set[tuple[Node, frozenset]] = set()
        for node in sorted(self.by_name_nodes()):
            self.enter(node, frozenset())

    def by_name_nodes(self):
        return [n for ns in self.by_name.values() for n in ns]

    # -- reference resolution
    @staticmethod
    def _narrow(cands: list, qual, own_pkg: str, pkg_of, groups_of) -> list:
        if qual:
            hit = [c for c in cands if qual == pkg_of(c) or qual in groups_of(c)]
            if hit:
                return hit
        own = [c for c in cands if pkg_of(c) == own_pkg]
        return own or cands

    def resolve_texture(self, ref: str, owner: Node):
        qual, name = _qual_name(ref)
        cands = self.tex_by_name.get(name, [])
        if not cands:
            return None
        hit = self._narrow(cands, qual, owner[0], lambda c: c[0], lambda c: c[1])
        return hit

    def resolve_material(self, ref: str, owner: Node):
        qual, name = _qual_name(ref)
        cands = self.by_name.get(name, [])
        if not cands:
            return None
        return self._narrow(cands, qual, owner[0], lambda c: c[0], lambda c: ())

    # -- dataflow
    def refs(self, props: dict[str, str], slot: str):
        v = props.get(slot, "")
        return [(c, o) for c, o in REF.findall(v)] if v and v != "None" else []

    def hand(self, owner: Node, ref_class: str, ref: str, demand: frozenset, slot: str) -> None:
        # A "Texture'x'" reference is a texture file first; any other class is a material object.
        if ref_class.lower() == "texture":
            hit = self.resolve_texture(ref, owner)
            if hit:
                if not demand:
                    return
                # One UE texture can ship as both .png and .tga (same package + group + name):
                # that is one identity, and every file of it takes the use.
                if len({(c[0], c[1]) for c in hit}) > 1:
                    self.ambiguous.append(
                        f"{owner[0]}/{owner[1]}/{owner[2]}:{slot} -> Texture'{ref}' is ambiguous "
                        f"({', '.join(sorted(c[2].relative_to(RES).as_posix() for c in hit))})")
                    return
                for c in hit:
                    self.uses[c[2]] |= demand
                    self.users[c[2]].add(f"{owner[2]}:{slot}")
                return
        hit = self.resolve_material(ref, owner)
        if hit:
            if len(hit) > 1 and demand:
                self.ambiguous.append(
                    f"{owner[0]}/{owner[1]}/{owner[2]}:{slot} -> {ref_class}'{ref}' is ambiguous "
                    f"({', '.join('/'.join(c) for c in sorted(hit))})")
                return
            for c in hit:
                self.enter(c, demand)

    def enter(self, node: Node, demand: frozenset) -> None:
        key = (node, demand)
        if key in self._seen:
            return
        self._seen.add(key)
        d = self.props[node]
        folder = node[1]
        ob = d.get("OutputBlending", "")
        fb = d.get("FrameBufferBlending", "")
        alpha_test = d.get("AlphaTest", "").lower() == "true"

        def give(slot: str, use: frozenset) -> None:
            for cls, ref in self.refs(d, slot):
                self.hand(node, cls, ref, use, slot)

        if "FrameBufferBlending" in d:  # FinalBlend
            use = set()
            if alpha_test:
                use.add(ALPHA_TEST)
            if any(x in fb for x in ("FB_AlphaBlend", "FB_AlphaModulate", "FB_Brighten")):
                use.add(TRANSPARENCY)
            give("Material", frozenset(use))
            return
        if "OutputBlending" in d or "Diffuse" in d:  # Shader
            masked = "OB_Masked" in ob
            has_opacity = d.get("Opacity", "None") != "None"
            if has_opacity:
                op = {TRANSPARENCY}
                if masked or alpha_test:
                    op.add(ALPHA_TEST)
                give("Opacity", frozenset(op))
                give("Diffuse", frozenset())
            else:
                use = set()
                if "OB_Normal" in ob:
                    use.add(TRANSPARENCY)
                if masked or alpha_test:
                    use.add(ALPHA_TEST)
                give("Diffuse", frozenset(use))
            give("SpecularityMask", frozenset({SPECULAR_MASK}))
            give("SelfIlluminationMask", frozenset({SELF_ILLUM_MASK}))
            for slot in d:
                if slot not in ("Opacity", "Diffuse", "SpecularityMask", "SelfIlluminationMask"):
                    give(slot, frozenset())
            return
        if "CombineOperation" in d:  # Combiner
            co = d.get("CombineOperation", "")
            ao = d.get("AlphaOperation", "")
            mask = set()
            m1 = set()
            m2 = set()
            if "Mask" in co:
                mask.add(COMBINER_MASK)
            if demand:
                if "AO_Use_Mask" in ao:
                    mask |= demand
                if "AO_Multiply" in ao or "AO_Add" in ao:
                    m1 |= demand
                    m2 |= demand
                if "AO_Use_Alpha_From_Material1" in ao:
                    m1 |= demand
                if "AO_Use_Alpha_From_Material2" in ao:
                    m2 |= demand
            give("Material1", frozenset(m1))
            give("Material2", frozenset(m2))
            give("Mask", frozenset(mask))
            for slot in ("FallbackMaterial", "DefaultMaterial"):
                give(slot, demand)
            return
        # ColorModifier, TexPanner, TexOscillator, TexRotator, TexScaler, TexEnvMap,
        # MaterialSwitch, MaterialSequence, ...: pass the demand to every referenced material.
        use = set(demand)
        if folder == "colormodifier" and d.get("AlphaBlend", "").lower() == "true":
            use.add(TRANSPARENCY)
        for slot in d:
            give(slot, frozenset(use))

    def classes(self, tex: Path) -> list[str]:
        got = self.uses.get(tex, set())
        return [c for c in CLASS_ORDER if c in got] or [UNUSED]


# --------------------------------------------------------------------------- guard
def scan(want_unused: bool = False, want_table: bool = False):
    g = PropsGraph()
    violations, unused, table = [], [], []
    for meta in RES.rglob("*.meta"):
        img = meta.with_suffix("")
        if img.suffix.lower() not in IMAGE_EXT or not img.is_file() or img.name.startswith("._"):
            continue
        usage = alpha_usage(meta)
        cls = g.classes(img)
        consumed = cls != [UNUSED]
        # Decoding is the slow part: only the files the rule or a report needs.
        needed = (usage == "0" and (consumed or want_unused)) or (want_table and consumed)
        if not needed:
            continue
        stats = alpha_stats(img)
        if stats is None:
            continue
        row = (img.relative_to(REPO).as_posix(), cls, stats, sorted(g.users.get(img, set())), usage)
        if want_table and consumed:
            table.append(row)
        if usage == "0":
            (violations if consumed else unused).append(row)
    return violations, unused, table, g.ambiguous


def fmt_stats(stats) -> str:
    below, total, lo = stats
    if below < 0:
        return f"min alpha {lo} (palette)"
    return f"min alpha {lo}, {below}/{total} texels < {ALPHA_CUT} ({100.0 * below / total:.1f}%)"


def water_names() -> set[str]:
    text = WATER_CS.read_text(encoding="utf-8")
    block = re.search(r"KnownWaterMaterials\s*=\s*new HashSet<string>[^{]*\{(.*?)\};", text, re.S)
    if not block:
        raise SystemExit("cannot find KnownWaterMaterials in " + WATER_CS.as_posix())
    names = {n.lower() for n in re.findall(r'"([^"]+)"', block.group(1))}
    if not names:
        raise SystemExit("KnownWaterMaterials is empty in " + WATER_CS.as_posix())
    return names


def stale_tints() -> list[str]:
    water = water_names()
    bad = []
    for mat in sorted(RES.rglob("*.mat")):
        if mat.name.startswith("._") or mat.stem.lower() in water:
            continue
        if TINT_LINE.search(mat.read_text(encoding="utf-8", errors="replace")):
            bad.append(mat.relative_to(REPO).as_posix())
    return bad


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--list-ambiguous", action="store_true", help="also list Unused textures that have alpha")
    ap.add_argument("--table", action="store_true", help="print the class of every texture whose alpha is consumed")
    args = ap.parse_args(argv)
    violations, unused, table, ambiguous = scan(args.list_ambiguous, args.table)
    rc = 0
    if args.table:
        for rel, cls, stats, users, usage in table:
            print(f"{'+'.join(cls)}\talphaUsage={usage}\t{rel}\t{fmt_stats(stats)}")
    for rel, cls, stats, users, _ in violations:
        print(f"{rel}: alphaUsage 0 but the file has alpha and props consume it as {'+'.join(cls)} "
              f"({fmt_stats(stats)}; {', '.join(users[:4])}); set alphaUsage 1 (FromInput)")
    if args.list_ambiguous:
        for rel, cls, stats, users, _ in unused:
            print(f"unused alpha (alpha in file, no props chain consumes it): {rel} ({fmt_stats(stats)})"
                  + (f" users: {', '.join(users)}" if users else ""))
    if ambiguous:
        for line in ambiguous:
            print("ambiguous reference: " + line)
        print(f"texture alpha import: {len(ambiguous)} ambiguous reference(s) carry an alpha use")
        rc = 1
    if violations:
        print(f"texture alpha import: {len(violations)} texture(s) lose alpha")
        rc = 1
    tints = stale_tints()
    for rel in tints:
        print(f"{rel}: serializes the obsolete generic binder tint _BaseColor/_Color (0.85, 0.95, 1, 0.55) on a "
              "non-water material; the water tint belongs to L2WaterMaterial, reset the colour to white")
    if tints:
        print(f"texture alpha import: {len(tints)} non-water material(s) carry the water tint")
        rc = 1
    if rc == 0:
        print(f"ok: texture alpha import (alpha textures with no consumer: {len(unused)})")
    return rc


if __name__ == "__main__":
    sys.exit(main())
