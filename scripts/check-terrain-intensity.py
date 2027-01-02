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

Partial map folders may exist without ``*_Intensity.bytes`` while terrain intensity
bake is pending; those tiles are listed only in the shrink-only
``scripts/terrain-intensity-pending-baseline.txt``.
"""
from __future__ import annotations

import gzip
import hashlib
import re
import struct
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
MAPS = ROOT / "l2-unity/Assets/Resources/Data/Maps"
MANIFEST = ROOT / "l2-unity/docs/interlude-ref/world/terrain-intensity.tsv"
PENDING_INTENSITY = ROOT / "scripts/terrain-intensity-pending-baseline.txt"
MAP_TILE_ID = re.compile(r"^\d{2}_\d{2}$")
GRID = 257
CELL_UU = 128.0
PLANE = GRID * GRID
HEADER = struct.Struct("<4siii ff")
TILE_SIZE_UU = 32768.0
ORIGIN_OFFSET_UU = 16384.0


def load_pending_baseline() -> set[str]:
    if not PENDING_INTENSITY.is_file():
        raise FileNotFoundError(f"baseline missing: {PENDING_INTENSITY}")
    out: set[str] = set()
    for raw in PENDING_INTENSITY.read_text(encoding="utf-8").splitlines():
        line = raw.split("#", 1)[0].strip()
        if not line:
            continue
        if not MAP_TILE_ID.match(line):
            raise ValueError(f"baseline line is not a map tile id: {line!r}")
        out.add(line)
    return out


def map_tile_dirs() -> list[str]:
    out: list[str] = []
    for d in sorted(MAPS.iterdir()):
        name = d.name
        if d.is_dir() and MAP_TILE_ID.match(name):
            out.append(name)
    return out


def intensity_path(tile: str) -> Path:
    return MAPS / tile / f"{tile}_Intensity.bytes"


def check_pending_baseline(baseline: set[str]) -> list[str]:
    errors: list[str] = []
    missing_by_tile: set[str] = set()
    for tile in map_tile_dirs():
        if not intensity_path(tile).is_file():
            missing_by_tile.add(tile)
    orphans = sorted(missing_by_tile - baseline)
    if orphans:
        errors.append(
            "map tile folder(s) missing terrain intensity grid and not in shrink-only baseline "
            f"{PENDING_INTENSITY.relative_to(ROOT)}: "
            + ", ".join(orphans[:12])
            + (" ..." if len(orphans) > 12 else "")
        )
    for tile in sorted(baseline - missing_by_tile):
        errors.append(
            f"baseline lists {tile} as pending intensity but {tile}_Intensity.bytes exists — "
            f"remove its line from {PENDING_INTENSITY.relative_to(ROOT)}"
        )
    return errors


def shipped_tiles_with_intensity() -> list[str]:
    return sorted(tile for tile in map_tile_dirs() if intensity_path(tile).is_file())


def read_grid(tile: str) -> tuple[float, float, list[float], list[bytes], int]:
    path = intensity_path(tile)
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
        payloads.append(raw[cursor : cursor + PLANE])
        cursor += PLANE
    for s, hours_value in enumerate(hours):
        want = 1.5 + 3.0 * s
        if abs(hours_value - want) > 1e-4:
            raise SystemExit(f"ERROR {tile}: slice {s} at hour {hours_value}, expected {want}")
    return origin_x, origin_y, hours, payloads, len(path.read_bytes())


def main() -> int:
    baseline = load_pending_baseline()
    pending_errors = check_pending_baseline(baseline)
    if pending_errors:
        for line in pending_errors:
            print(line, file=sys.stderr)
        return 1

    tiles = shipped_tiles_with_intensity()
    if not tiles:
        raise SystemExit(f"ERROR no tiles with intensity grids under {MAPS}")

    origins: dict[tuple[float, float], str] = {}
    rows = []
    for tile in tiles:
        origin_x, origin_y, hours, payloads, gz_bytes = read_grid(tile)
        for axis, value in (("X", origin_x), ("Y", origin_y)):
            if abs(value % TILE_SIZE_UU) > 1e-3:
                raise SystemExit(
                    f"ERROR {tile}: origin {axis}={value} is not a tile corner "
                    f"(Location - {ORIGIN_OFFSET_UU:g} lands on the {TILE_SIZE_UU:g} UU grid)"
                )
        key = (origin_x, origin_y)
        if key in origins:
            raise SystemExit(f"ERROR {tile}: origin {key} already used by {origins[key]}")
        origins[key] = tile

        rows.append(
            "\t".join(
                [
                    tile,
                    str(GRID),
                    f"{CELL_UU:g}",
                    f"{origin_x:g}",
                    f"{origin_y:g}",
                    str(len(hours)),
                    ";".join(f"{h:g}" for h in hours),
                    str(gz_bytes),
                    ";".join(hashlib.sha256(p).hexdigest() for p in payloads),
                ]
            )
        )

    header = "\t".join(
        [
            "tile",
            "grid",
            "cell_uu",
            "origin_x_uu",
            "origin_y_uu",
            "slice_count",
            "slice_hours",
            "bytes_gzip",
            "slice_sha256",
        ]
    )
    expected = header + "\n" + "\n".join(rows) + "\n"
    if not MANIFEST.exists():
        raise SystemExit(f"ERROR manifest missing at {MANIFEST}")
    actual = MANIFEST.read_text(encoding="utf-8")
    if actual != expected:
        raise SystemExit(
            f"ERROR {MANIFEST.relative_to(ROOT)} does not match the shipped grids; "
            "re-run tools/interlude-extract/extract_terrain_intensity.py"
        )

    print(
        f"[terrain-intensity] {len(tiles)} tiles with grids "
        f"({len(baseline)} pending in baseline): grid, origin and manifest match"
    )
    return 0


if __name__ == "__main__":
    sys.exit(main())