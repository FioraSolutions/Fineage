#!/usr/bin/env python3
"""Remove npcgrp rows whose mesh package has no ImportedMeshFolders.tsv mapping.

ModelTable.CacheNpcs requires every distinct npcgrp mesh package to appear in
``ImportedMeshFolders.tsv`` (ukx column, lower case). Rows that name a valid Interlude
package we have not imported yet cannot resolve and must not remain in
``Npcgrp_Classic.txt``. Idempotent. ``--check`` exits 1 when any row would be removed.
"""
import os
import re
import sys

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..")
FOLDERS = os.path.join(
    ROOT, "l2-unity", "Assets", "StreamingAssets", "Data", "Meta", "ImportedMeshFolders.tsv"
)
GRP = os.path.join(
    ROOT, "l2-unity", "Assets", "StreamingAssets", "Data", "Meta", "Npcgrp_Classic.txt"
)

MESH = re.compile(r"\tmesh_name=\[(.*?)\]")
NPC_ID = re.compile(r"\tnpc_id=(\d+)")


def load_mapped_packages():
    mapped = set()
    with open(FOLDERS, encoding="utf-8") as f:
        for line in f:
            line = line.strip()
            if not line or line.startswith("ukx"):
                continue
            cols = line.split("\t")
            if cols[0]:
                mapped.add(cols[0].lower())
    return mapped


def main(argv):
    check = "--check" in argv
    mapped = load_mapped_packages()
    if not mapped:
        raise SystemExit("no packages in ImportedMeshFolders.tsv")

    with open(GRP, encoding="utf-8") as f:
        lines = f.read().split("\n")
    kept, removed = [], []
    for line in lines:
        m = MESH.search(line)
        if not m:
            kept.append(line)
            continue
        mesh = m.group(1)
        if mesh == "None" or "." not in mesh:
            kept.append(line)
            continue
        pkg = mesh.split(".", 1)[0].lower()
        if pkg in mapped:
            kept.append(line)
            continue
        nid = NPC_ID.search(line)
        removed.append((nid.group(1) if nid else "?", mesh))

    for npc_id, mesh in removed[:25]:
        print("%s: %s" % (npc_id, mesh))
    if len(removed) > 25:
        print("... and %d more" % (len(removed) - 25))
    print("removed %d npcgrp rows (unmapped packages)" % len(removed))
    if check:
        return 1 if removed else 0
    if removed:
        with open(GRP, "w", encoding="utf-8", newline="\n") as f:
            f.write("\n".join(kept))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))