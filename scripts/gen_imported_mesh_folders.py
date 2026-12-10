#!/usr/bin/env python3
"""Generate Assets/StreamingAssets/Data/Meta/ImportedMeshFolders.tsv.

The original Interlude client ships every NPC body in ONE package (LineageNpcs.ukx). Our importer split
those meshes over several Resources folders (LineageNPCs, LineageNPCs4, ...), so a npcgrp reference
`LineageNPCs.a_patriarch_MElf_m00` can sit in Resources/Data/Animations/LineageNPCs4/. This table records,
from the original export index, which imported folders hold which original package:

    ukx<TAB>folder        (ukx = animations package name, lower case; folder = real Resources folder name)

A folder belongs to the ukx that exports most of the folder's asset directories; the folder must be at least
90 % covered by that single ukx, otherwise the script fails (no guessing). Order: most assets first.
`--check` exits 1 when the committed table differs from what the tree and the index give.
"""
import collections
import os
import subprocess
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import interlude_original_meshes as orig  # noqa: E402

REPO = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
ANIM = "l2-unity/Assets/Resources/Data/Animations/"
OUT = os.path.join(REPO, "l2-unity", "Assets", "StreamingAssets", "Data", "Meta", "ImportedMeshFolders.tsv")
# Folders under Animations that are not mesh packages (races, controllers, effects, weapons use other paths).
NOT_MESH_PACKAGES = {"Animator", "DarkElf", "Dwarf", "Elf", "Fighter", "Human", "Magic", "Orc", "Shaman",
                     "LineageEffect", "LineageWeapons"}


def tree_dirs(path):
    out = subprocess.check_output(["git", "ls-tree", "-d", "--name-only", "HEAD", path], cwd=REPO).decode()
    return [l.split("/")[-1] for l in out.split("\n") if l]


def build():
    meshes = orig.load()
    rows = []
    for folder in tree_dirs(ANIM):
        if folder in NOT_MESH_PACKAGES:
            continue
        assets = tree_dirs(ANIM + folder + "/")
        if not assets:
            continue
        hits = collections.Counter()
        for a in assets:
            for ukx, names in meshes.items():
                if a.lower() in names:
                    hits[ukx] += 1
        if not hits:
            raise SystemExit("folder %s: none of its %d assets is exported by an original ukx" % (folder, len(assets)))
        ukx, n = hits.most_common(1)[0]
        if n * 10 < len(assets) * 9:
            raise SystemExit("folder %s: best ukx %s covers only %d of %d assets" % (folder, ukx, n, len(assets)))
        rows.append((ukx, folder, len(assets)))
    rows.sort(key=lambda r: (r[0], -r[2], r[1]))
    return ["%s\t%s" % (u, f) for u, f, _ in rows]


def main(argv):
    text = "ukx\tfolder\n" + "\n".join(build()) + "\n"
    if "--check" in argv:
        cur = open(OUT, encoding="utf-8").read() if os.path.exists(OUT) else ""
        if cur != text:
            print("ImportedMeshFolders.tsv is stale; run scripts/gen_imported_mesh_folders.py")
            return 1
        return 0
    with open(OUT, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)
    print(text)
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
