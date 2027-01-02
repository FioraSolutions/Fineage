#!/usr/bin/env python3
"""Build StreamingAssets/Data/Meta/Materials/ue2-actor-armor-cutout.tsv for paperdoll armor.

Rows list every committed race armor body material stem (see L2ActorArmorMaterial.IsArmorBodyMaterialName)
with retail alpha_ref: 0 = opaque, >0 = ActorModulate2X cutout at that ref.

Sources (in order):
  1. SysTextures/*/Materials/*.props.txt — FinalBlend AlphaTest or Shader OB_Masked.
  2. {stem}_sh.props.txt when the stem export is missing.
  3. Albedo PNG referenced by the committed .mat: cutout 128 when diffuse carries transparency
     (retail FinalBlend AlphaTest on armor that imports _ori/_png with alpha — #3532).

Regenerate after props import or armor material commits:
  python3 tools/interlude-extract/build_ue2_actor_armor_cutout.py
"""
from __future__ import annotations

import re
import struct
import sys
import zlib
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(REPO / "tools" / "interlude"))
import l2_actor_material_tables as actor_tables  # noqa: E402

OUT = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/ue2-actor-armor-cutout.tsv"
EXPORTS_GLOB = REPO / "l2-unity/docs/interlude-ref/packages/exports.part*.tsv"
SYS = REPO / "l2-unity/Assets/Resources/Data/SysTextures"
RACES = (
    "MFighter", "FFighter", "MMagic", "FMagic", "MElf", "FElf",
    "MShaman", "FShaman", "MOrc", "FOrc", "MDwarf", "FDwarf",
    "MDarkElf", "FDarkElf",
)
ARMOR_BODY = re.compile(r"^[A-Za-z]+_m\d+_t\d+_[ulbg]$", re.I)
ALPHA_TEST = re.compile(r"^AlphaTest\s*=\s*true", re.M)
OB_MASKED = re.compile(r"^OutputBlending\s*=\s*OB_Masked\b", re.M)
ALPHA_REF = re.compile(r"^AlphaRef\s*=\s*(\d+)", re.M)
GUID_RE = re.compile(r"guid:\s*([0-9a-f]{32})", re.I)


def parse_props_cutout(props_path: Path) -> tuple[int, str] | None:
    text = props_path.read_text(encoding="utf-8", errors="replace")
    if OB_MASKED.search(text):
        m = ALPHA_REF.search(text)
        ref = int(m.group(1)) if m else 0
        return (127 if ref == 0 else ref, "Shader.OB_Masked")
    if ALPHA_TEST.search(text):
        m = ALPHA_REF.search(text)
        ref = int(m.group(1)) if m else 0
        return (ref if ref > 0 else 128, "FinalBlend.AlphaTest")
    # explicit opaque shader
    if "OutputBlending = OB_Normal" in text and re.search(r"^AlphaTest\s*=\s*false", text, re.M):
        return (0, "Shader.noAlphaTest")
    if "AlphaTest = false" in text and "FrameBufferBlending" not in text:
        return (0, "Shader.noAlphaTest")
    return None


def _alpha_cutout_sample(png_path: Path) -> tuple[int, int]:
    """Return (alpha_zero_or_low, visible_opaque) sample counts."""
    try:
        from PIL import Image  # type: ignore[import-not-found]
    except ImportError:
        return (0, 0)
    try:
        with Image.open(png_path) as img:
            if img.mode != "RGBA":
                img = img.convert("RGBA")
            w, h = img.size
            if w < 4 or h < 4:
                return (0, 0)
            step_x = max(1, w // 64)
            step_y = max(1, h // 64)
            holes = opaque = 0
            px = img.load()
            for y in range(0, h, step_y):
                for x in range(0, w, step_x):
                    r, g, b, a = px[x, y]
                    if a == 0:
                        holes += 1
                    elif a >= 128 and r + g + b > 16:
                        opaque += 1
            return (holes, opaque)
    except OSError:
        return (0, 0)


def albedo_implies_cutout(png_path: Path) -> bool:
    holes, opaque = _alpha_cutout_sample(png_path)
    if holes > 64:
        return True
    return holes > 8 and opaque > 8


def _png_has_pil(png_path: Path) -> bool:
    return albedo_implies_cutout(png_path)


def png_has_albedo_alpha_cutout(png_path: Path) -> bool:
    """True when diffuse carries both opaque and sub-threshold alpha (retail AlphaTest armor)."""
    try:
        from PIL import Image  # noqa: F401
    except ImportError:
        return _png_has_bytes(png_path)
    return _png_has_pil(png_path)


def _png_has_bytes(png_path: Path) -> bool:
    """Fallback when Pillow is unavailable."""
    try:
        data = png_path.read_bytes()
    except OSError:
        return False
    if data[:8] != b"\x89PNG\r\n\x1a\n":
        return False
    w = h = None
    idat = b""
    i = 8
    while i < len(data):
        n = struct.unpack(">I", data[i : i + 4])[0]
        ctype = data[i + 4 : i + 8]
        chunk = data[i + 8 : i + 8 + n]
        i += 12 + n
        if ctype == b"IHDR":
            w, h, bit, color, comp, filt, inter = struct.unpack(">IIBBBBB", chunk)
        elif ctype == b"IDAT":
            idat += chunk
        elif ctype == b"IEND":
            break
    if w is None or color != 6 or w == 0 or h == 0:
        return False
    raw = zlib.decompress(idat)
    bpp = 4
    prev = [0] * (w * bpp)
    idx = 0
    translucent_albedo = 0
    opaque_albedo = 0
    row_step = max(1, h // 64)
    col_step = max(1, w // 64)
    for y in range(h):
        ft = raw[idx]
        idx += 1
        scan = raw[idx : idx + w * bpp]
        idx += w * bpp
        if y % row_step != 0:
            # Still need prev row for filter type 2+ on sampled rows.
            if ft == 0:
                prev = list(scan)
            else:
                recon = _png_unfilter_scan(ft, scan, w, bpp, prev)
                prev = recon
            continue
        if ft == 0:
            recon = list(scan)
        else:
            recon = _png_unfilter_scan(ft, scan, w, bpp, prev)
        prev = recon
        for x in range(0, w * bpp, bpp * col_step):
            r, g, b, a = recon[x : x + 4]
            if r + g + b <= 16:
                continue
            if a < 128:
                translucent_albedo += 1
                if opaque_albedo > 8:
                    return True
            else:
                opaque_albedo += 1
                if translucent_albedo > 8:
                    return True
    return translucent_albedo > 8 and opaque_albedo > 8


def _png_unfilter_scan(ft: int, scan: bytes, w: int, bpp: int, prev: list[int]) -> list[int]:
    recon: list[int] = []
    for px, v in enumerate(scan):
        x = v
        a = recon[px - bpp] if px >= bpp else 0
        b = prev[px]
        c = prev[px - bpp] if px >= bpp else 0
        if ft == 1:
            x = (x + recon[px - bpp]) % 256 if px >= bpp else x
        elif ft == 2:
            x = (x + b) % 256
        elif ft == 3:
            x = (x + (a + b) // 2) % 256
        elif ft == 4:
            p = a + b - c
            pa, pb, pc = abs(p - a), abs(p - b), abs(p - c)
            pr = a if pa <= pb and pa <= pc else (b if pb <= pc else c)
            x = (x + pr) % 256
        recon.append(x)
    return recon


def guid_index(pkg_dir: Path) -> dict[str, Path]:
    cache: dict[str, Path] = {}
    for meta in pkg_dir.rglob("*.png.meta"):
        try:
            head = meta.read_text(encoding="utf-8", errors="replace")[:400]
        except OSError:
            continue
        gm = GUID_RE.search(head)
        if gm:
            cache.setdefault(gm.group(1).lower(), meta.with_suffix(""))
    return cache


def load_retail_armor_ue2_class() -> dict[str, str]:
    """object stem -> UE2 class from lossless exports (FinalBlend / Shader / …)."""
    out: dict[str, str] = {}
    for part in sorted(EXPORTS_GLOB.parent.glob(EXPORTS_GLOB.name)):
        for line in part.read_text(encoding="utf-8", errors="replace").splitlines():
            if not line or line.startswith("folder\t"):
                continue
            cells = line.split("\t")
            if len(cells) < 7 or cells[0] != "systextures":
                continue
            obj = cells[5]
            if ARMOR_BODY.match(obj):
                out.setdefault(obj.lower(), cells[6])
    return out


def albedo_candidates(stem: str, mat_path: Path, pkg_dir: Path, guid_map: dict[str, Path]) -> list[Path]:
    seen: set[Path] = set()
    out: list[Path] = []

    def add(p: Path | None) -> None:
        if p is not None and p.is_file():
            rp = p.resolve()
            if rp not in seen:
                seen.add(rp)
                out.append(p)

    add(texture_path_for_mat(mat_path, guid_map))
    add(pkg_dir / f"{stem}.png")
    add(pkg_dir / f"{stem}_ori.png")
    return out


def texture_path_for_mat(mat_path: Path, guid_map: dict[str, Path]) -> Path | None:
    text = mat_path.read_text(encoding="utf-8", errors="replace")
    m = re.search(
        r"_BaseMap:\s*\n\s*m_Texture:\s*\{fileID: \d+, guid:\s*([0-9a-f]{32})",
        text,
        re.I,
    )
    if not m:
        return None
    return guid_map.get(m.group(1).lower())


def main() -> int:
    guid_map = guid_index(SYS)
    ue2_class = load_retail_armor_ue2_class()
    rows: dict[str, tuple[int, str]] = {}
    for race in RACES:
        mat_dir = SYS / race / "Materials"
        pkg_dir = SYS / race
        if not mat_dir.is_dir():
            continue
        for mat_path in sorted(mat_dir.glob("*.mat")):
            stem = mat_path.stem
            if not ARMOR_BODY.match(stem) or actor_tables.original_opaque_specular_shader(stem):
                continue
            props = mat_dir / f"{stem}.props.txt"
            sh_props = mat_dir / f"{stem}_sh.props.txt"
            resolved: tuple[int, str] | None = None
            if props.is_file():
                resolved = parse_props_cutout(props)
            if resolved is None and sh_props.is_file():
                resolved = parse_props_cutout(sh_props)
            if resolved is not None:
                rows[stem] = resolved
                continue
            retail = ue2_class.get(stem.lower())
            if retail == "FinalBlend":
                rows[stem] = (128, "UE2.FinalBlend")
                continue
            for tex in albedo_candidates(stem, mat_path, pkg_dir, guid_map):
                if albedo_implies_cutout(tex):
                    src = "Diffuse.alphaChannel"
                    if tex.name.endswith("_ori.png"):
                        plain = pkg_dir / f"{stem}.png"
                        if plain.is_file() and albedo_implies_cutout(plain):
                            src = "Diffuse.alphaChannel.plainPng"
                    rows[stem] = (128, src)
                    break
            else:
                rows[stem] = (0, "Texture.opaqueAlpha")

    OUT.parent.mkdir(parents=True, exist_ok=True)
    lines = [
        "# package stem alpha_ref source — every committed race armor body material stem",
        "package\tmaterial\talpha_ref\tsource",
    ]
    for stem in sorted(rows, key=str.lower):
        ref, source = rows[stem]
        lines.append(f"{stem.split('_', 1)[0]}\t{stem}\t{ref}\t{source}")
    OUT.write_text("\n".join(lines) + "\n", encoding="utf-8")
    cutout = sum(1 for ref, _ in rows.values() if ref > 0)
    print(f"wrote {OUT.relative_to(REPO)}: {len(rows)} stems, {cutout} cutout")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())