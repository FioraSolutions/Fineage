#!/usr/bin/env python3
"""Remove npcgrp rows whose mesh package is not an Interlude animations/*.ukx package.

Classic Npcgrp_Classic.txt still carries later-chronicle mesh packages (Branch, branch2,
LineageNPCs4, …). They cannot resolve to a prefab in an Interlude-only client and pollute
ModelTable boot. Idempotent. `--check` exits 1 when any row would be removed.
"""
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import append_interlude_npcgrp as a  # noqa: E402
import interlude_original_meshes as orig  # noqa: E402

MESH = re.compile(r"\tmesh_name=\[(.*?)\]")
NPC_ID = re.compile(r"\tnpc_id=(\d+)")


def main(argv):
    check = "--check" in argv
    meshes = orig.load()
    with open(a.GRP, encoding="utf-8") as f:
        lines = f.read().split("\n")
    kept, removed = [], []
    for line in lines:
        m = MESH.search(line)
        if not m:
            kept.append(line)
            continue
        mesh = m.group(1)
        if mesh == "None" or orig.package_in_original(meshes, mesh):
            kept.append(line)
            continue
        nid = NPC_ID.search(line)
        removed.append((nid.group(1) if nid else "?", mesh))

    for npc_id, mesh in removed[:20]:
        print("%s: %s" % (npc_id, mesh))
    if len(removed) > 20:
        print("... and %d more" % (len(removed) - 20))
    print("removed %d npcgrp rows" % len(removed))
    if check:
        return 1 if removed else 0
    if removed:
        with open(a.GRP, "w", encoding="utf-8", newline="\n") as f:
            f.write("\n".join(kept))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))