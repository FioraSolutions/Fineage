#!/usr/bin/env python3
"""Derive per-actor StaticMesh display / Lineage LOD flags for runtime bind (Refs #1688).

Source: each shipped tile's Meta t3d via ``meta_dump_resolver`` (same parser as sway).

Output: ``StreamingAssets/Data/Meta/World/staticmesh-actor-render.tsv``, one row per
placed StaticMeshActor on manifest tiles.

  python3 scripts/staticmesh_actor_render.py          # check committed TSV
  python3 scripts/staticmesh_actor_render.py --write  # regenerate
"""
from __future__ import annotations

import argparse
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, "scripts", "lib"))

import meta_dump_resolver  # noqa: E402
from sma_render_flags import CLASS_DEFAULTS, resolve_bool  # noqa: E402

UNITY = os.path.join(ROOT, "l2-unity", "Assets")
MAPS = os.path.join(UNITY, "Resources", "Data", "Maps")
MANIFEST = os.path.join(UNITY, "Resources", "Settings", "TileStreamingManifest.asset")
OUT = os.path.join(UNITY, "StreamingAssets", "Data", "Meta", "World", "staticmesh-actor-render.tsv")

HEADER = (
    "tile\tactor\tbUnlit\tbShadowCast\tbStaticLighting\tbIgnoredRange\t"
    "L2LodViewDuration\tL2CurrentLod\tRangeForIgnoredRange\thasStaticMeshInstance"
)


def load_shipped_tile_ids() -> list[str]:
    if not os.path.isfile(MANIFEST):
        raise SystemExit("TileStreamingManifest missing: " + MANIFEST)
    tiles: list[str] = []
    in_list = False
    line_re = re.compile(r"^\s*-\s*(\d+_\d+)\s*$")
    with open(MANIFEST, encoding="utf-8") as handle:
        for raw in handle:
            line = raw.rstrip("\n")
            if line.strip().startswith("prefabTileIds:"):
                in_list = True
                continue
            if not in_list:
                continue
            match = line_re.match(line)
            if match:
                tiles.append(match.group(1))
                continue
            if line.strip() and not line.strip().startswith("#"):
                break
    if not tiles:
        raise SystemExit("no prefabTileIds in " + MANIFEST)
    return tiles


def actor_flags(actor: meta_dump_resolver.Actor) -> tuple[int, int, int, int, str, str, str]:
    flags = {
        "bUnlit": actor.b_unlit,
        "bShadowCast": actor.b_shadow_cast,
        "bStaticLighting": actor.b_static_lighting,
        "bIgnoredRange": actor.b_ignored_range,
    }
    resolved = {name: resolve_bool({k: v for k, v in flags.items() if v is not None}, name)
                for name in CLASS_DEFAULTS}
    lod_dur = "" if actor.l2_lod_view_duration is None else ("%.6f" % actor.l2_lod_view_duration).rstrip("0").rstrip(".")
    lod_cur = "" if actor.l2_current_lod is None else str(actor.l2_current_lod)
    ignored_range = (
        ""
        if actor.range_for_ignored_range is None
        else ("%.6f" % actor.range_for_ignored_range).rstrip("0").rstrip(".")
    )
    return (
        1 if resolved["bUnlit"] else 0,
        1 if resolved["bShadowCast"] else 0,
        1 if resolved["bStaticLighting"] else 0,
        1 if resolved["bIgnoredRange"] else 0,
        lod_dur,
        lod_cur,
        ignored_range,
    )


def build_rows(tiles: list[str]) -> list[str]:
    rows = [HEADER]
    for tile in tiles:
        dump = meta_dump_resolver.resolve(tile, MAPS)
        if not dump.has_actors:
            continue
        for actor in dump.actors:
            unlit, shadow, static_lit, ignored, lod_dur, lod_cur, ignored_range = actor_flags(actor)
            instance = "1" if actor.has_static_mesh_instance else "0"
            rows.append(
                "\t".join(
                    (
                        tile,
                        actor.name,
                        str(unlit),
                        str(shadow),
                        str(static_lit),
                        str(ignored),
                        lod_dur,
                        lod_cur,
                        ignored_range,
                        instance,
                    )
                )
            )
    return rows


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--write", action="store_true")
    args = parser.parse_args()
    tiles = load_shipped_tile_ids()
    rows = build_rows(tiles)
    body = "\n".join(rows) + "\n"
    if args.write:
        os.makedirs(os.path.dirname(OUT), exist_ok=True)
        with open(OUT, "w", encoding="utf-8", newline="\n") as handle:
            handle.write(body)
        print("wrote %d data rows to %s" % (len(rows) - 1, OUT))
        return 0
    if not os.path.isfile(OUT):
        raise SystemExit("missing committed TSV: " + OUT)
    committed = open(OUT, encoding="utf-8").read()
    if committed != body:
        raise SystemExit(
            "staticmesh-actor-render.tsv is stale; run python3 scripts/staticmesh_actor_render.py --write"
        )
    print("staticmesh-actor-render.tsv OK (%d rows)" % (len(rows) - 1))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())