#!/usr/bin/env python3
"""CI guard: char-create hair + face prefabs vs retail hairgrp (#3012 PR2)."""
from __future__ import annotations

import argparse
import importlib.util
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
L2 = ROOT / "l2-unity"
ASSETS = L2 / "Assets"
ANIM = ASSETS / "Resources/Data/Animations"
SYS = ASSETS / "Resources/Data/SysTextures"
FACE_MATS = SYS / "LineageFaceTex/Materials"
FACE_MAT_FALLBACK_DIRS = (FACE_MATS, SYS / "FFighter/Materials", SYS / "MFighter/Materials")
HAIRGRP = L2 / "Assets/Resources/Data/Animations/hairgrp.txt"
HAIR_COLORS = 4
HAIR_STYLE_SLOTS = 7
FACE_COUNT = 3
PLAYABLE = [
    "MFighter", "FFighter", "MDarkElf", "FDarkElf", "MDwarf", "FDwarf", "MElf", "FElf",
    "MMagic", "FMagic", "MOrc", "FOrc", "MShaman", "FShaman",
]
RACE_FOLDER = {
    "MFighter": ("Human", "Fighter/MFighter"),
    "FFighter": ("Human", "Fighter/FFighter"),
    "MMagic": ("Human", "Magic/MMagic"),
    "FMagic": ("Human", "Magic/FMagic"),
    "MDarkElf": ("DarkElf", "DarkElf/MDarkElf"),
    "FDarkElf": ("DarkElf", "DarkElf/FDarkElf"),
    "MDwarf": ("Dwarf", "Dwarf/MDwarf"),
    "FDwarf": ("Dwarf", "Dwarf/FDwarf"),
    "MElf": ("Elf", "Elf/MElf"),
    "FElf": ("Elf", "Elf/FElf"),
    "MOrc": ("Orc", "Orc/MOrc"),
    "FOrc": ("Orc", "Orc/FOrc"),
    "MShaman": ("Orc", "Shaman/MShaman"),
    "FShaman": ("Orc", "Shaman/FShaman"),
}
GUID_LINE = re.compile(r"^guid:\s*([0-9a-fA-F]{32})\s*$", re.MULTILINE)
MESH_GUID = re.compile(r"^\s*m_Mesh:\s*\{fileID:.*?guid:\s*([0-9a-fA-F]{32})")
SOURCE_PREFAB = re.compile(r"^\s*m_SourcePrefab:\s*\{fileID:.*?guid:\s*([0-9a-fA-F]{32})")
MOD_NAME = re.compile(r"propertyPath:\s*m_Name\s*$")
MOD_VALUE = re.compile(r"^\s*value:\s*(.+)\s*$")
MAT_GUID = re.compile(r"guid:\s*([0-9a-fA-F]{32})")
RENDER_QUEUE = re.compile(r"^\s*m_CustomRenderQueue:\s*(\d+)", re.MULTILINE)
ALPHA_CLIP = re.compile(r"^\s*- _AlphaClip:\s*(\d+)", re.MULTILINE)
ALPHATEST_KW = "_ALPHATEST_ON"


def _tables():
    path = ROOT / "tools/interlude/l2_actor_material_tables.py"
    spec = importlib.util.spec_from_file_location("l2_actor_material_tables", path)
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


TABLES = _tables()


def meta_index(assets: Path) -> dict[str, str]:
    idx: dict[str, str] = {}
    for meta in assets.rglob("*.meta"):
        m = GUID_LINE.search(meta.read_text(encoding="utf-8", errors="replace"))
        if not m:
            continue
        idx[m.group(1).lower()] = "Assets/" + meta.with_suffix("").relative_to(assets).as_posix()
    return idx


def load_hairgrp(path: Path) -> dict[str, list[tuple[int, int]]]:
    rows: dict[str, list[tuple[int, int]]] = {}
    for line in path.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        cols = line.split("\t")
        if cols[0] == "Reserved14":
            continue
        pairs = [(int(cols[1 + s * 2]), int(cols[1 + s * 2 + 1])) for s in range(HAIR_STYLE_SLOTS)]
        rows[cols[0]] = pairs
    return rows


def char_create_style_count(pairs: list[tuple[int, int]]) -> int:
    count = 0
    for s in range(HAIR_STYLE_SLOTS):
        if pairs[s][0] >= 0 or pairs[s][1] >= 0:
            count = s + 1
    return count


def expected_hair(race: str, pairs: list[tuple[int, int]]) -> dict[str, tuple[str, str]]:
    out: dict[str, tuple[str, str]] = {}
    for style in range(char_create_style_count(pairs)):
        ah, bh = pairs[style]
        for color in range(HAIR_COLORS):
            if ah >= 0:
                out[f"{race}_h_{style}_{color}_ah"] = (f"{race}_m{ah:03d}_m00_ah", f"{race}_m{style:03d}_t0{color}_m00_ah")
            if bh >= 0:
                out[f"{race}_h_{style}_{color}_bh"] = (f"{race}_m{bh:03d}_m00_bh", f"{race}_m{style:03d}_t0{color}_m00_bh")
    return out


def mesh_evidence(path: Path, idx: dict[str, str]) -> list[str]:
    text = path.read_text(encoding="utf-8", errors="replace")
    names: list[str] = []
    pending = False
    for line in text.splitlines():
        if MOD_NAME.search(line):
            pending = True
            continue
        if pending:
            m = MOD_VALUE.match(line)
            if m:
                names.append(m.group(1).strip().strip('"'))
                pending = False
            continue
        m = re.search(r"^\s*m_Name:\s*(.+)$", line)
        if m and ("_m00_" in line or "_m000_f" in line):
            names.append(m.group(1).strip().strip('"'))
    for line in text.splitlines():
        mg = MESH_GUID.search(line) or SOURCE_PREFAB.search(line)
        if not mg:
            continue
        asset = idx.get(mg.group(1).lower(), "")
        if asset.endswith(".fbx"):
            names.append(Path(asset).stem)
    return list(dict.fromkeys(names))


def guid_for_material(stem: str, idx: dict[str, str]) -> str | None:
    for guid, asset in idx.items():
        if asset.endswith("/Materials/" + stem + ".mat"):
            return guid
    return None


def material_evidence(path: Path, idx: dict[str, str]) -> list[str]:
    text = path.read_text(encoding="utf-8", errors="replace")
    stems: list[str] = []
    in_mats = False
    pending_override = False
    for line in text.splitlines():
        if "propertyPath:" in line and "m_Materials.Array.data" in line:
            pending_override = True
            continue
        if pending_override:
            if "objectReference:" in line:
                for m in MAT_GUID.finditer(line):
                    asset = idx.get(m.group(1).lower(), "")
                    if asset.endswith(".mat"):
                        stems.append(Path(asset).stem)
                pending_override = False
            continue
        if re.match(r"^\s*m_Materials:\s*$", line):
            in_mats = True
            continue
        if in_mats and line and not line.startswith(" "):
            in_mats = False
        if not in_mats:
            continue
        for m in MAT_GUID.finditer(line):
            asset = idx.get(m.group(1).lower(), "")
            if asset.endswith(".mat"):
                stems.append(Path(asset).stem)
    return list(dict.fromkeys(stems))


def prefab_references_material(path: Path, idx: dict[str, str], tex_stem: str) -> bool:
    stems = material_evidence(path, idx)
    if tex_stem in stems:
        return True
    guid = guid_for_material(tex_stem, idx)
    if not guid:
        return False
    return guid in path.read_text(encoding="utf-8", errors="replace").lower()


def mesh_stem_matches(want: str, seen: list[str]) -> bool:
    want_l = want.lower()
    return any(s.lower() == want_l for s in seen)


def material_state(mat_path: Path) -> tuple[bool, int]:
    text = mat_path.read_text(encoding="utf-8", errors="replace")
    m = ALPHA_CLIP.search(text)
    clip = bool(m and int(m.group(1)) >= 1 and ALPHATEST_KW in text)
    rq_m = RENDER_QUEUE.search(text)
    return clip, int(rq_m.group(1)) if rq_m else 2000


def audit_all(hairgrp: dict[str, list[tuple[int, int]]], idx: dict[str, str]) -> list[str]:
    errors: list[str] = []
    for race in PLAYABLE:
        gear, models_rel = RACE_FOLDER[race]
        hair_dir = ANIM / gear / race / "Hair"
        models_dir = ASSETS / "Resources/Data/Animations" / models_rel / "Models"
        expected = expected_hair(race, hairgrp[race])
        on_disk = (
            {p.stem for p in hair_dir.glob("*.prefab") if p.stem.startswith(f"{race}_h_")}
            if hair_dir.is_dir()
            else set()
        )
        for name in sorted(set(expected) - on_disk):
            errors.append(f"{race}: missing hair prefab {name}")
        for name in sorted(on_disk - set(expected)):
            errors.append(f"{race}: extra hair prefab {name}")
        for name, (mesh_stem, tex_stem) in expected.items():
            prefab = hair_dir / f"{name}.prefab"
            if not prefab.is_file():
                continue
            meshes = mesh_evidence(prefab, idx)
            if not mesh_stem_matches(mesh_stem, meshes):
                errors.append(f"{prefab.relative_to(ROOT)}: mesh want {mesh_stem}, saw {meshes}")
            fbx_path = models_dir / f"{mesh_stem}.fbx"
            if not fbx_path.is_file():
                alt = next(models_dir.glob(mesh_stem[: -len("_m00_")] + "_M*" + mesh_stem.split("_m00_")[1] + ".fbx"), None)
                if alt is None and not any(
                    p.stem.lower() == mesh_stem.lower() for p in models_dir.glob("*.fbx")
                ):
                    errors.append(f"{race}: missing FBX {fbx_path}")
            if not prefab_references_material(prefab, idx, tex_stem):
                mats = material_evidence(prefab, idx)
                errors.append(f"{prefab.relative_to(ROOT)}: material want {tex_stem}, saw {mats}")
            mat_path = SYS / race / "Materials" / f"{tex_stem}.mat"
            if not mat_path.is_file():
                errors.append(f"{race}: missing material {mat_path.relative_to(ROOT)}")
                continue
            want_cutout = TABLES.naming_implies_cutout(tex_stem) and not TABLES.original_opaque_specular_shader(tex_stem)
            clip, rq = material_state(mat_path)
            if want_cutout:
                if not clip:
                    errors.append(f"{mat_path.relative_to(ROOT)}: expected alpha cutout")
                elif rq != 2450:
                    errors.append(f"{mat_path.relative_to(ROOT)}: cutout queue {rq}, want 2450")
            elif clip and rq == 2000:
                errors.append(f"{mat_path.relative_to(ROOT)}: alpha clip with opaque queue 2000")

        face_dir = ANIM / gear / race / "Faces"
        want_fbx = f"{race}_m000_f"
        if not (models_dir / f"{want_fbx}.fbx").is_file():
            errors.append(f"{race}: missing face FBX {models_dir / (want_fbx + '.fbx')}")
        for face in range(FACE_COUNT):
            prefab = face_dir / f"{race}_f_{face}.prefab"
            if not prefab.is_file():
                errors.append(f"{race}: missing face prefab {prefab.relative_to(ROOT)}")
                continue
            meshes = mesh_evidence(prefab, idx)
            if want_fbx not in meshes and not any(s.startswith(want_fbx) for s in meshes):
                errors.append(f"{prefab.relative_to(ROOT)}: face mesh want {want_fbx}, saw {meshes}")
            key = f"{race}_m000_t0{face}_f"
            if not prefab_references_material(prefab, idx, key):
                errors.append(f"{prefab.relative_to(ROOT)}: face material want {key}")
            face_mat = FACE_MATS / f"{key}.mat"
            if not face_mat.is_file():
                for folder in FACE_MAT_FALLBACK_DIRS:
                    alt = folder / f"{key}.mat"
                    if alt.is_file():
                        face_mat = alt
                        break
            if not face_mat.is_file():
                errors.append(f"{race}: missing face material {key}.mat")
    return errors


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--self-test", action="store_true")
    args = ap.parse_args()
    if args.self_test:
        pairs = [(0, 0), (1, 1), (2, 2), (-1, 3)] + [(-1, -1)] * (HAIR_STYLE_SLOTS - 4)
        assert char_create_style_count(pairs) == 4
        assert "MFighter_h_3_0_bh" in expected_hair("MFighter", pairs)
        print("audit-char-create-hair-prefabs: self-test ok")
        return 0
    if not HAIRGRP.is_file():
        print(f"FAIL: missing {HAIRGRP}", file=sys.stderr)
        return 1
    failures = audit_all(load_hairgrp(HAIRGRP), meta_index(ASSETS))
    if failures:
        print(f"FAIL: {len(failures)} char-create hair/face audit error(s):", file=sys.stderr)
        for line in failures[:80]:
            print(" ", line, file=sys.stderr)
        if len(failures) > 80:
            print(f"  ... and {len(failures) - 80} more", file=sys.stderr)
        return 1
    print(f"char-create hair/face audit: 0 errors ({len(PLAYABLE)} bodies)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
