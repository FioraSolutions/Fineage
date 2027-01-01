#!/usr/bin/env python3
"""Ensure every Meta t3d StaticMeshActor has explicit UE2 collision flags (#2815).

Reads the official lossless map dump (with Engine.StaticMeshActor class defaults) and
patches committed ``Meta/<tile>.t3d`` files in place.
"""
from __future__ import annotations

import argparse
import os
import sys

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
MAPS = os.path.join(REPO, "l2-unity", "Assets", "Resources", "Data", "Maps")
sys.path.insert(0, os.path.join(REPO, "scripts", "lib"))
sys.path.insert(0, os.path.join(REPO, "tools", "interlude-extract"))

import meta_dump_resolver  # noqa: E402
from reconcile_sma_actors import official_exports  # noqa: E402
from sma_collision_flags import (  # noqa: E402
    count_missing_collision_flags,
    patch_t3d_static_mesh_collision,
    resolve_collision_flags_from_dump_properties,
)


def flags_for_tile(tile: str) -> dict[str, dict[str, bool]]:
    exports = official_exports(tile)
    return {
        name: resolve_collision_flags_from_dump_properties(export.get("properties"))
        for name, export in exports.items()
    }


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--tile", action="append", help="tile id (default: every committed map)")
    parser.add_argument("--write", action="store_true", help="patch t3d files")
    parser.add_argument("--check", action="store_true", help="fail when any actor lacks flags")
    args = parser.parse_args()
    if not args.write and not args.check:
        args.check = True

    tiles = args.tile or sorted(
        name for name in os.listdir(MAPS)
        if name != "Meta" and os.path.isdir(os.path.join(MAPS, name))
    )

    failed = False
    for tile in tiles:
        try:
            dump = meta_dump_resolver.resolve(tile, MAPS)
        except meta_dump_resolver.MetaDumpConflict as ex:
            failed = True
            print(str(ex), file=sys.stderr)
            continue
        t3d_path = dump.t3d_path
        if not t3d_path:
            continue
        with open(t3d_path, encoding="utf-8") as handle:
            text = handle.read()

        missing = count_missing_collision_flags(text)
        if args.check and missing:
            failed = True
            print("%s: %d StaticMeshActor(s) missing collision flag line(s)" % (tile, len(missing)))
            for name, flags in missing[:5]:
                print("  %s: %s" % (name, ", ".join(flags)))
            if len(missing) > 5:
                print("  ... and %d more" % (len(missing) - 5))

        if args.write and missing:
            flag_map = flags_for_tile(tile)
            patched, count = patch_t3d_static_mesh_collision(text, flag_map)
            if count > 0:
                with open(t3d_path, "w", encoding="utf-8", newline="") as handle:
                    handle.write(patched)
                print("%s: wrote %d collision flag line(s) to %s" % (tile, count, t3d_path))

    if failed:
        print("\npatch_t3d_sma_collision: run with --write to insert flags from the official dump",
              file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())