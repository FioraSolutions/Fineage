#!/usr/bin/env python3
"""Append Interlude npcgrp / npcname rows missing from the runtime Classic tables.

Source of truth: l2-unity/docs/interlude-ref/dats/npcgrp.tsv and npcname-e.tsv (decrypted Interlude dats).
Only ids absent from Npcgrp_Classic.txt **and** Npcgrp_Interlude_pending_import.txt are written.
Rows whose mesh package is in ImportedMeshFolders.tsv go to Npcgrp_Classic.txt; the rest go to the
pending file (same row format) until those ukx packages are imported — strip_unimported_npcgrp_packages
must not see unmapped packages in the Classic table.

Runtime npcname-e.tsv is kept byte-identical to docs/interlude-ref/dats/npcname-e.tsv (#3140).
Existing Classic npcgrp rows are never touched. Idempotent.
"""
import json
import os
import sys

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "l2-unity")
DATS = os.path.join(ROOT, "docs", "interlude-ref", "dats")
META = os.path.join(ROOT, "Assets", "StreamingAssets", "Data", "Meta")
GRP = os.path.join(META, "Npcgrp_Classic.txt")
PENDING = os.path.join(META, "Npcgrp_Interlude_pending_import.txt")
REF_NAME = os.path.join(DATS, "npcname-e.tsv")
RUNTIME_NAME = os.path.join(META, "npcname-e.tsv")
FOLDERS = os.path.join(META, "ImportedMeshFolders.tsv")


def tsv(path):
    with open(path, encoding="utf-8") as f:
        rows = [l.rstrip("\n").split("\t") for l in f]
    return rows[1:]


def arr(cell):
    v = json.loads(cell)
    return "{" + ";".join("[%s]" % s for s in v if s != "") + "}"


def existing_grp_ids(path, key):
    ids = set()
    if not os.path.isfile(path):
        return ids
    with open(path, encoding="utf-8") as f:
        for line in f:
            for part in line.split("\t"):
                if part.startswith(key + "="):
                    ids.add(part.split("=", 1)[1].strip())
    return ids


def existing_name_ids(path):
    ids = set()
    if not os.path.isfile(path):
        return ids
    with open(path, encoding="utf-8") as f:
        next(f, None)
        for line in f:
            if line.strip():
                ids.add(line.split("\t", 1)[0])
    return ids


def load_mapped_packages():
    mapped = set()
    with open(FOLDERS, encoding="utf-8") as f:
        for line in f:
            line = line.strip()
            if not line or line.startswith("ukx"):
                continue
            mapped.add(line.split("\t")[0].lower())
    return mapped


def mesh_package(mesh):
    if not mesh or mesh == "None" or "." not in mesh:
        return None
    return mesh.split(".", 1)[0].lower()


def grp_line(r):
    """One Npcgrp_Classic.txt row from an npcgrp.tsv row (only fields the Interlude dat carries)."""
    npc_id, cls, mesh = r[0], r[1], r[2]
    props = ";".join(str(x) for x in json.loads(r[8]))
    speed = float(r[9])
    parts = [
        "npc_begin", "npc_id=" + npc_id, "class_name=[%s]" % cls,
        "mesh_name=[%s]" % (mesh if mesh else "None"),
        "property_list={%s}" % props, "npc_speed=%s" % repr(speed),
        "attack_sound1=" + arr(r[13]), "defense_sound1=" + arr(r[15]),
        "damage_sound=" + arr(r[17]), "attack_effect=[%s]" % r[23], "npc_end",
    ]
    return "\t".join(parts)


def name_tsv_line(r):
    """One npcname-e.tsv data row."""
    return "\t".join(r)


def append_name_lines(lines):
    if not lines:
        return
    payload = "\n".join(lines) + "\n"
    for path in (REF_NAME, RUNTIME_NAME):
        with open(path, "a", encoding="utf-8", newline="\n") as f:
            f.write(payload)


def main():
    mapped = load_mapped_packages()
    have_grp = existing_grp_ids(GRP, "npc_id") | existing_grp_ids(PENDING, "npc_id")
    have_name = existing_name_ids(REF_NAME) | existing_name_ids(RUNTIME_NAME)
    grp_lines, pending_lines, name_lines = [], [], []
    for r in tsv(os.path.join(DATS, "npcgrp.tsv")):
        if r[0] in have_grp:
            continue
        line = grp_line(r)
        pkg = mesh_package(r[2])
        if pkg is None or pkg in mapped:
            grp_lines.append(line)
        else:
            pending_lines.append(line)
    for r in tsv(REF_NAME):
        if r[0] not in have_name:
            name_lines.append(name_tsv_line(r))
    for path, lines in ((GRP, grp_lines), (PENDING, pending_lines)):
        if lines:
            with open(path, "a", encoding="utf-8", newline="\n") as f:
                f.write("\n".join(lines) + "\n")
    append_name_lines(name_lines)
    print(
        "appended npcgrp=%d pending=%d npcname=%d"
        % (len(grp_lines), len(pending_lines), len(name_lines))
    )


if __name__ == "__main__":
    sys.exit(main())