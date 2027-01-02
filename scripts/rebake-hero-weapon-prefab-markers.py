#!/usr/bin/env python3
"""Rebake Sword_Tip / Sword_Base on committed LineageWeapons hero prefabs from FBX mesh bounds.

Uses the same dominant-axis + OrientTipAndBaseEndPoints rules as WeaponHeroEffect / L2WeaponPrefabBuilder.
Refs #3021 PR2 (hero Infinity * weapons).
"""
from __future__ import annotations

import argparse
import math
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

BLENDER_PY = r'''
import bpy, json, math, os
path = os.environ["FINEAGE_WEAPON_FBX"]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=path)
mesh_objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
if not mesh_objs:
    raise SystemExit("no mesh")
o = mesh_objs[0]
vs = [o.matrix_world @ v.co for v in o.data.vertices]
xs = [v.x for v in vs]; ys = [v.y for v in vs]; zs = [v.z for v in vs]
spans = {"x": max(xs)-min(xs), "y": max(ys)-min(ys), "z": max(zs)-min(zs)}
dom = max(spans, key=spans.get)
mn = {"x": min(xs), "y": min(ys), "z": min(zs)}
mx = {"x": max(xs), "y": max(ys), "z": max(zs)}
cy = (mn["y"] + mx["y"]) / 2
cz = (mn["z"] + mx["z"]) / 2
cx = (mn["x"] + mx["x"]) / 2
if dom == "x":
    tip = [mn["x"], cy, cz]
    base = [mx["x"], cy, cz]
elif dom == "z":
    tip = [cx, cy, mn["z"]]
    base = [cx, cy, mx["z"]]
else:
    tip = [cx, mn["y"], cz]
    base = [cx, mx["y"], cz]

def orient(t, b):
    dx = t[0]-b[0]; dy = t[1]-b[1]; dz = t[2]-b[2]
    if abs(dx) >= abs(dy) and abs(dx) >= abs(dz):
        if t[0] > b[0]:
            t, b = b, t
    elif t[0]*t[0]+t[1]*t[1]+t[2]*t[2] < b[0]*b[0]+b[1]*b[1]+b[2]*b[2]:
        t, b = b, t
    return t, b

tip, base = orient(tip, base)
print(json.dumps({"tip": tip, "base": base, "span": spans[dom]}))
'''


def blender_marker_locals(fbx: Path) -> tuple[list[float], list[float], float]:
    import json

    import os

    env = {**os.environ, "FINEAGE_WEAPON_FBX": str(fbx)}
    proc = subprocess.run(
        ["blender", "-b", "--python-expr", BLENDER_PY],
        capture_output=True,
        text=True,
        check=False,
        env=env,
    )
    lines = [ln.strip() for ln in proc.stdout.splitlines() if ln.strip().startswith("{")]
    if not lines:
        raise RuntimeError(f"{fbx.name}: no JSON from blender\n{proc.stderr}\n{proc.stdout}")
    data = json.loads(lines[-1])
    return data["tip"], data["base"], float(data["span"])


def patch_prefab(prefab: Path, tip: list[float], base: list[float]) -> None:
    text = prefab.read_text(encoding="utf-8")

    def patch_name(name: str, pos: list[float]) -> None:
        nonlocal text
        pat = re.compile(
            rf"(m_Name: {re.escape(name)}\n(?:.*?\n)*?  m_LocalPosition: )"
            r"\{x: [^,]+, y: [^,]+, z: [^}]+\}",
            re.MULTILINE,
        )
        repl = rf"\1{{x: {pos[0]:.9g}, y: {pos[1]:.9g}, z: {pos[2]:.9g}}}"
        new_text, n = pat.subn(repl, text, count=1)
        if n != 1:
            raise RuntimeError(f"{prefab.name}: could not patch {name} ({n} hits)")
        text = new_text

    patch_name("Sword_Tip", tip)
    patch_name("Sword_Base", base)
    prefab.write_text(text, encoding="utf-8")


def remove_from_baseline(stems: list[str], dry_run: bool) -> None:
    if not BASELINE.is_file():
        return
    lines = BASELINE.read_text(encoding="utf-8").splitlines()
    remove = set(stems)
    out = [ln for ln in lines if ln.strip() not in remove]
    if dry_run:
        removed = [ln for ln in lines if ln.strip() in remove]
        print("baseline would remove:", removed)
        return
    BASELINE.write_text("\n".join(out) + "\n", encoding="utf-8")


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--dry-run", action="store_true")
    ap.add_argument("--stems", nargs="*", default=HERO_STEMS)
    args = ap.parse_args()

    ok = []
    for stem in args.stems:
        fbx = MODELS / f"{stem}.fbx"
        prefab = PREFABS / f"{stem}.prefab"
        if not fbx.is_file():
            print(f"skip {stem}: missing fbx", file=sys.stderr)
            continue
        if not prefab.is_file():
            print(f"skip {stem}: missing prefab", file=sys.stderr)
            continue
        tip, base, span = blender_marker_locals(fbx)
        baked = math.dist(tip, base)
        if abs(baked - span) / max(span, 1e-6) > 0.01:
            print(f"warn {stem}: span mismatch baked={baked} ref={span}", file=sys.stderr)
        print(f"{stem}: tip={tip} base={base} span={span:.4f}")
        if not args.dry_run:
            patch_prefab(prefab, tip, base)
            ok.append(stem)

    if ok and not args.dry_run:
        remove_from_baseline(ok, dry_run=False)
        print(f"patched {len(ok)} prefabs; removed from shrink baseline")
    elif args.dry_run and args.stems:
        remove_from_baseline(list(args.stems), dry_run=True)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())