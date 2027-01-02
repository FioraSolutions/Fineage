#!/usr/bin/env python3
"""Shrink-only backlog + healthy orphan markers + Infinity hero axis guard (Refs #3021).

Baseline lists prefabs that still need a marker rebake. Prefabs not in the baseline must carry a non-degenerate
Sword span on disk within 1% of the mesh dominant-axis span when mesh bounds are available (FBX via Blender).
Infinity hero weapons (6611–6621) must use +X tip / −X base except fist (+Y tip). Span tolerance matches
WeaponSwordMarkerBake.ValidateBakedSpan (1%).
"""
from __future__ import annotations

import argparse
import json
import math
import os
import re
import subprocess
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
PREFAB_DIR = REPO / "l2-unity/Assets/Resources/Data/Animations/LineageWeapons"
MODELS_DIR = REPO / "l2-unity/Assets/Resources/Data/Animations/LineageWeapons/Models"
DEFAULT_BASELINE = REPO / "scripts/weapon-prefab-shrunk-markers-baseline.txt"
SPAN_RELATIVE_TOLERANCE = 0.01

# Bow: explicit +X limb tip though −X bound can be farther from origin; fist: +Y tip though −Y can be farther.
FORCE_ORIGIN_DISTANCE_EXEMPT = frozenset({"the_bow_of_hero_m00_wp", "the_fist_of_hero_m00_wp"})

INFINITY_HERO_STEMS: dict[str, str] = {
    "the_sword_of_hero_m00_wp": "x",
    "the_two_handed_sword_of_hero_m00_wp": "x",
    "the_axe_of_hero_m00_wp": "x",
    "the_mace_of_hero_m00_wp": "x",
    "the_hammer_of_hero_m00_wp": "x",
    "the_staff_of_hero_m00_wp": "x",
    "the_dagger_of_hero_m00_wp": "x",
    "the_fist_of_hero_m00_wp": "y",
    "the_bow_of_hero_m00_wp": "x",
    "the_dualsword_of_hero_m00_wp": "x",
    "the_pole_of_hero_m00_wp": "x",
}

FBX_DOMINANT_SPAN_BLENDER = r'''
import bpy, json, math, os
path = os.environ["FINEAGE_WEAPON_FBX"]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=path)
mesh = next(o for o in bpy.context.scene.objects if o.type == "MESH")
verts = [mesh.matrix_world @ v.co for v in mesh.data.vertices]
mn = [min(v[i] for v in verts) for i in range(3)]
mx = [max(v[i] for v in verts) for i in range(3)]
spans = [mx[i]-mn[i] for i in range(3)]
axis = spans.index(max(spans))
stem = os.environ.get("FINEAGE_WEAPON_STEM", "")
if stem == "the_bow_of_hero_m00_wp":
    ref = mx[0] - mn[0]
elif stem == "the_fist_of_hero_m00_wp":
    ref = mx[1] - mn[1]
else:
    ref = spans[axis]
print(json.dumps({"ref_span": ref}))
'''

_mesh_span_cache: dict[str, float] = {}


def load_baseline(path: Path) -> tuple[set[str], set[str]]:
    if not path.is_file():
        raise FileNotFoundError(f"baseline missing: {path}")
    section = "degenerate"
    degenerate: set[str] = set()
    missing: set[str] = set()
    for raw in path.read_text(encoding="utf-8").splitlines():
        line = raw.strip()
        if not line or line.startswith("#"):
            if line.startswith("# section:"):
                section = line.split(":", 1)[1].strip()
            continue
        stem = line
        if stem.endswith(".prefab"):
            stem = stem[: -len(".prefab")]
        if section == "missing_markers":
            missing.add(stem)
        else:
            degenerate.add(stem)
    return degenerate, missing


def go_file_id(text: str, marker_name: str) -> str | None:
    block_pat = re.compile(r"--- !u!1 &(\d+)\nGameObject:(.*?)(?=\n--- !u!|\Z)", re.DOTALL)
    name_pat = re.compile(rf"^\s+m_Name: {re.escape(marker_name)}\s*$", re.MULTILINE)
    for m in block_pat.finditer(text):
        if name_pat.search(m.group(2)):
            return m.group(1)
    return None


def read_marker_local(text: str, marker_name: str) -> tuple[float, float, float] | None:
    gid = go_file_id(text, marker_name)
    if not gid:
        return None
    pat = re.compile(
        rf"--- !u!4 &\d+\nTransform:\n(?:.*?\n)*?  m_GameObject: {{fileID: {gid}}}\n"
        rf"(?:.*?\n)*?  m_LocalPosition: \{{x: ([^,]+), y: ([^,]+), z: ([^}}]+)\}}",
        re.MULTILINE,
    )
    m = pat.search(text)
    if not m:
        return None
    return float(m.group(1)), float(m.group(2)), float(m.group(3))


def read_marker_span_meters(prefab_path: Path) -> float | None:
    text = prefab_path.read_text(encoding="utf-8", errors="replace")
    tip = read_marker_local(text, "Sword_Tip")
    base = read_marker_local(text, "Sword_Base")
    if tip is None or base is None:
        return None
    return math.dist(tip, base)


def validate_baked_span(reference: float, baked: float) -> tuple[bool, str]:
    if reference < 1e-6:
        return False, "reference span is zero"
    rel = abs(baked - reference) / reference
    if rel > SPAN_RELATIVE_TOLERANCE:
        return (
            False,
            f"marker span {baked:.6f}m differs from reference {reference:.6f}m by "
            f"{rel * 100:.2f}% (max {SPAN_RELATIVE_TOLERANCE * 100:.1f}%)",
        )
    return True, ""


def fbx_reference_span(stem: str) -> float | None:
    if stem in _mesh_span_cache:
        return _mesh_span_cache[stem]
    fbx = MODELS_DIR / f"{stem}.fbx"
    if not fbx.is_file():
        return None
    env = {**os.environ, "FINEAGE_WEAPON_FBX": str(fbx), "FINEAGE_WEAPON_STEM": stem}
    proc = subprocess.run(
        ["blender", "-b", "--python-expr", FBX_DOMINANT_SPAN_BLENDER],
        capture_output=True,
        text=True,
        env=env,
    )
    lines = [ln for ln in proc.stdout.splitlines() if ln.startswith("{")]
    if not lines:
        return None
    ref = float(json.loads(lines[-1])["ref_span"])
    _mesh_span_cache[stem] = ref
    return ref


def check_infinity_hero_markers() -> list[str]:
    errors: list[str] = []
    for stem, axis in INFINITY_HERO_STEMS.items():
        prefab = PREFAB_DIR / f"{stem}.prefab"
        if not prefab.is_file():
            errors.append(f"hero prefab missing: {stem}")
            continue
        text = prefab.read_text(encoding="utf-8")
        tip = read_marker_local(text, "Sword_Tip")
        base = read_marker_local(text, "Sword_Base")
        if tip is None or base is None:
            errors.append(f"{stem}: missing Sword_Tip/Sword_Base")
            continue
        if axis == "x":
            if tip[0] <= base[0]:
                errors.append(f"{stem}: expected Sword_Tip +X > Sword_Base −X (tip.x={tip[0]}, base.x={base[0]})")
        elif axis == "y":
            if tip[1] <= base[1]:
                errors.append(f"{stem}: expected Sword_Tip +Y > Sword_Base −Y (tip.y={tip[1]}, base.y={base[1]})")
        if stem not in FORCE_ORIGIN_DISTANCE_EXEMPT:
            tip_r = math.dist(tip, (0.0, 0.0, 0.0))
            base_r = math.dist(base, (0.0, 0.0, 0.0))
            if tip_r < base_r - 1e-6:
                errors.append(f"{stem}: Sword_Tip must be farther from origin than Sword_Base")
        root_id = go_file_id(text, stem)
        root_pos = read_marker_local(text, stem) if root_id else None
        if root_pos and math.dist(root_pos, (0.0, 0.0, 0.0)) > 1e-5:
            errors.append(f"{stem}: weapon root must be at (0,0,0) (got {root_pos})")
        baked = math.dist(tip, base)
        ref = fbx_reference_span(stem)
        if ref is None:
            errors.append(f"{stem}: could not read FBX reference span")
            continue
        ok, err = validate_baked_span(ref, baked)
        if not ok:
            errors.append(f"{stem}: {err}")
    return errors


def current_prefab_stems() -> set[str]:
    if not PREFAB_DIR.is_dir():
        return set()
    return {p.stem for p in PREFAB_DIR.glob("*_wp.prefab")}


def check(baseline_path: Path) -> list[str]:
    errors: list[str] = []
    errors.extend(check_infinity_hero_markers())
    degenerate, missing = load_baseline(baseline_path)
    allowed = degenerate | missing
    current = current_prefab_stems()

    orphans = sorted(current - allowed - set(INFINITY_HERO_STEMS))
    unhealthy_orphans: list[str] = []
    for stem in orphans:
        prefab = PREFAB_DIR / f"{stem}.prefab"
        span = read_marker_span_meters(prefab)
        if span is None:
            unhealthy_orphans.append(f"{stem} (missing Sword_Tip/Sword_Base)")
            continue
        if span < 1e-3:
            unhealthy_orphans.append(f"{stem} (degenerate marker span {span:.6f}m)")
    if unhealthy_orphans:
        errors.append(
            "weapon prefab(s) not in baseline and still have degenerate or missing markers "
            "(rebake with scripts/rebake-hero-weapon-prefab-markers.py or L2WeaponPrefabBuilder, "
            "or add to baseline only while still bad): "
            + ", ".join(unhealthy_orphans[:20])
            + (" ..." if len(unhealthy_orphans) > 20 else "")
        )

    for stem in sorted(allowed):
        prefab = PREFAB_DIR / f"{stem}.prefab"
        if not prefab.is_file():
            errors.append(f"baseline lists {stem} but prefab is missing: {prefab.relative_to(REPO)}")

    extra = sorted(allowed - current)
    for stem in extra:
        if stem in degenerate:
            errors.append(
                f"baseline section:degenerate lists {stem} but prefab was removed — "
                f"delete its line from {baseline_path.relative_to(REPO)}"
            )
        else:
            errors.append(
                f"baseline section:missing_markers lists {stem} but prefab was removed — "
                f"delete its line from {baseline_path.relative_to(REPO)}"
            )

    return errors


def self_test() -> None:
    degenerate, missing = load_baseline(DEFAULT_BASELINE)
    assert degenerate, "expected degenerate section entries"
    assert missing, "expected missing_markers section entries"
    assert len(degenerate & missing) == 0, "stem must not appear in both sections"
    stem = next(iter(degenerate))
    assert stem.endswith("_wp"), "baseline stems must be *_wp"
    hero = PREFAB_DIR / "the_axe_of_hero_m00_wp.prefab"
    assert hero.is_file(), "hero axe prefab required for self-test"
    text = hero.read_text(encoding="utf-8")
    root_id = go_file_id(text, "the_axe_of_hero_m00_wp")
    tip_id = go_file_id(text, "Sword_Tip")
    assert root_id and tip_id and root_id != tip_id


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--baseline", type=Path, default=DEFAULT_BASELINE)
    parser.add_argument("--check", action="store_true")
    parser.add_argument("--self-test", action="store_true")
    parser.add_argument("--heroes-only", action="store_true", help="run Infinity hero marker guard only")
    args = parser.parse_args()
    if args.self_test:
        self_test()
        print("check-weapon-prefab-marker-baseline: self-test ok")
        return 0
    if args.heroes_only:
        errors = check_infinity_hero_markers()
        if errors:
            for e in errors:
                print(e, file=sys.stderr)
            return 1
        print(f"check-hero-weapon-markers: OK ({len(INFINITY_HERO_STEMS)} hero prefabs)")
        return 0
    if not args.check:
        parser.print_help()
        return 2
    errors = check(args.baseline)
    if errors:
        for e in errors:
            print(e, file=sys.stderr)
        return 1
    degenerate, missing = load_baseline(args.baseline)
    print(
        f"check-weapon-prefab-marker-baseline: OK "
        f"({len(current_prefab_stems())} prefabs; "
        f"baseline degenerate={len(degenerate)} missing_markers={len(missing)}; "
        f"heroes={len(INFINITY_HERO_STEMS)})"
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())