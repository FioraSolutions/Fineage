#!/usr/bin/env python3
"""Report pet/summon npc prefabs missing retail soulshot1/soulshot2 attach aliases (#3053)."""

from __future__ import annotations

import json
import re
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
NPCGRP = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Npcgrp_Classic.txt"
INDEX = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/NpcPrefabIndex.json"
RESOURCES = REPO / "l2-unity/Assets/Resources"

MESH_NAME = re.compile(r"mesh_name=\[([^\]]+)\]")
CLASS_NAME = re.compile(r"class_name=\[([^\]]+)\]")


def is_beast_mesh(mesh: str, class_token: str) -> bool:
    m = mesh.lower()
    c = class_token.lower()
    if "pet_" in m or ".pet_" in c:
        return True
    if "servitor" in c:
        return True
    if "strider" in m:
        return True
    return False


def main() -> int:
    if not NPCGRP.is_file():
        print(f"check-weapon-charge-beast-meshes: skip ({NPCGRP} missing)", file=sys.stderr)
        return 0
    if not INDEX.is_file():
        print(f"check-weapon-charge-beast-meshes: skip ({INDEX} missing)", file=sys.stderr)
        return 0

    meshes: set[str] = set()
    for line in NPCGRP.read_text(encoding="utf-8", errors="replace").splitlines():
        if "npc_begin" not in line:
            continue
        mesh_match = MESH_NAME.search(line)
        if not mesh_match:
            continue
        mesh = mesh_match.group(1).strip()
        class_match = CLASS_NAME.search(line)
        class_token = class_match.group(1) if class_match else ""
        if mesh and is_beast_mesh(mesh, class_token):
            meshes.add(mesh)

    entries = {row["mesh"]: row["path"] for row in json.loads(INDEX.read_text())["entries"]}
    missing: list[str] = []
    for mesh in sorted(meshes):
        resources_path = entries.get(mesh)
        if not resources_path:
            missing.append(f"{mesh} (no NpcPrefabIndex entry)")
            continue
        prefab = RESOURCES / f"{resources_path}.prefab"
        if not prefab.is_file():
            missing.append(f"{mesh} (missing prefab {prefab.relative_to(REPO)})")
            continue
        text = prefab.read_text(encoding="utf-8", errors="replace")
        if "soulshot1" not in text and "soulshot2" not in text:
            missing.append(f"{mesh} ({resources_path})")

    if not missing:
        print(f"check-weapon-charge-beast-meshes: OK ({len(meshes)} beast meshes scanned)")
        return 0

    print("check-weapon-charge-beast-meshes: gaps (attach missing; activation audio uses pawn position):", file=sys.stderr)
    for row in missing:
        print(f"  - {row}", file=sys.stderr)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())