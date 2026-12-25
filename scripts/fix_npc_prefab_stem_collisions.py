#!/usr/bin/env python3
"""Rename indexed NPC .prefab files that share a stem with a model file to <stem>_npc.prefab."""
from __future__ import annotations

import json
import os
import sys

REPO = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
RES = os.path.join(REPO, "l2-unity/Assets/Resources/")
INDEX_JSON = os.path.join(
    REPO, "l2-unity/Assets/StreamingAssets/Data/Meta/NpcPrefabIndex.json"
)
MODEL_EXTS = frozenset({".fbx", ".obj", ".dae", ".blend", ".glb", ".gltf"})
NPC_PREFAB_SUFFIX = "_npc"


def load_indexed_asset_stems() -> set[str]:
    with open(INDEX_JSON, encoding="utf-8") as f:
        data = json.load(f)
    stems: set[str] = set()
    for row in data.get("entries", []):
        mesh = row.get("mesh", "")
        dot = mesh.find(".")
        if dot <= 0:
            continue
        stems.add(mesh[dot + 1 :].lower())
    return stems


def folder_has_model_collision(folder: str, stem: str) -> bool:
    if not os.path.isdir(folder):
        return False
    for name in os.listdir(folder):
        path = os.path.join(folder, name)
        if not os.path.isfile(path):
            continue
        other_stem, ext = os.path.splitext(name)
        if other_stem.lower() != stem.lower():
            continue
        if ext.lower() in MODEL_EXTS:
            return True
    return False


def rename_pair(folder: str, stem: str) -> bool:
    old_prefab = os.path.join(folder, stem + ".prefab")
    old_meta = old_prefab + ".meta"
    new_stem = stem + NPC_PREFAB_SUFFIX
    new_prefab = os.path.join(folder, new_stem + ".prefab")
    new_meta = new_prefab + ".meta"
    if not os.path.isfile(old_prefab):
        return False
    if os.path.isfile(new_prefab):
        return False
    os.rename(old_prefab, new_prefab)
    if os.path.isfile(old_meta):
        os.rename(old_meta, new_meta)
    return True


def main() -> int:
    dry = "--dry-run" in sys.argv
    indexed_stems = load_indexed_asset_stems()
    renamed = 0
    for dirpath, _, files in os.walk(RES):
        prefab_stems = {
            os.path.splitext(f)[0]
            for f in files
            if f.endswith(".prefab") and not f.endswith(NPC_PREFAB_SUFFIX + ".prefab")
        }
        for stem in sorted(prefab_stems):
            if stem.lower() not in indexed_stems:
                continue
            if not folder_has_model_collision(dirpath, stem):
                continue
            path = os.path.join(dirpath, stem + ".prefab")
            if dry:
                print("would rename", path)
            elif rename_pair(dirpath, stem):
                print("renamed", path)
            renamed += 1
    print("indexed collision prefab renames:", renamed)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())