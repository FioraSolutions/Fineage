#!/usr/bin/env python3
"""Generate StreamingAssets NPC prefab path index (string keys only).

Maps npcgrp ``Package.Mesh`` to the exact ``Resources`` asset path Unity should load,
using the same folder rules as ``ImportedMeshFolders`` and the same prefab-ranking
heuristic as ``NpcPrefabScoring`` in the client.

``--check`` exits 1 when the committed JSON differs.
"""
from __future__ import annotations

import json
import os
import re
import sys

REPO = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
RES = os.path.join(REPO, "l2-unity/Assets/Resources/")
META = os.path.join(REPO, "l2-unity/Assets/StreamingAssets/Data/Meta/")
FOLDERS_TSV = os.path.join(META, "ImportedMeshFolders.tsv")
NPCGRP_TSV = os.path.join(REPO, "l2-unity/docs/interlude-ref/dats/npcgrp.tsv")
OUT_JSON = os.path.join(META, "NpcPrefabIndex.json")

ANIM_ROOT = "Data/Animations/"
STATIC_ROOT = "Data/StaticMeshes/"

# Meshes npcgrp references but intentionally has no body (see NpcMeshless).
MESHLESS = {
    "none",
}


def load_folder_map():
    by_package: dict[str, list[tuple[str, str]]] = {}
    with open(FOLDERS_TSV, encoding="utf-8") as f:
        f.readline()
        for line in f:
            line = line.strip()
            if not line:
                continue
            cols = line.split("\t")
            if len(cols) < 2:
                continue
            ukx, folder = cols[0], cols[1]
            root = cols[2] if len(cols) >= 3 else "Animations"
            res_root = ANIM_ROOT if root.lower() == "animations" else STATIC_ROOT
            by_package.setdefault(ukx.lower(), []).append((folder, res_root))
    return by_package


def npcgrp_meshes():
    meshes: set[str] = set()
    with open(NPCGRP_TSV, encoding="utf-8") as f:
        f.readline()
        for line in f:
            if not line.strip():
                continue
            cols = line.split("\t")
            if len(cols) < 3:
                continue
            mesh = cols[2].strip()
            if mesh and mesh.lower() not in MESHLESS:
                meshes.add(mesh)
    return meshes


def prefab_paths_in(resources_folder_rel: str) -> list[str]:
    disk = os.path.join(RES, resources_folder_rel)
    if not os.path.isdir(disk):
        return []
    out: list[str] = []
    for name in os.listdir(disk):
        if name.endswith(".prefab"):
            stem = name[: -len(".prefab")]
            out.append(resources_folder_rel.rstrip("/") + "/" + stem)
    return out


def score_prefab_file(abs_prefab_path: str, asset_name: str) -> int:
    try:
        with open(abs_prefab_path, encoding="utf-8", errors="replace") as f:
            text = f.read()
    except OSError:
        return -1
    if f"m_Name: {asset_name}" not in text and f'm_Name: "{asset_name}"' not in text:
        # Still allow stem match at folder root prefab.
        base = os.path.basename(abs_prefab_path)
        if os.path.splitext(base)[0] != asset_name:
            return -1
    score = text.count("--- !u!114")  # MonoBehaviour count heuristic
    if "--- !u!143" in text or "CharacterController:" in text:
        score += 20
    if "m_Name: click_area" in text:
        score += 10
    if "MonsterEntity" in text or "NpcEntity" in text:
        score += 100
    return score


def resolve_mesh(mesh: str, by_package: dict[str, list[tuple[str, str]]]) -> str | None:
    dot = mesh.find(".")
    if dot <= 0:
        return None
    package, asset = mesh[:dot], mesh[dot + 1 :]
    entries = by_package.get(package.lower())
    if not entries:
        return None
    best_path: str | None = None
    best_score = -1
    for folder, res_root in entries:
        folder_rel = res_root + folder + "/" + asset
        disk_folder = os.path.join(RES, folder_rel)
        direct = os.path.join(disk_folder + ".prefab")
        if os.path.isfile(direct):
            sc = score_prefab_file(direct, asset)
            if sc > best_score:
                best_score = sc
                best_path = folder_rel
        if not os.path.isdir(disk_folder):
            continue
        for rel in prefab_paths_in(folder_rel):
            abs_path = os.path.join(RES, rel + ".prefab")
            sc = score_prefab_file(abs_path, asset)
            if sc > best_score:
                best_score = sc
                best_path = rel
    return best_path


def build_index():
    by_package = load_folder_map()
    meshes = npcgrp_meshes()
    entries: dict[str, str] = {}
    missing_unmapped: list[str] = []
    missing_no_prefab: list[str] = []
    for mesh in sorted(meshes, key=str.lower):
        dot = mesh.find(".")
        if dot <= 0:
            missing_unmapped.append(mesh)
            continue
        package = mesh[:dot]
        if package.lower() not in by_package:
            missing_unmapped.append(mesh)
            continue
        path = resolve_mesh(mesh, by_package)
        if path is None:
            missing_no_prefab.append(mesh)
            continue
        entries[mesh] = path
    entry_rows = [{"mesh": mesh, "path": entries[mesh]} for mesh in sorted(entries, key=str.lower)]
    return {
        "version": 1,
        "generator": "scripts/gen_npc_prefab_index.py",
        "entries": entry_rows,
        "missingUnmappedPackage": missing_unmapped,
        "missingNoPrefab": missing_no_prefab,
    }


def main():
    check = "--check" in sys.argv
    built = build_index()
    serialized = json.dumps(built, indent=2, sort_keys=True) + "\n"
    if check:
        try:
            with open(OUT_JSON, encoding="utf-8") as f:
                current = f.read()
        except OSError:
            print("NpcPrefabIndex.json is missing; run scripts/gen_npc_prefab_index.py")
            sys.exit(1)
        if current != serialized:
            print("NpcPrefabIndex.json is stale; run scripts/gen_npc_prefab_index.py")
            sys.exit(1)
        return
    os.makedirs(os.path.dirname(OUT_JSON), exist_ok=True)
    with open(OUT_JSON, "w", encoding="utf-8") as f:
        f.write(serialized)
    print(
        "Wrote %s (%d entries, %d unmapped, %d no prefab)"
        % (
            OUT_JSON,
            len(built["entries"]),
            len(built["missingUnmappedPackage"]),
            len(built["missingNoPrefab"]),
        )
    )


if __name__ == "__main__":
    main()