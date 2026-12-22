#!/usr/bin/env python3
"""Generate Assets/StreamingAssets/Data/Meta/ImportedMeshFolders.tsv.

The original Interlude client ships NPC bodies in animations/*.ukx. Our importer splits meshes
across ``Resources/Data/Animations/`` and some static props across ``Resources/Data/StaticMeshes/``.
This table records which imported folders hold which original package:

    ukx<TAB>folder<TAB>root        (root = Animations | StaticMeshes)

``--check`` exits 1 when the committed table differs from what the tree and the index give.
"""
import collections
import os
import subprocess
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import interlude_original_meshes as orig  # noqa: E402

REPO = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
ANIM = "l2-unity/Assets/Resources/Data/Animations/"
STATIC = "l2-unity/Assets/Resources/Data/StaticMeshes/"
OUT = os.path.join(REPO, "l2-unity", "Assets", "StreamingAssets", "Data", "Meta", "ImportedMeshFolders.tsv")

# Race body ukx packages live under Animations/<Race>/ but are not split like LineageNPCs.
RACE_UKX_FOLDERS = {
    "darkelf": "DarkElf",
    "dwarf": "Dwarf",
    "elf": "Elf",
    "fighter": "Fighter",
    "human": "Human",
    "magic": "Magic",
    "orc": "Orc",
    "shaman": "Shaman",
}

NOT_MESH_PACKAGES = {"Animator", "LineageEffect", "LineageWeapons"}

# npcgrp meshes imported under StaticMeshes/ (folder name matches the ukx stem).
STATIC_NPC_PACKAGES = (
    ("dropitems", "dropitems"),
    ("lineagedecos", "LineageDecos"),
)


def tree_dirs(path):
    out = subprocess.check_output(["git", "ls-tree", "-d", "--name-only", "HEAD", path], cwd=REPO).decode()
    return [l.split("/")[-1] for l in out.split("\n") if l]


def tree_file_stems(path):
    out = subprocess.check_output(["git", "ls-tree", "--name-only", "HEAD", path], cwd=REPO).decode()
    stems = []
    for l in out.split("\n"):
        if not l:
            continue
        name = l.split("/")[-1]
        if "." in name:
            stems.append(name.rsplit(".", 1)[0].lower())
    return stems


def build():
    meshes = orig.load()
    rows = []

    for folder in tree_dirs(ANIM):
        if folder in NOT_MESH_PACKAGES or folder in RACE_UKX_FOLDERS.values():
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
        rows.append((ukx, folder, "Animations", len(assets)))

    for ukx, folder in sorted(RACE_UKX_FOLDERS.items()):
        if ukx not in meshes:
            continue
        if folder not in tree_dirs(ANIM):
            continue
        prefabs = subprocess.check_output(
            ["git", "ls-tree", "--name-only", "HEAD", ANIM + folder + "/"],
            cwd=REPO,
        ).decode()
        if not prefabs.strip():
            continue
        rows.append((ukx, folder, "Animations", prefabs.count("\n")))

    for ukx, folder in STATIC_NPC_PACKAGES:
        if ukx not in meshes:
            raise SystemExit("static npc package %s is not in the original animations index" % ukx)
        if folder not in tree_dirs(STATIC):
            raise SystemExit("missing Resources/Data/StaticMeshes/%s for ukx %s" % (folder, ukx))
        assets = tree_file_stems(STATIC + folder + "/")
        names = meshes[ukx]
        if not any(a in names for a in assets):
            raise SystemExit(
                "static npc folder %s has no asset exported by %s.ukx" % (folder, ukx)
            )
        rows.append((ukx, folder, "StaticMeshes", len(assets)))

    rows.sort(key=lambda r: (r[0], r[2], -r[3], r[1]))
    return ["%s\t%s\t%s" % (u, f, root) for u, f, root, _ in rows]


def main(argv):
    text = "ukx\tfolder\troot\n" + "\n".join(build()) + "\n"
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