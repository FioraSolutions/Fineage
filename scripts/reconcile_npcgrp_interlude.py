#!/usr/bin/env python3
"""Replace Classic-chronicle npcgrp/npcname rows by the Interlude rows of the same npc id.

Npcgrp_Classic.txt comes from a Classic client. Some of its rows reference a mesh that does not exist in
the original Interlude client (package LineageNPCs4 / LineageMonsters4..16 are not in the Interlude
animations/*.ukx; or the mesh is not exported by its package). Such a row is a Classic id collision and can
never resolve to a prefab. When the Interlude dat (docs/interlude-ref/dats/npcgrp.tsv) has the same npc id,
its row is the one this client must use: the server's npcs.json names agree with it (20138 Gargoyle ->
LineageMonsters.gargoyle_m00, not Classic orc_champion).

A Classic row with mesh None counts as having no original mesh (31076 is a Classic teleport cube, in Interlude it is a Newbie Guide), unless the Interlude row is meshless too. Rows whose mesh exists in the original packages and ids absent from the Interlude dat
are not touched. Idempotent. `--check` exits 1 when a row would change.
"""
import json
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import append_interlude_npcgrp as a  # noqa: E402
import interlude_original_meshes as orig  # noqa: E402

MESH = re.compile(r"\tmesh_name=\[(.*?)\]")
NPC_ID = re.compile(r"\tnpc_id=(\d+)")
NAME_ID = re.compile(r"\tid=(\d+)")


def main(argv):
    check = "--check" in argv
    meshes = orig.load()
    grp_rows = {r[0]: r for r in a.tsv(os.path.join(a.DATS, "npcgrp.tsv"))}
    name_rows = {r[0]: r for r in a.tsv(os.path.join(a.DATS, "npcname-e.tsv"))}

    with open(a.GRP, encoding="utf-8") as f:
        lines = f.read().split("\n")
    replaced = []
    for i, line in enumerate(lines):
        m = NPC_ID.search(line)
        if not m:
            continue
        npc_id = m.group(1)
        mesh = MESH.search(line).group(1)
        row = grp_rows.get(npc_id)
        if row is None:
            continue
        interlude_mesh = row[2]
        if mesh == "None" and not interlude_mesh:
            continue  # meshless in both tables (DT_Custom teleport cubes): nothing to reconcile
        prefer_interlude = False
        if not orig.mesh_in_original(meshes, mesh):
            prefer_interlude = True
        elif interlude_mesh and mesh != interlude_mesh and orig.mesh_in_original(meshes, interlude_mesh):
            # Classic/Interlude id collision: same npc_id, both meshes exist in the Interlude
            # client — the Interlude dat row is authoritative for this client.
            prefer_interlude = True
        if not prefer_interlude:
            continue
        if not orig.mesh_in_original(meshes, interlude_mesh):
            raise SystemExit("Interlude npcgrp row %s mesh %s is not in the original packages" % (npc_id, interlude_mesh))
        new = a.grp_line(row)
        if new != line:
            lines[i] = new
            replaced.append((npc_id, mesh, row[2]))

    ids = {r[0] for r in replaced}
    with open(a.NAME, encoding="utf-8") as f:
        nlines = f.read().split("\n")
    for i, line in enumerate(nlines):
        m = NAME_ID.search(line)
        if m and m.group(1) in ids and m.group(1) in name_rows:
            nlines[i] = a.name_line(name_rows[m.group(1)])

    for npc_id, old, new in replaced:
        print("%s: %s -> %s" % (npc_id, old, new))
    print("replaced %d npcgrp rows" % len(replaced))
    if check:
        return 1 if replaced else 0
    if replaced:
        with open(a.GRP, "w", encoding="utf-8", newline="\n") as f:
            f.write("\n".join(lines))
        with open(a.NAME, "w", encoding="utf-8", newline="\n") as f:
            f.write("\n".join(nlines))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
