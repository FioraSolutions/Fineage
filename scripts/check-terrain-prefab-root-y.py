#!/usr/bin/env python3
"""Terrain tile prefabs must carry retail UnityCorner Y on the root transform.

Runtime streaming overwrites the sheet via MapTileTerrainSheetPlacement.ApplyTerrainCorner,
but prefab roots left at Y=0 break prefab-level audits and disagree with TerrainInfo0 by ~182 m.
Checks both ground prefab families (see check-terrain-layer-contract.py).
"""

from __future__ import annotations

import re
import sys
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[1]
MAPS = REPO_ROOT / "l2-unity/Assets/Resources/Data/Maps"
UU_PER_METER = 52.5
UU_TO_UNITY = 1.0 / UU_PER_METER
HEIGHTMAP_VERTS = 256
TOL_M = 0.001

def parse_terrain_info(path: Path) -> tuple[tuple[float, float, float], tuple[float, float, float]]:
    text = path.read_text(encoding="utf-8", errors="replace")
    scale = origin = None
    for line in text.splitlines():
        if line.startswith("TerrainScale="):
            m = re.search(r"X=([-\d.]+),Y=([-\d.]+),Z=([-\d.]+)", line)
            if m:
                scale = (float(m.group(1)), float(m.group(2)), float(m.group(3)))
        elif line.startswith("Location="):
            m = re.search(r"X=([-\d.]+),Y=([-\d.]+),Z=([-\d.]+)", line)
            if m:
                origin = (float(m.group(1)), float(m.group(2)), float(m.group(3)))
    if scale is None or origin is None:
        raise ValueError(f"{path}: missing TerrainScale or Location")
    return scale, origin


def retail_unity_corner_y(scale: tuple[float, float, float], origin: tuple[float, float, float]) -> float:
    sheet_z_uu = HEIGHTMAP_VERTS * scale[2]
    corner_z_uu = origin[2] - sheet_z_uu * 0.5
    return corner_z_uu * UU_TO_UNITY


def root_transform_y(prefab_path: Path) -> float | None:
    text = prefab_path.read_text(encoding="utf-8", errors="replace")
    for block in text.split("--- !u!4 &")[1:]:
        if "m_Father: {fileID: 0}" not in block:
            continue
        m = re.search(r"m_LocalPosition: \{x: [^,]+, y: ([^,]+), z:", block)
        if m:
            return float(m.group(1))
    return None


def ground_prefab_paths(tile: str) -> list[Path]:
    base = MAPS / tile
    paths: list[Path] = []
    sheet = base / f"{tile}.prefab"
    ut = base / "UnityTerrain" / f"{tile}.prefab"
    if sheet.is_file():
        paths.append(sheet)
    if ut.is_file():
        paths.append(ut)
    return paths


def is_map_tile(name: str) -> bool:
    parts = name.split("_")
    return len(parts) == 2 and parts[0].isdigit() and parts[1].isdigit()


def main() -> int:
    failures: list[str] = []
    checked = 0
    for tile_dir in sorted(MAPS.iterdir()):
        if not tile_dir.is_dir() or not is_map_tile(tile_dir.name):
            continue
        tile = tile_dir.name
        info = tile_dir / "Meta" / "TerrainInfo0.txt"
        if not info.is_file():
            continue
        try:
            want_y = retail_unity_corner_y(*parse_terrain_info(info))
        except ValueError as ex:
            failures.append(str(ex))
            continue
        for prefab in ground_prefab_paths(tile):
            got_y = root_transform_y(prefab)
            if got_y is None:
                failures.append(f"{prefab.relative_to(REPO_ROOT)}: no root Transform")
                continue
            checked += 1
            if abs(got_y - want_y) > TOL_M:
                failures.append(
                    f"{prefab.relative_to(REPO_ROOT)}: root Y={got_y} retail UnityCorner Y={want_y} "
                    f"(delta {abs(got_y - want_y):.4f} m)"
                )

    if checked < 80:
        failures.append(f"expected >=80 ground prefab checks (49 tiles × 2 families), got {checked}")

    if failures:
        print("check-terrain-prefab-root-y: FAIL", file=sys.stderr)
        for line in failures:
            print(line, file=sys.stderr)
        return 1

    print(f"check-terrain-prefab-root-y: OK ({checked} prefabs, Y within {TOL_M} m of retail UnityCorner)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())