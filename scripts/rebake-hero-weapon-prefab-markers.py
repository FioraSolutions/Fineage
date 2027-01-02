#!/usr/bin/env python3
"""Rebake Sword_Tip / Sword_Base on Infinity hero prefabs from retail FBX socket positions.

Places Sword_Tip at imported Sword_Tip and Sword_Base at imported Sword_Base (no min-X heuristic).
Refs #3021 PR2.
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

SOCKET_BLENDER = r'''
import bpy, json, math, os
path = os.environ["FINEAGE_WEAPON_FBX"]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=path)
socks = {}
for obj in bpy.context.scene.objects:
    if obj.name in ("Sword_Tip", "Sword_Base"):
        p = obj.matrix_world.translation
        socks[obj.name] = [p.x, p.y, p.z]
o = [x for x in bpy.context.scene.objects if x.type == "MESH"][0]
vs = [o.matrix_world @ v.co for v in o.data.vertices]
xs = [v.x for v in vs]
ys = [v.y for v in vs]
zs = [v.z for v in vs]
spans = {"x": max(xs)-min(xs), "y": max(ys)-min(ys), "z": max(zs)-min(zs)}
dom = max(spans, key=spans.get)
span = spans[dom]
if "Sword_Tip" not in socks or "Sword_Base" not in socks:
    raise SystemExit("missing sockets")
print(json.dumps({"tip": socks["Sword_Tip"], "base": socks["Sword_Base"], "span": span}))
'''


def retail_socket_locals(fbx: Path) -> tuple[list[float], list[float], float]:
    import os

    env = {**os.environ, "FINEAGE_WEAPON_FBX": str(fbx)}
    proc = subprocess.run(
        ["blender", "-b", "--python-expr", SOCKET_BLENDER],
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
    """Resolve GameObject fileID for an exact child name (one YAML GameObject block only)."""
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
        tip, base, mesh_span = retail_socket_locals(fbx)
        baked = math.dist(tip, base)
        print(f"{stem}: tip={tip} base={base} socket_span={baked:.4f} mesh_dom={mesh_span:.4f}")
        if not args.dry_run:
            patch_prefab(prefab, stem, tip, base)
            ok.append(stem)
    if ok and not args.dry_run:
        remove_from_baseline(ok)
        print(f"patched {len(ok)} hero prefabs (retail sockets)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())