#!/usr/bin/env python3
"""Verify StaticMeshSunMasksRemapped.json actor names match live t3d placements (Refs #1688).

Fails when a remapped mask row names an actor that is not in the tile's Meta t3d dump.
Instance coverage gaps (t3d instance without mask) are reported but do not fail unless
``--require-instance-coverage`` is set (Mac remap pass may be pending).

  python3 scripts/check_staticmesh_sun_mask_coverage.py
"""
from __future__ import annotations

import argparse
import json
import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, "scripts", "lib"))

import meta_dump_resolver  # noqa: E402

MAPS = os.path.join(ROOT, "l2-unity", "Assets", "Resources", "Data", "Maps")
TSV = os.path.join(
    ROOT, "l2-unity", "Assets", "StreamingAssets", "Data", "Meta", "World", "staticmesh-actor-render.tsv"
)
REMAPPED = "StaticMeshSunMasksRemapped.json"


def instance_actors_from_tsv(tile: str) -> set[str]:
    names: set[str] = set()
    with open(TSV, encoding="utf-8") as handle:
        header = handle.readline().rstrip("\n").split("\t")
        tile_col = header.index("tile")
        actor_col = header.index("actor")
        inst_col = header.index("hasStaticMeshInstance")
        for line in handle:
            cells = line.rstrip("\n").split("\t")
            if len(cells) <= inst_col or cells[tile_col] != tile:
                continue
            if cells[inst_col] == "1":
                names.add(cells[actor_col])
    return names


def mask_actors(tile: str) -> list[str] | None:
    path = os.path.join(MAPS, tile, "Meta", REMAPPED)
    if not os.path.isfile(path):
        return None
    data = json.load(open(path, encoding="utf-8"))
    actors = data.get("actors") if isinstance(data, dict) else None
    if not isinstance(actors, list):
        raise SystemExit(tile + ": " + REMAPPED + " has no actors array")
    return [entry["actor"] for entry in actors if isinstance(entry, dict) and entry.get("actor")]


def tiles_with_masks() -> list[str]:
    return sorted(
        name
        for name in os.listdir(MAPS)
        if os.path.isfile(os.path.join(MAPS, name, "Meta", REMAPPED))
    )


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument(
        "--require-instance-coverage",
        action="store_true",
        help="fail when a t3d StaticMeshInstance actor has no remapped mask row",
    )
    args = parser.parse_args()
    errors: list[str] = []
    notes: list[str] = []
    for tile in tiles_with_masks():
        live = {a.name for a in meta_dump_resolver.resolve(tile, MAPS).actors}
        masked = mask_actors(tile)
        assert masked is not None
        orphans = sorted({name for name in masked if name not in live})
        if orphans:
            errors.append(
                "%s: %d orphan %s actor(s) not in t3d (first: %s)"
                % (tile, len(orphans), REMAPPED, orphans[0])
            )
        instances = instance_actors_from_tsv(tile)
        if instances:
            masked_set = set(masked)
            missing = sorted(instances - masked_set)
            if missing:
                message = "%s: %d t3d instance actor(s) without %s (first: %s)" % (
                    tile,
                    len(missing),
                    REMAPPED,
                    missing[0],
                )
                if args.require_instance_coverage:
                    errors.append(message)
                else:
                    notes.append(message)
    for line in notes:
        print(line)
    if errors:
        for line in errors:
            print(line, file=sys.stderr)
        return 1
    print("staticmesh sun-mask coverage OK (%d tile(s))" % len(tiles_with_masks()))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())