# Blender batch: compute IndependentAttachedSkeleton attach offsets for imported accessory FBX.
# Usage: blender -b -P blender_fbx_independent_attach.py -- <repo_root> <accessory_models_dir> <out_json>
"""See export_part_rig_metadata.append_accessory_fbx_entries."""
from __future__ import annotations

import json
import math
import re
import sys
from pathlib import Path

import bpy

UU_TO_METERS = 0.019

CANONICAL_BODY_FBX: dict[str, str] = {
    "fdarkelf": "DarkElf/FDarkElf/Models/FDarkElf_m001_u.fbx",
    "fdwarf": "Dwarf/FDwarf/Models/FDwarf_m001_u.fbx",
    "felf": "Elf/FElf/Models/FElf_m001_u.fbx",
    "ffighter": "Fighter/FFighter/Models/FFighter_m001_u.fbx",
    "fmagic": "Magic/FMagic/Models/FMagic_m001_u.fbx",
    "forc": "Orc/FOrc/Models/FOrc_m001_u.fbx",
    "fshaman": "Shaman/FShaman/Models/FShaman_m001_u.fbx",
    "mdarkelf": "DarkElf/MDarkElf/Models/MDarkElf_m001_u.fbx",
    "mdwarf": "Dwarf/MDwarf/Models/MDwarf_m001_u.fbx",
    "melf": "Elf/MElf/Models/MElf_m001_u.fbx",
    "mfighter": "Fighter/MFighter/Models/MFighter_m001_u.fbx",
    "mmagic": "Magic/MMagic/Models/MMagic_m001_u.fbx",
    "morc": "Orc/MOrc/Models/MOrc_m001_u.fbx",
    "mshaman": "Shaman/MShaman/Models/MShaman_m001_u.fbx",
}


def qnorm(q, ctx: str):
    mag = math.sqrt(q.w * q.w + q.x * q.x + q.y * q.y + q.z * q.z)
    if not math.isfinite(mag) or abs(mag - 1.0) > 1e-2:
        raise ValueError(f"Non-unit quaternion in {ctx}: mag={mag:.6f}")
    return q.normalized()


def matrix_to_unity_attach(rel):
    """Convert Blender bind-space rel (FBX import units ~ metres, Z-up) to Unity attach pose."""
    loc, rot, _ = rel.decompose()
    rot = qnorm(rot, "fbx_attach")
    # Mirror X like psk_delta_to_unity; treat remaining components as already metre-scale.
    px = round(-loc.x, 6)
    py = round(loc.y, 6)
    pz = round(loc.z, 6)
    qx, qy, qz, qw = rot.x, rot.y, rot.z, rot.w
    if qw < 0:
        qx, qy, qz, qw = -qx, -qy, -qz, -qw
    return [px, py, pz], [round(qx, 6), round(-qy, 6), round(-qz, 6), round(qw, 6)]


def bone_world(arm_obj, bone_name: str):
    pb = arm_obj.pose.bones[bone_name]
    return arm_obj.matrix_world @ pb.matrix


def import_body_head_inverse(body_path: Path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(body_path))
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    if "Bip01_head" not in arm.pose.bones:
        raise ValueError(f"{body_path}: missing Bip01_head")
    return bone_world(arm, "Bip01_head").inverted()


def accessory_entry(mesh: str, race: str, head_inv, acc_path: Path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(acc_path))
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    if len(arm.data.bones) == 0:
        raise ValueError(f"{acc_path}: empty armature")
    root_name = arm.data.bones[0].name
    if root_name.lower().startswith("bip01"):
        raise ValueError(f"{acc_path}: expected independent accessory, got Bip01 root '{root_name}'")
    root_world = bone_world(arm, root_name)
    rel = head_inv @ root_world
    attach_pos, attach_rot = matrix_to_unity_attach(rel)
    return {
        "mesh": mesh,
        "race": race,
        "rigClass": "IndependentAttachedSkeleton",
        "attachmentTarget": "Head",
        "rootWeightedToHead": False,
        "attachParentBone": "Bip01_head",
        "attachPos": attach_pos,
        "attachRot": attach_rot,
        "origin": [0.0, 0.0, 0.0],
        "rotOrigin": [0, 0, 0],
        "meshScale": [1.0, 1.0, 1.0],
        "rebases": [],
    }


def main() -> None:
    if "--" not in sys.argv:
        raise SystemExit("usage: blender -b -P blender_fbx_independent_attach.py -- <repo_root> <models_dir> <out_json>")
    argv = sys.argv[sys.argv.index("--") + 1 :]
    if len(argv) != 3:
        raise SystemExit("expected 3 args: repo_root accessory_models_dir out_json")
    repo_root = Path(argv[0]).resolve()
    models_dir = Path(argv[1]).resolve()
    out_json = Path(argv[2]).resolve()
    anim_root = repo_root / "l2-unity/Assets/Resources/Data/Animations"

    head_inv_by_race: dict[str, bpy.types.Matrix] = {}
    entries = []
    race_re = re.compile(r"^([MF][A-Za-z]+)_", re.I)
    accessory_re = re.compile(r"_m\d{3}_a$", re.I)

    for fbx in sorted(models_dir.glob("*.fbx")):
        mesh = fbx.stem
        m = race_re.match(mesh)
        if not m or not accessory_re.search(mesh):
            continue
        race = m.group(1).lower()
        if race not in CANONICAL_BODY_FBX:
            raise ValueError(f"{mesh}: unknown race key '{race}'")
        if race not in head_inv_by_race:
            body_path = anim_root / CANONICAL_BODY_FBX[race]
            if not body_path.is_file():
                raise FileNotFoundError(f"canonical body missing for {race}: {body_path}")
            head_inv_by_race[race] = import_body_head_inverse(body_path)
        entries.append(accessory_entry(mesh, race, head_inv_by_race[race], fbx))

    out_json.parent.mkdir(parents=True, exist_ok=True)
    out_json.write_text(json.dumps(entries, indent=2) + "\n", encoding="utf-8")
    print(f"Wrote {len(entries)} accessory entries to {out_json}")


if __name__ == "__main__":
    main()