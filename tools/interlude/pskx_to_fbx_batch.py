#!/usr/bin/env python3
"""Headless Blender: convert umodel .pskx under export tree to .fbx (Shnok layout)."""
import math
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


def sanitize_mesh_uvs() -> int:
    """Replace non-finite UVs so Blender FBX export does not abort the whole tile."""
    repaired = 0
    repaired_by_mesh: dict[str, int] = {}
    for mesh in bpy.data.meshes:
        if not mesh.uv_layers:
            continue
        mesh_name = mesh.name or "<unnamed-mesh>"
        mesh_repaired = 0
        for layer in mesh.uv_layers:
            for loop_index in range(len(mesh.loops)):
                uv = layer.data[loop_index].uv
                if all(math.isfinite(c) for c in uv):
                    continue
                layer.data[loop_index].uv = (0.0, 0.0)
                mesh_repaired += 1
        if mesh_repaired:
            repaired += mesh_repaired
            repaired_by_mesh[mesh_name] = mesh_repaired
    if repaired:
        for mesh_name, count in sorted(repaired_by_mesh.items()):
            print(
                f"ERROR repaired {count} non-finite UV loop(s) on mesh {mesh_name!r} before FBX export"
            )
    return repaired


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
    sanitize_mesh_uvs()
    if bpy.ops.export_scene.fbx(filepath=out, use_selection=False, bake_space_transform=True) != {"FINISHED"}:
        raise RuntimeError(f"FBX export failed for {model_file}")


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
    if failed:
        for path in failed[:20]:
            print("FAILED", path)
        if len(failed) > 20:
            print(f"... and {len(failed) - 20} more")
        sys.exit(1)


if __name__ == "__main__":
    main()
