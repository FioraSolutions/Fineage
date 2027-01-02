#!/usr/bin/env python3
"""Rewrite LineageMonstersTex* materials onto ActorModulate2X with retail _Cull / _Cutoff (#3117 PR2)."""

from __future__ import annotations

import argparse
import importlib.util
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SYS = ROOT / "l2-unity/Assets/Resources/Data/SysTextures"
FLAGS = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/ue2-world-texture-flags.tsv"
ACTOR_GUID = "c7e2a91b4f6d48e0a1b35d8c90e47a12"
PACKAGES = ("LineageMonstersTex", "LineageMonstersTex2", "LineageMonstersTex3")


UNRESOLVED_MANIFEST = ROOT / "Docs/manifests/npc-textures-unresolved.txt"


def npc_monster_texture_refs() -> set[str]:
    path = ROOT / "tools/interlude/import_npc_materials.py"
    spec = importlib.util.spec_from_file_location("import_npc_materials", path)
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return {
        ref
        for ref in mod.npc_texture_refs()
        if ref.split(".", 1)[0] in PACKAGES
    }


def load_tables():
    path = ROOT / "tools/interlude/l2_actor_material_tables.py"
    spec = importlib.util.spec_from_file_location("l2_actor_material_tables", path)
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


def load_two_sided() -> dict[tuple[str, str], bool]:
    out: dict[tuple[str, str], bool] = {}
    for line in FLAGS.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        cells = line.split("\t")
        if len(cells) >= 5:
            out[(cells[0].lower(), cells[1].lower())] = cells[4] == "1"
    return out


def collect_props_index() -> dict[str, Path]:
    idx: dict[str, Path] = {}
    for pkg in PACKAGES:
        base = SYS / pkg
        if not base.is_dir():
            continue
        for path in base.rglob("*.props.txt"):
            stem = path.name[: -len(".props.txt")]
            idx.setdefault(stem.lower(), path)
    return idx


def resolve_two_sided(pkg: str, stem: str, two_sided: dict, props_idx: dict) -> bool | None:
    key = (pkg.lower(), stem.lower())
    if key in two_sided:
        return two_sided[key]
    path = props_idx.get(stem.lower())
    if path and path.is_file():
        text = path.read_text(encoding="utf-8", errors="replace")
        m = re.search(r"^TwoSided\s*=\s*(true|false)", text, re.M | re.I)
        if m:
            return m.group(1).lower() == "true"
    return None


def resolve_cutout(stem: str, tables, props_path: Path | None) -> tuple[bool, float]:
    if props_path and props_path.is_file():
        text = props_path.read_text(encoding="utf-8", errors="replace")
        if re.search(r"AlphaTest\s*=\s*true", text, re.I) or re.search(r"Opacity\s*=\s*Texture'", text):
            m = re.search(r"AlphaRef\s*=\s*(\d+)", text)
            ref = int(m.group(1)) if m else 128
            return True, ref / 255.0
        if tables.original_opaque_specular_shader(stem):
            return False, 0.5
    if tables.original_texture_masked(stem):
        return True, 127 / 255.0
    if tables.naming_implies_cutout(stem):
        return True, 0.5
    return False, 0.5


def patch_mat(path: Path, two: bool, cutout: bool, cutoff: float) -> bool:
    text = path.read_text(encoding="utf-8", errors="replace")
    cull = "0" if two else "2"
    orig = text

    text = re.sub(
        r"m_Shader: \{fileID: -?\d+, guid: [a-f0-9]+, type: 3\}",
        f"m_Shader: {{fileID: 4800000, guid: {ACTOR_GUID}, type: 3}}",
        text,
        count=1,
    )
    if "- _Cull:" in text:
        text = re.sub(r"- _Cull: [0-9.]+", f"- _Cull: {cull}", text)
    elif "m_Floats:" in text:
        text = text.replace("m_Floats:", f"m_Floats:\n    - _Cull: {cull}")
    else:
        return False
    text = re.sub(r"m_DoubleSidedGI: [01]", f"m_DoubleSidedGI: {1 if two else 0}", text)

    if cutout:
        if "_ALPHATEST_ON" not in text:
            text = text.replace("m_ValidKeywords: []", "m_ValidKeywords:\n  - _ALPHATEST_ON")
            if "m_ValidKeywords:\n  - _ALPHATEST_ON" not in text and "m_ValidKeywords:" in text:
                text = re.sub(r"(m_ValidKeywords:\n)", r"\1  - _ALPHATEST_ON\n", text, count=1)
        if "- _AlphaClip:" in text:
            text = re.sub(r"- _AlphaClip: [0-9.]+", "- _AlphaClip: 1", text)
        else:
            text = text.replace("m_Floats:", "m_Floats:\n    - _AlphaClip: 1")
        if "- _Cutoff:" in text:
            text = re.sub(r"- _Cutoff: [0-9.]+", f"- _Cutoff: {cutoff:.6f}".rstrip("0").rstrip("."), text)
        else:
            text = text.replace("- _AlphaClip: 1", f"- _AlphaClip: 1\n    - _Cutoff: {cutoff:.6f}".rstrip("0").rstrip("."))
    else:
        text = re.sub(r"- _AlphaClip: [0-9.]+", "- _AlphaClip: 0", text)
        if "m_ValidKeywords:\n  - _ALPHATEST_ON" in text:
            text = text.replace("m_ValidKeywords:\n  - _ALPHATEST_ON", "m_ValidKeywords: []")

    if text != orig:
        path.write_text(text)
        return True
    return False


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--write", action="store_true")
    ap.add_argument("--check", action="store_true", help="report mats that would change")
    args = ap.parse_args()
    if not args.write and not args.check:
        args.check = True

    tables = load_tables()
    two_sided = load_two_sided()
    props_idx = collect_props_index()
    refs = npc_monster_texture_refs()
    skip = set()
    if UNRESOLVED_MANIFEST.is_file():
        skip = {line.strip() for line in UNRESOLVED_MANIFEST.read_text().splitlines() if line.strip() and not line.startswith("#")}
    changed = 0
    missing = 0

    for ref in sorted(refs):
        if ref in skip:
            continue
        pkg, _, stem = ref.partition(".")
        mat = SYS / pkg / "Materials" / f"{stem}.mat"
        if not mat.is_file():
            print(f"ERROR {ref}: missing material {mat}")
            missing += 1
            continue
        two = resolve_two_sided(pkg, stem, two_sided, props_idx)
        if two is None:
            missing += 1
            print(f"ERROR {mat}: missing retail TwoSided (props or ue2-world-texture-flags.tsv)")
            continue
        cutout, cutoff = resolve_cutout(stem, tables, props_idx.get(stem.lower()))
        if args.write:
            if patch_mat(mat, two, cutout, cutoff):
                changed += 1
        elif args.check:
            text = mat.read_text()
            cull_m = re.search(r"- _Cull:\s*([0-9.]+)", text)
            cull = float(cull_m.group(1)) if cull_m else None
            exp = 0.0 if two else 2.0
            if cull != exp or (cutout and "_ALPHATEST_ON" not in text):
                changed += 1

    if missing:
        return 1
    if args.write:
        print(f"sync-npc-monster-actor-materials: updated {changed} material(s)")
    elif changed:
        print(f"sync-npc-monster-actor-materials: {changed} material(s) need --write", file=sys.stderr)
        return 1
    print("sync-npc-monster-actor-materials OK")
    return 0


if __name__ == "__main__":
    sys.exit(main())