#!/usr/bin/env python3
"""Drop StaticMeshes.prefab instances that do not map to a resolved Meta placement actor.

Stale prefabs sometimes retain extra mesh copies (same package.mesh at a near-duplicate
transform) from an interrupted or merged bake. Actor positions come from
scripts/lib/meta_dump_resolver.py (the same dump the Unity bake uses).

Usage:
  python3 scripts/prune_staticmeshes_prefab_from_t3d.py --tile 18_14 [--write]
"""
from __future__ import annotations

import argparse
import os
import re
import sys
from collections import defaultdict
from pathlib import Path

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "scripts", "lib"))

import meta_dump_resolver  # noqa: E402

UU_TO_UNITY = 1.0 / 52.5
POS_TOL = 0.05  # metres in Unity space; covers float rounding (~3mm) while rejecting shifted bDeleteMe ghosts


def repo_root() -> Path:
    return Path(__file__).resolve().parents[1]


def maps_root(root: Path) -> str:
    return str(root / "l2-unity/Assets/Resources/Data/Maps")


def ue_location_to_unity(local: tuple[float, float, float]) -> tuple[float, float, float]:
    x, y, z = local
    return (y * UU_TO_UNITY, z * UU_TO_UNITY, x * UU_TO_UNITY)


def placement_actors(tile: str, maps_dir: str) -> list[tuple[str, tuple[float, float, float]]]:
    dump = meta_dump_resolver.resolve(tile, maps_dir)
    actors: list[tuple[str, tuple[float, float, float]]] = []
    for actor in dump.actors:
        pos = ue_location_to_unity((actor.x, actor.y, actor.z))
        actors.append((actor.mesh_ref, pos))
    return actors


def dist3(a: tuple[float, float, float], b: tuple[float, float, float]) -> float:
    return ((a[0] - b[0]) ** 2 + (a[1] - b[1]) ** 2 + (a[2] - b[2]) ** 2) ** 0.5


def split_yaml_documents(text: str) -> list[str]:
    return [chunk for chunk in re.split(r"(?=^--- !u!)", text, flags=re.M) if chunk.strip()]


def parse_prefab_instances(prefab_text: str) -> list[dict]:
    """Return mesh instances: game_object_id, mesh_name, position, component_ids."""
    chunks = split_yaml_documents(prefab_text)
    by_id: dict[str, str] = {c.split("&", 1)[1].split("\n", 1)[0].strip(): c for c in chunks if "&" in c[:40]}

    instances: list[dict] = []
    go_re = re.compile(r"^--- !u!1 &(\d+)\nGameObject:\n(.*?)(?=^--- !u!|\Z)", re.S | re.M)
    for go_id, body in go_re.findall(prefab_text):
        name_m = re.search(r"^\s*m_Name: (.+)$", body, re.M)
        if not name_m:
            continue
        mesh_name = name_m.group(1).strip()
        if mesh_name == "StaticMeshes" or "." not in mesh_name:
            continue
        comp_ids = [int(x) for x in re.findall(r"component: \{fileID: (\d+)\}", body)]
        transform_id = None
        for cid in comp_ids:
            chunk = by_id.get(str(cid), "")
            if chunk.startswith("--- !u!4 "):
                transform_id = cid
                break
        if transform_id is None:
            continue
        tchunk = by_id.get(str(transform_id), "")
        pos_m = re.search(
            r"m_LocalPosition: \{x: ([^,]+), y: ([^,]+), z: ([^}]+)\}", tchunk
        )
        if not pos_m:
            continue
        pos = tuple(float(pos_m.group(i)) for i in (1, 2, 3))
        instances.append(
            {
                "game_object_id": int(go_id),
                "component_ids": comp_ids,
                "mesh": mesh_name,
                "position": pos,
            }
        )
    return instances


def match_actors(
    dump_actors: list[tuple[str, tuple[float, float, float]]],
    prefab_instances: list[dict],
    pos_tol: float = POS_TOL,
) -> tuple[list[dict], list[dict]]:
    """Match prefab instances to placement actors by global closest-pair per mesh.

    Matching in ascending distance order (instead of YAML document order) guarantees an exact
    live actor is never hijacked by an earlier-listed shifted/bDeleteMe duplicate (#2548, #2549).
    """
    actor_buckets: dict[str, list[tuple[float, float, float]]] = defaultdict(list)
    for mesh_ref, pos in dump_actors:
        actor_buckets[meta_dump_resolver.canonical_mesh(mesh_ref)].append(pos)

    inst_buckets: dict[str, list[int]] = defaultdict(list)
    for idx, inst in enumerate(prefab_instances):
        inst_buckets[meta_dump_resolver.canonical_mesh(inst["mesh"])].append(idx)

    matched_indices: set[int] = set()
    for key, inst_indices in inst_buckets.items():
        candidates = actor_buckets.get(key)
        if not candidates:
            continue
        pairs: list[tuple[float, int, int]] = []
        for inst_idx in inst_indices:
            pos = prefab_instances[inst_idx]["position"]
            for cand_idx, cand_pos in enumerate(candidates):
                d = dist3(pos, cand_pos)
                if d <= pos_tol:
                    pairs.append((d, inst_idx, cand_idx))
        pairs.sort(key=lambda item: (item[0], item[1], item[2]))
        used_cands: set[int] = set()
        for _, inst_idx, cand_idx in pairs:
            if inst_idx in matched_indices or cand_idx in used_cands:
                continue
            matched_indices.add(inst_idx)
            used_cands.add(cand_idx)

    matched = [inst for idx, inst in enumerate(prefab_instances) if idx in matched_indices]
    orphans = [inst for idx, inst in enumerate(prefab_instances) if idx not in matched_indices]
    return matched, orphans


def scrub_dangling_local_file_id_refs(prefab_text: str) -> str:
    """Drop m_Children (and similar) list entries that point at removed YAML documents."""
    document_id = re.compile(r"^--- !u!\d+ &(-?\d+)", re.MULTILINE)
    local_file_id = re.compile(r"\{fileID:\s*(\d+)\}(?!\s*,\s*guid:)")

    text = prefab_text
    for _ in range(32):
        defined = {int(x) for x in document_id.findall(text)}
        missing = {
            int(x)
            for x in local_file_id.findall(text)
            if int(x) != 0 and int(x) not in defined
        }
        if not missing:
            return text
        for fid in missing:
            text = re.sub(rf"^\s*- \{{fileID: {fid}\}}\n", "", text, flags=re.M)
    return text


def remove_game_objects(prefab_text: str, go_ids: set[int]) -> str:
    if not go_ids:
        return prefab_text
    comp_ids: set[int] = set()
    chunks = split_yaml_documents(prefab_text)
    out: list[str] = []
    for chunk in chunks:
        header = chunk.split("\n", 1)[0]
        drop = False
        m = re.match(r"^--- !u!\d+ &(\d+)", header)
        if m:
            cid = int(m.group(1))
            if chunk.startswith("--- !u!1 "):
                go_m = re.search(r"^--- !u!1 &(\d+)", chunk, re.M)
                if go_m and int(go_m.group(1)) in go_ids:
                    drop = True
                    for comp in re.findall(r"component: \{fileID: (\d+)\}", chunk):
                        comp_ids.add(int(comp))
            elif cid in comp_ids or any(
                re.search(rf"m_GameObject: {{fileID: {gid}}}", chunk) for gid in go_ids
            ):
                drop = True
        if not drop:
            out.append(chunk)
    merged = "".join(out)
    for gid in go_ids:
        merged = re.sub(rf"^\s*- {{fileID: {gid}}}\n", "", merged, flags=re.M)
    return scrub_dangling_local_file_id_refs(merged)


def tiles_with_static_mesh_prefab(root: Path) -> list[str]:
    maps = root / "l2-unity/Assets/Resources/Data/Maps"
    return sorted(p.parent.name for p in maps.glob("*/StaticMeshes.prefab"))


def check_tile(root: Path, tile: str, write: bool) -> int:
    maps = maps_root(root)
    prefab_path = root / "l2-unity/Assets/Resources/Data/Maps" / tile / "StaticMeshes.prefab"
    if not prefab_path.is_file():
        print(f"{tile}: missing StaticMeshes.prefab", file=sys.stderr)
        return 1

    dump = meta_dump_resolver.resolve(tile, maps)
    if not dump.has_actors:
        print(f"{tile}: Meta placement dump has no actors ({dump.source})", file=sys.stderr)
        return 1

    prefab_text = prefab_path.read_text(encoding="utf-8")
    dump_actors = placement_actors(tile, maps)
    prefab_instances = parse_prefab_instances(prefab_text)
    matched, orphans = match_actors(dump_actors, prefab_instances)

    print(
        f"{tile}: placement actors={len(dump_actors)} prefab instances={len(prefab_instances)} "
        f"matched={len(matched)} orphans={len(orphans)}"
    )
    for inst in orphans:
        mesh = inst["mesh"]
        pos = inst["position"]
        if any(
            key in mesh
            for key in (
                "Orc_WH_in",
                "Orc_Bank",
                "Orc_BS",
                "Orc_Agit",
                "Orc_KingHall",
                "Orc_Obj_wine",
                "Orc_H01",
            )
        ):
            print(
                f"  orphan go={inst['game_object_id']} {mesh} @"
                f"({pos[0]:.3f},{pos[1]:.3f},{pos[2]:.3f})"
            )

    if orphans and not write:
        print("Re-run with --write to remove orphans from StaticMeshes.prefab", file=sys.stderr)
        return 1

    if write and orphans:
        go_ids = {inst["game_object_id"] for inst in orphans}
        pruned = remove_game_objects(prefab_text, go_ids)
        prefab_path.write_text(pruned, encoding="utf-8")
        print(f"Wrote {prefab_path} (removed {len(go_ids)} GameObjects)")

    return 0 if not orphans else (0 if write else 1)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--tile", help="Map tile id (e.g. 18_14)")
    parser.add_argument("--all-tiles", action="store_true", help="Check every tile with StaticMeshes.prefab")
    parser.add_argument("--write", action="store_true")
    args = parser.parse_args()
    if args.all_tiles == bool(args.tile):
        parser.error("Specify exactly one of --tile or --all-tiles")

    root = repo_root()
    tiles = [args.tile] if args.tile else tiles_with_static_mesh_prefab(root)
    rc = 0
    for tile in tiles:
        code = check_tile(root, tile, args.write)
        if code != 0:
            rc = code
    return rc


if __name__ == "__main__":
    raise SystemExit(main())