#!/usr/bin/env python3
"""CI guard: LineageMonstersTex* actor .mat _Cull / cutout state matches L2ActorMaterialSetup rules (#3117 PR2)."""

from __future__ import annotations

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


def props_two_sided(stem: str, props_by_stem: dict[str, Path]) -> bool | None:
    path = props_by_stem.get(stem.lower())
    if path and path.is_file():
        text = path.read_text(encoding="utf-8", errors="replace")
        m = re.search(r"^TwoSided\s*=\s*(true|false)", text, re.M | re.I)
        if m:
            return m.group(1).lower() == "true"
    return None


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


def resolve_cutout(stem: str, tables, props_path: Path | None) -> tuple[bool, float | None]:
    if props_path and props_path.is_file():
        text = props_path.read_text(encoding="utf-8", errors="replace")
        alpha_test = bool(re.search(r"AlphaTest\s*=\s*true", text, re.I))
        opacity_tex = bool(re.search(r"Opacity\s*=\s*Texture'", text))
        if alpha_test or opacity_tex:
            m = re.search(r"AlphaRef\s*=\s*(\d+)", text)
            ref = int(m.group(1)) if m else 128
            return True, ref / 255.0
        if tables.original_opaque_specular_shader(stem):
            return False, None
    if tables.original_texture_masked(stem):
        return True, 127 / 255.0
    if tables.naming_implies_cutout(stem):
        return True, 0.5
    return False, None


def check_mat(mat_path: Path, tables, two_sided, props_idx) -> list[str]:
    text = mat_path.read_text(encoding="utf-8", errors="replace")
    if ACTOR_GUID not in text and "ActorModulate2X" not in text:
        return [f"{mat_path}: not ActorModulate2X"]

    stem = mat_path.stem
    pkg = mat_path.parent.parent.name
    key = (pkg.lower(), stem.lower())

    two = two_sided.get(key)
    if two is None:
        two = props_two_sided(stem, props_idx)
    if two is None:
        return [f"{mat_path}: missing retail TwoSided (props or ue2-world-texture-flags.tsv)"]

    exp_cull = 0.0 if two else 2.0
    m_cull = re.search(r"- _Cull:\s*([0-9.]+)", text)
    cull = float(m_cull.group(1)) if m_cull else None
    if cull is None or abs(cull - exp_cull) > 0.01:
        return [f"{mat_path}: _Cull={cull} expected {exp_cull} (TwoSided={two})"]

    cutout, exp_cutoff = resolve_cutout(stem, tables, props_idx.get(stem.lower()))
    m_clip = re.search(r"- _AlphaClip:\s*([0-9.]+)", text)
    clip = int(float(m_clip.group(1))) if m_clip else 0
    if cutout:
        if clip < 1:
            return [f"{mat_path}: cutout material missing _AlphaClip"]
        if "_ALPHATEST_ON" not in text:
            return [f"{mat_path}: cutout material missing _ALPHATEST_ON keyword"]
        if exp_cutoff is not None:
            m_cut = re.search(r"- _Cutoff:\s*([0-9.]+)", text)
            cutoff = float(m_cut.group(1)) if m_cut else None
            if cutoff is None or abs(cutoff - exp_cutoff) > 0.03:
                return [f"{mat_path}: _Cutoff={cutoff} expected ~{exp_cutoff:.3f}"]
    return []


def self_test() -> None:
    tables = load_tables()
    assert tables.naming_implies_cutout("orc_t01")
    print("check-npc-monster-actor-materials: self-test ok")


def main() -> int:
    if "--self-test" in sys.argv:
        self_test()
        return 0

    tables = load_tables()
    two_sided = load_two_sided()
    props_idx = collect_props_index()
    refs = npc_monster_texture_refs()
    skip = set()
    if UNRESOLVED_MANIFEST.is_file():
        skip = {line.strip() for line in UNRESOLVED_MANIFEST.read_text().splitlines() if line.strip() and not line.startswith("#")}
    errors: list[str] = []
    n = 0
    for ref in sorted(refs):
        if ref in skip:
            continue
        pkg, _, stem = ref.partition(".")
        mat = SYS / pkg / "Materials" / f"{stem}.mat"
        if not mat.is_file():
            errors.append(f"{ref}: missing material at {mat}")
            continue
        n += 1
        errors.extend(check_mat(mat, tables, two_sided, props_idx))

    if errors:
        for e in errors[:40]:
            print(e, file=sys.stderr)
        if len(errors) > 40:
            print(f"... and {len(errors) - 40} more", file=sys.stderr)
        print(f"check-npc-monster-actor-materials: {len(errors)} problem(s) in {n} materials", file=sys.stderr)
        return 1

    print(f"check-npc-monster-actor-materials OK: {n} monster materials")
    return 0


if __name__ == "__main__":
    sys.exit(main())