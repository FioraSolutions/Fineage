#!/usr/bin/env python3
"""Fail CI when a shipped tile's terrain sun grid is not the official one.

Regression #2015: the terrain shader lit <c>Color0</c> from `_L2TerrainIntensityMap`,
but the grid existed only for 16_24 / 16_25 / 17_25. Every other tile sampled the
clamped edge cell of the 17_25 grid, so `along` was constant and the whole tile was
one shade. The extracted `<tile>_Intensity.bytes` plus the origin in its header is now
the only source; this guard keeps it honest without the client present:

  * every map tile folder carries `<tile>_Intensity.bytes`;
  * the blob is gzip, `L2IG` v3, 257x257, 8 slices at 1.5 .. 22.5;
  * the origin is the tile corner (`Location - 16384`), i.e. aligned to 32768 UU;
  * no two tiles share an origin;
  * the manifest `interlude-ref/world/terrain-intensity.tsv` matches the assets.

The per-slice sha256 in the manifest is what `extract_terrain_intensity.py` prints
from the original package; `--check` in that script re-derives it on the Mac.
"""
from __future__ import annotations

import gzip
import hashlib
import struct
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
MAPS = ROOT / "l2-unity/Assets/Resources/Data/Maps"
MANIFEST = ROOT / "l2-unity/docs/interlude-ref/world/terrain-intensity.tsv"
PENDING_STREAMING = ROOT / "scripts/inclient-tiles-pending-streaming-baseline.txt"
GRID = 257
CELL_UU = 128.0
PLANE = GRID * GRID
HEADER = struct.Struct("<4siii ff")
TILE_SIZE_UU = 32768.0
ORIGIN_OFFSET_UU = 16384.0


def pending_streaming_tiles() -> set[str]:
    if not PENDING_STREAMING.is_file():
        return set()
    out: set[str] = set()
    for line in PENDING_STREAMING.read_text(encoding="utf-8").splitlines():
        row = line.split("#", 1)[0].strip()
        if row:
            out.add(row)
    return out


def shipped_tiles() -> list[str]:
    skip = pending_streaming_tiles()
    out = []
    for d in sorted(MAPS.iterdir()):
        name = d.name
        if name in skip:
            continue
        if (d.is_dir() and len(name) == 5 and name[2] == "_"
                and name[0:2].isdigit() and name[3:5].isdigit()):
            out.append(name)
    return out


def read_grid(tile: str) -> tuple[float, float, list[float], list[bytes], int]:
    path = MAPS / tile / f"{tile}_Intensity.bytes"
    if not path.exists():
        raise SystemExit(f"ERROR {tile}: {path.name} missing; every shipped tile needs its grid")
    raw = path.read_bytes()
    if raw[:2] != b"\x1f\x8b":
        raise SystemExit(f"ERROR {tile}: {path.name} is not gzip")
    raw = gzip.decompress(raw)
    magic, version, grid, count, origin_x, origin_y = HEADER.unpack_from(raw, 0)
    if magic != b"L2IG":
        raise SystemExit(f"ERROR {tile}: {path.name} magic {magic!r}, expected b'L2IG'")
    if version != 3:
        raise SystemExit(f"ERROR {tile}: {path.name} header v{version}, expected v3")
    if grid != GRID:
        raise SystemExit(f"ERROR {tile}: {path.name} grid {grid}, expected {GRID}")
    if count != 8:
        raise SystemExit(f"ERROR {tile}: {path.name} has {count} slices, expected 8")
    expected = HEADER.size + count * (4 + PLANE)
    if len(raw) != expected:
        raise SystemExit(f"ERROR {tile}: {path.name} is {len(raw)} bytes, expected {expected}")

    hours: list[float] = []
    payloads: list[bytes] = []
    cursor = HEADER.size
    for s in range(count):
        hours.append(struct.unpack_from("<f", raw, cursor)[0])
        cursor += 4
        payloads.append(raw[cursor:cursor + PLANE])
        cursor += PLANE
    for s, hours_value in enumerate(hours):
        want = 1.5 + 3.0 * s
        if abs(hours_value - want) > 1e-4:
            raise SystemExit(f"ERROR {tile}: slice {s} at hour {hours_value}, expected {want}")
    return origin_x, origin_y, hours, payloads, len(path.read_bytes())


def main() -> int:
    tiles = shipped_tiles()
    if not tiles:
        raise SystemExit(f"ERROR no tile folders under {MAPS}")

    origins: dict[tuple[float, float], str] = {}
    rows = []
    for tile in tiles:
        origin_x, origin_y, hours, payloads, gz_bytes = read_grid(tile)
        for axis, value in (("X", origin_x), ("Y", origin_y)):
            if abs(value % TILE_SIZE_UU) > 1e-3:
                raise SystemExit(
                    f"ERROR {tile}: origin {axis}={value} is not a tile corner "
                    f"(Location - {ORIGIN_OFFSET_UU:g} lands on the {TILE_SIZE_UU:g} UU grid)")
        key = (origin_x, origin_y)
        if key in origins:
            raise SystemExit(f"ERROR {tile}: origin {key} already used by {origins[key]}")
        origins[key] = tile

        rows.append("\t".join([
            tile,
            str(GRID),
            f"{CELL_UU:g}",
            f"{origin_x:g}",
            f"{origin_y:g}",
            str(len(hours)),
            ";".join(f"{h:g}" for h in hours),
            str(gz_bytes),
            ";".join(hashlib.sha256(p).hexdigest() for p in payloads),
        ]))

    header = "\t".join([
        "tile", "grid", "cell_uu", "origin_x_uu", "origin_y_uu",
        "slice_count", "slice_hours", "bytes_gzip", "slice_sha256",
    ])
    expected = header + "\n" + "\n".join(rows) + "\n"
    if not MANIFEST.exists():
        raise SystemExit(f"ERROR manifest missing at {MANIFEST}")
    actual = MANIFEST.read_text(encoding="utf-8")
    if actual != expected:
        raise SystemExit(
            f"ERROR {MANIFEST.relative_to(ROOT)} does not match the shipped grids; "
            "re-run tools/interlude-extract/extract_terrain_intensity.py")

    print(f"[terrain-intensity] {len(tiles)} tiles: grid, origin and manifest match")
    return 0


if __name__ == "__main__":
    sys.exit(main())
