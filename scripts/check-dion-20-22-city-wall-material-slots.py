#!/usr/bin/env python3
"""Dion 20_22 city-wall DS_Wall_obj placements must carry all three retail material slots (#3541).

UE2 props (Dion_SV_S/StaticMesh/DS_Wall_obj.props.txt) declare di_gatewall1, di_s_inwall, di_s_wall09.
The FBX ships three submeshes; baking only slot 2 leaves gate/inwall geometry invisible in play.
"""
from __future__ import annotations

import argparse
import re
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
PREFAB = REPO / "l2-unity/Assets/Resources/Data/Maps/20_22/StaticMeshes.prefab"
MESH_REF = "Dion_SV_S.DS_Wall_obj"
EXPECTED_MAT_GUIDS = (
    "77fec37bd1533e044912f7a07c531790",  # di_gatewall1.mat
    "ab5ecec6b0647544eb4d94006ba9bc38",  # di_s_inwall.mat
    "1c8fb1a68bb22b740be0c7ebf8449537",  # di_s_wall09.mat
)
# NW Dion town perimeter wall ring (retail t3d); playtest gap was between 1640 and 1655.
NW_DS_WALL_OBJ_ACTORS = frozenset(
    {
        "StaticMeshActor1640",
        "StaticMeshActor1643",
        "StaticMeshActor1644",
        "StaticMeshActor1645",
        "StaticMeshActor1647",
        "StaticMeshActor1649",
        "StaticMeshActor1650",
        "StaticMeshActor1653",
        "StaticMeshActor1654",
        "StaticMeshActor1655",
        "StaticMeshActor1657",
        "StaticMeshActor1658",
    }
)

MATERIALS_BLOCK = (
    "  m_Materials:\n"
    f"  - {{fileID: 2100000, guid: {EXPECTED_MAT_GUIDS[0]}, type: 2}}\n"
    f"  - {{fileID: 2100000, guid: {EXPECTED_MAT_GUIDS[1]}, type: 2}}\n"
    f"  - {{fileID: 2100000, guid: {EXPECTED_MAT_GUIDS[2]}, type: 2}}\n"
)


def parse_wall_obj_actors(text: str) -> dict[str, list[str]]:
    """Return actor name -> material guids for DS_Wall_obj meshRef blocks."""
    actors: dict[str, list[str]] = {}
    for name_m in re.finditer(r"m_Name: (StaticMeshActor\d+)", text):
        name = name_m.group(1)
        start = name_m.start()
        end = text.find("m_Name: StaticMeshActor", start + 1)
        if end < 0:
            end = len(text)
        block = text[start:end]
        if f"meshRef: {MESH_REF}" not in block:
            continue
        mr = re.search(r"MeshRenderer:.*?m_Materials:(.*?)m_StaticBatchInfo", block, re.DOTALL)
        if not mr:
            actors[name] = []
            continue
        guids = re.findall(r"guid: ([a-f0-9]{32})", mr.group(1))
        actors[name] = guids
    return actors


def collect_errors(actors: dict[str, list[str]]) -> list[str]:
    errors: list[str] = []
    if not actors:
        errors.append(f"{PREFAB.relative_to(REPO)}: no {MESH_REF} actors found")
        return errors
    for name, guids in sorted(actors.items()):
        if list(guids) != list(EXPECTED_MAT_GUIDS):
            errors.append(
                f"{name} ({MESH_REF}): expected 3 slots {EXPECTED_MAT_GUIDS}, got {guids}"
            )
    missing_nw = sorted(NW_DS_WALL_OBJ_ACTORS - set(actors))
    if missing_nw:
        errors.append(f"NW perimeter actors missing {MESH_REF}: {', '.join(missing_nw)}")
    return errors


def fix_prefab(text: str) -> tuple[str, int]:
    fixed = 0
    markers = [m.start() for m in re.finditer(r"m_Name: (StaticMeshActor\d+)", text)]
    if not markers:
        return text, 0
    out_parts: list[str] = []
    for i, start in enumerate(markers):
        end = markers[i + 1] if i + 1 < len(markers) else len(text)
        block = text[start:end]
        if f"meshRef: {MESH_REF}" not in block:
            out_parts.append(block)
            continue
        actors = parse_wall_obj_actors(block)
        if actors and all(g == list(EXPECTED_MAT_GUIDS) for g in actors.values()):
            out_parts.append(block)
            continue
        new_block, n = re.subn(
            r"  m_Materials:\n(?:  - \{fileID: 2100000, guid: [a-f0-9]{32}, type: 2\}\n)+",
            MATERIALS_BLOCK,
            block,
            count=1,
        )
        if n != 1:
            raise SystemExit(
                "check-dion-20-22-city-wall-material-slots: could not patch MeshRenderer materials block"
            )
        fixed += 1
        out_parts.append(new_block)
    head = text[: markers[0]]
    return head + "".join(out_parts), fixed


def self_test() -> None:
    sample = (
        "--- !u!1 &1\n"
        "GameObject:\n"
        "  m_Name: StaticMeshActor1640\n"
        "--- !u!114 &2\n"
        "MonoBehaviour:\n"
        "  meshRef: Dion_SV_S.DS_Wall_obj\n"
        "--- !u!23 &3\n"
        "MeshRenderer:\n"
        "  m_Materials:\n"
        "  - {fileID: 2100000, guid: 1c8fb1a68bb22b740be0c7ebf8449537, type: 2}\n"
        "  m_StaticBatchInfo:\n"
    )
    actors = parse_wall_obj_actors(sample)
    assert actors["StaticMeshActor1640"] == ["1c8fb1a68bb22b740be0c7ebf8449537"]
    patched, n = fix_prefab(sample)
    assert n == 1
    assert parse_wall_obj_actors(patched)["StaticMeshActor1640"] == list(EXPECTED_MAT_GUIDS)
    print("check-dion-20-22-city-wall-material-slots: self-test ok")


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--self-test", action="store_true")
    parser.add_argument("--fix", action="store_true", help="Rewrite 20_22 StaticMeshes.prefab material slots")
    args = parser.parse_args()
    if args.self_test:
        self_test()
        return 0
    if not PREFAB.is_file():
        raise SystemExit(f"missing {PREFAB}")
    text = PREFAB.read_text(encoding="utf-8")
    actors = parse_wall_obj_actors(text)
    errors = collect_errors(actors)
    if args.fix:
        if not errors:
            print("check-dion-20-22-city-wall-material-slots: already ok")
            return 0
        text, n = fix_prefab(text)
        PREFAB.write_text(text, encoding="utf-8")
        actors = parse_wall_obj_actors(text)
        errors = collect_errors(actors)
        print(f"check-dion-20-22-city-wall-material-slots: patched {n} actor(s)")
    if errors:
        print("check-dion-20-22-city-wall-material-slots: FAIL", file=sys.stderr)
        for e in errors:
            print("  " + e, file=sys.stderr)
        return 1
    print("check-dion-20-22-city-wall-material-slots: ok")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())