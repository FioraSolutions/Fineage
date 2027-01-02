#!/usr/bin/env python3
"""Patch SysTextures race armor .mat files to match L2ActorMaterialSetup.Resolve cutout state."""
from __future__ import annotations

import argparse
import importlib.util
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ACTOR_SHADER_GUID = "c7e2a91b4f6d48e0a1b35d8c90e47a12"
SYS = ROOT / "l2-unity/Assets/Resources/Data/SysTextures"
RACES = (
    "MFighter", "FFighter", "MMagic", "FMagic", "MElf", "FElf",
    "MShaman", "FShaman", "MOrc", "FOrc", "MDwarf", "FDwarf",
    "MDarkElf", "FDarkElf",
)


def load_tables():
    path = ROOT / "tools/interlude/l2_actor_material_tables.py"
    spec = importlib.util.spec_from_file_location("l2_actor_material_tables", path)
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


def load_cutout_tsv() -> dict[str, int]:
    tsv = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/ue2-actor-armor-cutout.tsv"
    out: dict[str, int] = {}
    for line in tsv.read_text(encoding="utf-8").splitlines():
        line = line.strip()
        if not line or line.startswith("#") or line.startswith("package\t"):
            continue
        cells = line.split("\t")
        if len(cells) >= 3:
            out[cells[1].strip().lower()] = int(cells[2].strip())
    return out


def parse_props_cutout(props_path: Path) -> int | None:
    text = props_path.read_text(encoding="utf-8", errors="replace")
    if re.search(r"^OutputBlending\s*=\s*OB_Masked\b", text, re.M):
        m = re.search(r"^AlphaRef\s*=\s*(\d+)", text, re.M)
        ref = int(m.group(1)) if m else 0
        return 127 if ref == 0 else ref
    if re.search(r"^AlphaTest\s*=\s*true", text, re.M):
        m = re.search(r"^AlphaRef\s*=\s*(\d+)", text, re.M)
        ref = int(m.group(1)) if m else 0
        return ref if ref > 0 else 128
    if re.search(r"^AlphaTest\s*=\s*false", text, re.M) or "Shader.noAlphaTest" in text:
        return 0
    return None


def collect_props_index() -> dict[str, str]:
    index = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/ue2-props-index.tsv"
    props: dict[str, str] = {}
    res = ROOT / "l2-unity/Assets/Resources"
    if index.is_file():
        for line in index.read_text(encoding="utf-8").splitlines()[1:]:
            cells = line.split("\t")
            if len(cells) >= 6 and cells[4] == "SysTextures":
                props[cells[1]] = str(res / (cells[5] + ".txt"))
    for race in RACES:
        d = SYS / race / "Materials"
        if d.is_dir():
            for p in d.glob("*.props.txt"):
                name = p.name[: -len(".props.txt")]
                props.setdefault(name, str(p))
    return props


ARMOR_BODY = re.compile(r"^[A-Za-z]+_m\d+_t\d+_[ulbg]$", re.I)
GUID_RE = re.compile(r"^guid:\s*([0-9a-f]{32})\s*$", re.M | re.I)


def png_meta_guid(png_path: Path) -> str | None:
    meta = png_path.with_suffix(png_path.suffix + ".meta")
    if not meta.is_file():
        return None
    m = GUID_RE.search(meta.read_text(encoding="utf-8", errors="replace"))
    return m.group(1).lower() if m else None


def alpha_hole_count(png_path: Path) -> int:
    try:
        from PIL import Image  # type: ignore[import-not-found]
    except ImportError:
        return 0
    try:
        with Image.open(png_path) as img:
            if img.mode != "RGBA":
                img = img.convert("RGBA")
            w, h = img.size
            px = img.load()
            step_x = max(1, w // 32)
            step_y = max(1, h // 32)
            holes = 0
            for y in range(0, h, step_y):
                for x in range(0, w, step_x):
                    if px[x, y][3] == 0:
                        holes += 1
            return holes
    except OSError:
        return 0


def preferred_base_map_guid(stem: str, race_dir: Path, alpha_ref: int) -> str | None:
    if alpha_ref <= 0:
        return None
    plain = race_dir / f"{stem}.png"
    ori = race_dir / f"{stem}_ori.png"
    if not plain.is_file() or alpha_hole_count(plain) < 16:
        return None
    if ori.is_file() and alpha_hole_count(ori) >= 16:
        return None
    return png_meta_guid(plain)


def resolve_cutout(stem: str, props: dict[str, str], cutout_table: dict[str, int], tables) -> int:
    if tables.original_opaque_specular_shader(stem):
        return 0
    if not ARMOR_BODY.match(stem):
        return 0
    key = stem
    for candidate in (key, key + "_sh"):
        path = props.get(candidate)
        if path and Path(path).is_file():
            ref = parse_props_cutout(Path(path))
            if ref is not None:
                return ref
    return cutout_table.get(stem.lower(), 0)


def patch_mat(path: Path, alpha_ref: int, base_map_guid: str | None = None) -> bool:
    text = path.read_text(encoding="utf-8", errors="replace")
    want_clip = alpha_ref > 0
    has_kw = "_ALPHATEST_ON" in text
    clip_m = re.search(r"^\s*- _AlphaClip:\s*(\d+)", text, re.M)
    clip_on = clip_m and int(clip_m.group(1)) >= 1
    guid_m = re.search(
        r"_BaseMap:\s*\n\s*m_Texture:\s*\{fileID: \d+, guid:\s*([0-9a-f]{32})",
        text,
        re.I,
    )
    cur_guid = guid_m.group(1).lower() if guid_m else ""
    want_guid = base_map_guid.lower() if base_map_guid else cur_guid
    if want_clip == (has_kw and clip_on) and (not base_map_guid or cur_guid == want_guid):
        return False

    text = re.sub(
        r"m_Shader: \{fileID: \d+, guid: [a-f0-9]+, type: 3\}",
        f'm_Shader: {{fileID: 4800000, guid: {ACTOR_SHADER_GUID}, type: 3}}',
        text,
        count=1,
    )
    if base_map_guid and cur_guid != want_guid:
        text = re.sub(
            r"(- _(?:BaseMap|MainTex):\s*\n\s*m_Texture: \{fileID: \d+, guid: )[0-9a-f]{32}",
            rf"\g<1>{want_guid}",
            text,
            flags=re.I,
        )
    if want_clip:
        if "m_ValidKeywords:" in text and "_ALPHATEST_ON" not in text:
            text = text.replace("m_ValidKeywords: []", "m_ValidKeywords:\n  - _ALPHATEST_ON")
        text = re.sub(r"^\s*- _AlphaClip:\s*0\s*$", "    - _AlphaClip: 1", text, flags=re.M)
        cutoff = alpha_ref / 255.0
        if re.search(r"^\s*- _Cutoff:", text, re.M):
            text = re.sub(
                r"^\s*- _Cutoff:\s*[0-9.eE+-]+$",
                f"    - _Cutoff: {cutoff:.9f}",
                text,
                flags=re.M,
                count=1,
            )
        else:
            text = re.sub(
                r"(m_Floats:\s*\n)",
                r"\1    - _Cutoff: " + f"{cutoff:.9f}" + "\n",
                text,
                count=1,
            )
        text = re.sub(
            r"m_CustomRenderQueue:\s*2000",
            "m_CustomRenderQueue: 2450",
            text,
            count=1,
        )
        if "RenderType: Opaque" in text:
            text = text.replace("RenderType: Opaque", "RenderType: TransparentCutout")
        elif "stringTagMap:\n    RenderType: Opaque" not in text:
            text = re.sub(
                r"stringTagMap:\s*\{\}",
                'stringTagMap:\n    RenderType: TransparentCutout',
                text,
                count=1,
            )
    else:
        text = re.sub(r"^\s*- _AlphaClip:\s*1\s*$", "    - _AlphaClip: 0", text, flags=re.M)
        if "m_ValidKeywords:\n  - _ALPHATEST_ON" in text:
            text = text.replace("m_ValidKeywords:\n  - _ALPHATEST_ON", "m_ValidKeywords: []")
        text = re.sub(
            r"m_CustomRenderQueue:\s*2450",
            "m_CustomRenderQueue: 2000",
            text,
            count=1,
        )
        if "RenderType: TransparentCutout" in text:
            text = text.replace("RenderType: TransparentCutout", "RenderType: Opaque")

    path.write_text(text, encoding="utf-8")
    return True


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--only", help="comma-separated material stems to patch")
    args = ap.parse_args()
    only = {s.strip() for s in args.only.split(",") if s.strip()} if args.only else None

    tables = load_tables()
    cutout_table = load_cutout_tsv()
    props = collect_props_index()
    patched = 0
    for race in RACES:
        mat_dir = SYS / race / "Materials"
        if not mat_dir.is_dir():
            continue
        race_dir = SYS / race
        for mat_path in sorted(mat_dir.glob("*.mat")):
            stem = mat_path.stem
            if only and stem not in only:
                continue
            if not ARMOR_BODY.match(stem):
                continue
            ref = resolve_cutout(stem, props, cutout_table, tables)
            guid = preferred_base_map_guid(stem, race_dir, ref)
            if patch_mat(mat_path, ref, guid):
                patched += 1
    print(f"refresh-actor-armor-cutout-materials: patched {patched}", file=sys.stderr)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())