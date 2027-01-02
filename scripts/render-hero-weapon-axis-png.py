#!/usr/bin/env python3
"""Side-view PNG: mesh (gray), origin green, geometry tip red, geometry base blue."""
from __future__ import annotations

import json
import os
import subprocess
from pathlib import Path

import matplotlib.pyplot as plt

MODELS = Path("/agent/repos/Fineage/l2-unity/Assets/Resources/Data/Animations/LineageWeapons/Models")
OUT = Path("/opt/cursor/artifacts/hero-weapon-axis-verify")
HEROES = [
    ("6611", "the_sword_of_hero_m00_wp"),
    ("6612", "the_two_handed_sword_of_hero_m00_wp"),
    ("6616", "the_staff_of_hero_m00_wp"),
    ("6618", "the_fist_of_hero_m00_wp"),
    ("6620", "the_dualsword_of_hero_m00_wp"),
]

EXPR = r'''
import bpy, json, os
from mathutils import Vector
path=os.environ["FINEAGE_WEAPON_FBX"]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=path)
mesh=next(o for o in bpy.context.scene.objects if o.type=="MESH")
verts=[mesh.matrix_world @ v.co for v in mesh.data.vertices]
xs=[v.x for v in verts]; ys=[v.y for v in verts]
# dominant axis
spans=[max(xs)-min(xs), max(ys)-min(ys), max(max(v.z for v in verts)-min(v.z for v in verts) for v in [1])]
zs=[v.z for v in verts]
spans=[max(xs)-min(xs), max(ys)-min(ys), max(zs)-min(zs)]
axis=spans.index(max(spans))
socks={k:list(o.matrix_world.translation) for k,o in ((n,bpy.data.objects.get(n)) for n in ("Sword_Tip","Sword_Base")) if o}
# reuse geometry from verify script inline
mn=[min(xs),min(ys),min(zs)]; mx=[max(xs),max(ys),max(zs)]
lo,hi=mn[axis],mx[axis]; span=hi-lo; band=max(span*0.08,1e-5)
o1,o2=(1,2) if axis==0 else (0,2) if axis==1 else (0,1)
def cross(lo,hi):
    band_v=[v for v in verts if lo<=v[axis]<=hi]
    if len(band_v)<5: return 0.
    ys2=[v[o1] for v in band_v]; zs2=[v[o2] for v in band_v]
    return (max(ys2)-min(ys2))*(max(zs2)-min(zs2))
lc,hc=cross(lo,lo+band),cross(hi-band,hi)
tip_from_taper=lc<hc*0.85 or hc<lc*0.85
tip_at_max=tip_from_taper and (hc<lc*0.85 or (lc>=hc*0.85 and abs(hi)>=abs(lo)))
if not tip_from_taper and axis!=0:
    tip,base=socks["Sword_Tip"],socks["Sword_Base"]
else:
    tip=[hi if tip_at_max else lo, sum(v[o1] for v in verts)/len(verts), sum(v[o2] for v in verts)/len(verts)]
    base=[lo if tip_at_max else hi, tip[1], tip[2]]
    tip=[tip[0] if axis==0 else mn[0], lo if axis==1 else tip[1], lo if axis==2 else tip[2]]
if axis==0:
    proj=lambda v:(v[0],v[1])
elif axis==1:
    proj=lambda v:(v[1],v[0])
else:
    proj=lambda v:(v[2],v[1])
print(json.dumps({"axis":axis,"verts2d":[proj(v) for v in verts],"tip":proj(tip),"base":proj(base),"origin":(0,0)}))
'''


def load(fbx: Path) -> dict:
    env = {**os.environ, "FINEAGE_WEAPON_FBX": str(fbx)}
    proc = subprocess.run(["blender", "-b", "--python-expr", EXPR], capture_output=True, text=True, env=env)
    for line in proc.stdout.splitlines():
        if line.startswith("{"):
            return json.loads(line)
    raise RuntimeError(proc.stderr or proc.stdout)


def main() -> int:
    OUT.mkdir(parents=True, exist_ok=True)
    for item_id, stem in HEROES:
        data = load(MODELS / f"{stem}.fbx")
        xs = [p[0] for p in data["verts2d"]]
        ys = [p[1] for p in data["verts2d"]]
        fig, ax = plt.subplots(figsize=(12, 4))
        ax.scatter(xs, ys, s=0.3, c="#888888", alpha=0.5)
        tip, base = data["tip"], data["base"]
        ax.plot(tip[0], tip[1], "r^", markersize=12, label="tip (geometry)")
        ax.plot(base[0], base[1], "bs", markersize=10, label="base")
        ax.plot(0, 0, "g+", markersize=14, label="origin (grip)")
        ax.set_title(f"{item_id} {stem}")
        ax.set_aspect("equal")
        ax.legend(loc="upper right")
        ax.grid(True, alpha=0.3)
        out = OUT / f"{item_id}-{stem}-side.png"
        fig.savefig(out, dpi=120, bbox_inches="tight")
        plt.close(fig)
        print(out)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())