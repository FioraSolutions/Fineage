#!/usr/bin/env python3
"""Rebake Sword_Tip / Sword_Base on Infinity hero prefabs from mesh geometry taper (#3021).

Sockets on imported FBX lie on bound extremes but Sword_Tip/Sword_Base names are wrong on some swords (6611/6612).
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

GEOM_BLENDER = r'''
import bpy, json, math, os
from mathutils import Vector
path = os.environ["FINEAGE_WEAPON_FBX"]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=path)
mesh = next(o for o in bpy.context.scene.objects if o.type == "MESH")
verts = [mesh.matrix_world @ v.co for v in mesh.data.vertices]
axis = 0
mn = [min(v[i] for v in verts) for i in range(3)]
mx = [max(v[i] for v in verts) for i in range(3)]
spans = [mx[i]-mn[i] for i in range(3)]
axis = spans.index(max(spans))
lo, hi = mn[axis], mx[axis]
span = hi - lo
band = max(span * 0.08, 1e-5)
o1, o2 = (1, 2) if axis==0 else (0, 2) if axis==1 else (0, 1)

def cross(lo, hi):
    band_v = [v for v in verts if lo <= v[axis] <= hi]
    if len(band_v) < 5: return 0.0
    ys = [v[o1] for v in band_v]; zs = [v[o2] for v in band_v]
    return (max(ys)-min(ys)) * (max(zs)-min(zs))

lc, hc = cross(lo, lo+band), cross(hi-band, hi)
if lc < hc * 0.85: tip_at_max = False
elif hc < lc * 0.85: tip_at_max = True
else: tip_at_max = abs(hi) >= abs(mn[axis] if axis else lo)

def pt(c):
    cy = sum(v[o1] for v in verts if abs(v[axis]-c)<1e-3)/max(1,len([1 for v in verts if abs(v[axis]-c)<1e-3]))
    cz = sum(v[o2] for v in verts if abs(v[axis]-c)<1e-3)/max(1,len([1 for v in verts if abs(v[axis]-c)<1e-3]))
    p = [0,0,0]; p[axis]=c; p[o1]=cy if cy else 0; p[o2]=cz if cz else 0
    return p

tip_from_taper = lc < hc * 0.85 or hc < lc * 0.85
socks = {o.name: list(o.matrix_world.translation) for o in bpy.context.scene.objects if o.name in ("Sword_Tip", "Sword_Base")}
use_sockets = axis != 0 or not tip_from_taper
if use_sockets:
    tip = socks["Sword_Tip"]
    base = socks["Sword_Base"]
else:
    tip = pt(hi if tip_at_max else lo)
    base = pt(lo if tip_at_max else hi)
print(json.dumps({"tip": tip, "base": base, "span": span, "tip_from_taper": tip_from_taper, "use_sockets": use_sockets}))
'''


def geometry_marker_locals(fbx: Path) -> tuple[list[float], list[float], float]:
    env = {**os.environ, "FINEAGE_WEAPON_FBX": str(fbx)}
    proc = subprocess.run(
        ["blender", "-b", "--python-expr", GEOM_BLENDER],
        capture_output=True,
        text=True,
        env=env,
    )
    lines = [ln for ln in proc.stdout.splitlines() if ln.startswith("{")]
    if not lines:
        raise RuntimeError(f"{fbx.name}: {proc.stderr or proc.stdout}")
    data = json.loads(lines[-1])
    return data["tip"], data["base"], float(data["span"])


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
        tip, base, span = geometry_marker_locals(fbx)
        print(f"{stem}: geom_tip={tip} geom_base={base} span={span:.4f}")
        if not args.dry_run:
            patch_prefab(prefab, stem, tip, base)
            ok.append(stem)
    if ok and not args.dry_run:
        remove_from_baseline(ok)
        print(f"patched {len(ok)} hero prefabs (geometry taper)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())