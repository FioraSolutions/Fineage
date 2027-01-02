#!/usr/bin/env python3
"""Headless Blender: convert umodel .pskx under export tree to .fbx (Shnok layout)."""
import os
import sys

import bpy

addon_dir = os.path.join(
    os.path.dirname(__file__),
    "../../l2-unity/Assets/Editor/L2EffectGenerator/Blender",
)
addon_dir = os.path.normpath(addon_dir)
sys.path.insert(0, addon_dir)
import io_import_scene_unreal_psa_psk_280  # noqa: E402


def convert_one(model_file: str) -> None:
    out = os.path.splitext(model_file)[0] + ".fbx"
    out = out.replace("StaticMesh" + os.sep, "").replace("StaticMesh/", "")
    if os.path.lexists(out):
        if os.path.isfile(out) and not os.path.islink(out):
            if os.path.getmtime(out) >= os.path.getmtime(model_file):
                return
        os.unlink(out)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    io_import_scene_unreal_psa_psk_280.pskimport(
        model_file,
        context=None,
        bImportmesh=True,
        bImportbone=True,
        bSpltiUVdata=False,
        fBonesize=5.0,
        fBonesizeRatio=0.6,
        bDontInvertRoot=True,
        bReorientBones=False,
        bReorientDirectly=False,
        bScaleDown=True,
        bToSRGB=True,
        error_callback=None,
    )
    _assert_no_empty_named_material_slots()
    bpy.ops.export_scene.fbx(filepath=out, use_selection=False, bake_space_transform=True)


def _assert_no_empty_named_material_slots() -> None:
    """UE2 StaticMesh Materials[] slots with geometry must not export as zero-poly groups."""
    offenders = []
    for obj in bpy.data.objects:
        if obj.type != "MESH":
            continue
        mesh = obj.data
        for idx, slot in enumerate(obj.material_slots):
            mat = slot.material
            if mat is None:
                continue
            name = mat.name.split(".")[0]
            if not name:
                continue
            count = sum(1 for p in mesh.polygons if p.material_index == idx)
            if count == 0:
                offenders.append(f"{obj.name}[{idx}]={name}")
    if offenders:
        raise RuntimeError(
            "pskx export has material slot(s) with no faces (lost UE2 submesh geometry): "
            + ", ".join(offenders)
        )


def main() -> None:
    if len(sys.argv) < 2 or not os.path.isdir(sys.argv[-1]):
        print("usage: blender -b -P pskx_to_fbx_batch.py -- <export_root>")
        return
    root = sys.argv[-1]
    model_files = []
    for dirpath, _, files in os.walk(root):
        for name in files:
            if name.endswith(".pskx") or name.endswith(".psk"):
                model_files.append(os.path.join(dirpath, name))
    model_files.sort()
    failed = []
    print("converting", len(model_files), "pskx files under", root)
    for i, path in enumerate(model_files, 1):
        if i % 25 == 0:
            print(i, "/", len(model_files), path)
        try:
            convert_one(path)
        except Exception as exc:  # one broken pskx must not abort the whole tile
            failed.append(path)
            print("FAILED", path, exc)
    print("done, failed:", len(failed))


if __name__ == "__main__":
    main()
