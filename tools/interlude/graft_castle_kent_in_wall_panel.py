#!/usr/bin/env python3
"""Restore GL_CA_in_wall geometry on castle_kent_s kit meshes when psk→fbx dropped slot 17.

Shared in-wall panel (34 triangles) is identical on Front_Tower / Middle_Body; this grafts it
onto Main_Gate_Tower (Refs #2726) when retail re-export is not available.
"""
from __future__ import annotations

import sys

import bpy
import bmesh

MAT_NAME = "GL_CA_in_wall"


def material_slot_index(obj, mat_name: str) -> int:
    for i, slot in enumerate(obj.material_slots):
        if slot.material and slot.material.name.split(".")[0] == mat_name:
            return i
    return -1


def graft_in_wall(gate_fbx: str, donor_fbx: str) -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=gate_fbx)
    gate_obj = next(o for o in bpy.data.objects if o.type == "MESH")
    bpy.ops.import_scene.fbx(filepath=donor_fbx)
    donor_obj = next(o for o in bpy.data.objects if o.type == "MESH" and o is not gate_obj)

    donor_idx = material_slot_index(donor_obj, MAT_NAME)
    if donor_idx < 0:
        raise RuntimeError(f"{MAT_NAME} missing on donor {donor_fbx}")
    donor_polys = [p for p in donor_obj.data.polygons if p.material_index == donor_idx]
    donor_mesh = donor_obj.data

    gate_idx = material_slot_index(gate_obj, MAT_NAME)
    if gate_idx < 0:
        raise RuntimeError(f"{MAT_NAME} missing on gate {gate_fbx}")
    existing = sum(1 for p in gate_obj.data.polygons if p.material_index == gate_idx)
    if existing > 0:
        print("skip: gate already has", existing, MAT_NAME, "faces")
        return

    bm = bmesh.new()
    bm.from_mesh(gate_obj.data)
    donor_verts = donor_mesh.vertices
    for p in donor_polys:
        face_verts = [bm.verts.new(donor_verts[vi].co.copy()) for vi in p.vertices]
        try:
            face = bm.faces.new(face_verts)
        except ValueError:
            bm.faces.ensure_lookup_table()
            face = next(
                (
                    f
                    for f in bm.faces
                    if len(f.verts) == len(face_verts)
                    and all((fv.co - gv.co).length < 1e-4 for fv, gv in zip(face_verts, f.verts))
                ),
                None,
            )
            if face is None:
                raise
        face.material_index = gate_idx
    bm.to_mesh(gate_obj.data)
    gate_obj.data.update()
    bm.free()

    bpy.ops.object.select_all(action="DESELECT")
    gate_obj.select_set(True)
    bpy.context.view_layer.objects.active = gate_obj
    bpy.ops.export_scene.fbx(filepath=gate_fbx, use_selection=True, bake_space_transform=True)
    print("WROTE", gate_fbx)


def main() -> int:
    if len(sys.argv) < 3:
        print(
            "usage: blender -b -P graft_castle_kent_in_wall_panel.py -- "
            "<gate.fbx> <donor.fbx>",
            file=sys.stderr,
        )
        return 2
    graft_in_wall(sys.argv[-2], sys.argv[-1])
    return 0


if __name__ == "__main__":
    raise SystemExit(main())