#!/usr/bin/env python3
"""Rebake Sword_Tip / Sword_Base on Infinity hero prefabs from mesh bounds (#3021 v3).

Tip at the mesh-bound end farther from weapon root (0,0,0); Infinity Bow forces +X / −X; Infinity Fang forces +Y / −Y.
No runtime mesh.vertices — rebake only.
"""
from __future__ import annotations

import argparse
import json
import os
import re
import subprocess
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
MODELS = REPO / "l2-unity/Assets/Resources/Data/Animations/LineageWeapons/Models"
PREFABS = REPO / "l2-unity/Assets/Resources/Data/Animations/LineageWeapons"
BASELINE = REPO / "scripts/weapon-prefab-shrunk-markers-baseline.txt"

HERO_STEMS = [
    "the_sword_of_hero_m00_wp",
    "the_two_handed_sword_of_hero_m00_wp",
    "the_axe_of_hero_m00_wp",
    "the_mace_of_hero_m00_wp",
    "the_hammer_of_hero_m00_wp",
    "the_staff_of_hero_m00_wp",
    "the_dagger_of_hero_m00_wp",
    "the_fist_of_hero_m00_wp",
    "the_bow_of_hero_m00_wp",
    "the_dualsword_of_hero_m00_wp",
    "the_pole_of_hero_m00_wp",
]

FORCE_X = {"the_bow_of_hero_m00_wp"}
FORCE_Y = {"the_fist_of_hero_m00_wp"}

BOUNDS_BLENDER = r'''
import bpy, json, math, os
path = os.environ["FINEAGE_WEAPON_FBX"]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=path)
mesh = next(o for o in bpy.context.scene.objects if o.type == "MESH")
verts = [mesh.matrix_world @ v.co for v in mesh.data.vertices]
mn = [min(v[i] for v in verts) for i in range(3)]
mx = [max(v[i] for v in verts) for i in range(3)]
cy = sum(v[1] for v in verts) / len(verts)
cz = sum(v[2] for v in verts) / len(verts)
print(json.dumps({"mn": mn, "mx": mx, "cy": cy, "cz": cz}))
'''


def mesh_bounds(fbx: Path) -> dict:
    env = {**os.environ, "FINEAGE_WEAPON_FBX": str(fbx)}
    proc = subprocess.run(
        ["blender", "-b", "--python-expr", BOUNDS_BLENDER],
        capture_output=True,
        text=True,
        env=env,
    )
    lines = [ln for ln in proc.stdout.splitlines() if ln.startswith("{")]
    if not lines:
        raise RuntimeError(f"{fbx.name}: {proc.stderr or proc.stdout}")
    return json.loads(lines[-1])


def marker_ends(stem: str, b: dict) -> tuple[list[float], list[float]]:
    mn, mx = b["mn"], b["mx"]
    cy, cz = b["cy"], b["cz"]
    if stem in FORCE_Y:
        base = [0.5 * (mn[0] + mx[0]), mn[1], 0.5 * (mn[2] + mx[2])]
        tip = [0.5 * (mn[0] + mx[0]), mx[1], 0.5 * (mn[2] + mx[2])]
        return tip, base
    if stem in FORCE_X:
        base = [mn[0], cy, cz]
        tip = [mx[0], cy, cz]
        return tip, base

    spans = [mx[i] - mn[i] for i in range(3)]
    axis = spans.index(max(spans))
    low = [0.0, 0.0, 0.0]
    hi = [0.0, 0.0, 0.0]
    low[axis] = mn[axis]
    hi[axis] = mx[axis]
    for o in (0, 1, 2):
        if o == axis:
            continue
        mid = 0.5 * (mn[o] + mx[o])
        low[o] = mid
        hi[o] = mid

    if sum(x * x for x in low) > sum(x * x for x in hi):
        low, hi = hi, low
    return hi, low


def go_file_id(text: str, marker_name: str) -> str | None:
    block_pat = re.compile(r"--- !u!1 &(\d+)\nGameObject:(.*?)(?=\n--- !u!|\Z)", re.DOTALL)
    name_pat = re.compile(rf"^\s+m_Name: {re.escape(marker_name)}\s*$", re.MULTILINE)
    for m in block_pat.finditer(text):
        if name_pat.search(m.group(2)):
            return m.group(1)
    return None


def patch_transform(text: str, go_file_id: str, pos: list[float]) -> str:
    pat = re.compile(
        rf"(--- !u!4 &\d+\nTransform:\n(?:.*?\n)*?  m_GameObject: {{fileID: {go_file_id}}}\n"
        rf"(?:.*?\n)*?  m_LocalPosition: )\{{x: [^,]+, y: [^,]+, z: [^}}]+\}}",
        re.MULTILINE,
    )
    repl = rf"\1{{x: {pos[0]:.9g}, y: {pos[1]:.9g}, z: {pos[2]:.9g}}}"
    new_text, n = pat.subn(repl, text, count=1)
    if n != 1:
        raise RuntimeError(f"Transform for GameObject fileID {go_file_id} not patched ({n})")
    return new_text


def patch_prefab(prefab: Path, stem: str, tip: list[float], base: list[float]) -> None:
    text = prefab.read_text(encoding="utf-8")
    tip_id = go_file_id(text, "Sword_Tip")
    base_id = go_file_id(text, "Sword_Base")
    if not tip_id or not base_id:
        raise RuntimeError(f"{prefab.name}: missing Sword_Tip/Sword_Base GameObject")
    text = patch_transform(text, tip_id, tip)
    text = patch_transform(text, base_id, base)
    root_id = go_file_id(text, stem)
    if root_id and root_id not in (tip_id, base_id):
        text = patch_transform(text, root_id, [0.0, 0.0, 0.0])
    prefab.write_text(text, encoding="utf-8")


def remove_from_baseline(stems: list[str]) -> None:
    if not BASELINE.is_file():
        return
    remove = set(stems)
    lines = [ln for ln in BASELINE.read_text(encoding="utf-8").splitlines() if ln.strip() not in remove]
    BASELINE.write_text("\n".join(lines) + "\n", encoding="utf-8")


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--dry-run", action="store_true")
    ap.add_argument("--stems", nargs="*", default=HERO_STEMS)
    args = ap.parse_args()

    ok = []
    for stem in args.stems:
        fbx = MODELS / f"{stem}.fbx"
        prefab = PREFABS / f"{stem}.prefab"
        bounds = mesh_bounds(fbx)
        tip, base = marker_ends(stem, bounds)
        span = sum((tip[i] - base[i]) ** 2 for i in range(3)) ** 0.5
        print(f"{stem}: tip={tip} base={base} span={span:.4f}")
        if not args.dry_run:
            patch_prefab(prefab, stem, tip, base)
            ok.append(stem)
    if ok and not args.dry_run:
        remove_from_baseline(ok)
        print(f"patched {len(ok)} hero prefabs (bounds + farther-from-origin)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())