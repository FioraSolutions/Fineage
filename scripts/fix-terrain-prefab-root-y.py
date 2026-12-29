#!/usr/bin/env python3
"""Set terrain ground prefab root Y to retail L2Ue2Terrain.UnityCorner (TerrainInfo0).

Only touches root transforms (m_Father fileID 0). X/Z are unchanged so mesh/collider local
geometry stays put; runtime already overrides world position via ApplyTerrainCorner.
"""

from __future__ import annotations

import re
import sys
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[1]
MAPS = REPO_ROOT / "l2-unity/Assets/Resources/Data/Maps"
UU_TO_UNITY = 1.0 / 52.5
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
    return (origin[2] - sheet_z_uu * 0.5) * UU_TO_UNITY


def patch_root_y(prefab_path: Path, want_y: float) -> bool:
    text = prefab_path.read_text(encoding="utf-8", errors="replace")
    parts = text.split("--- !u!4 &")
    if len(parts) < 2:
        return False
    changed = False
    out = [parts[0]]
    for block in parts[1:]:
        if "m_Father: {fileID: 0}" in block:

            def repl(m: re.Match[str]) -> str:
                nonlocal changed
                cur = float(m.group(4))
                if abs(cur - want_y) <= TOL_M:
                    return m.group(0)
                changed = True
                new_y = f"{want_y:.8g}"
                return f"{m.group(1)}{m.group(2)}{m.group(3)}{new_y}{m.group(5)}"

            block = re.sub(
                r"(\s*m_LocalPosition: \{x: )([^,]+)(, y: )([^,]+)(, z: [^}]+\})",
                repl,
                block,
                count=1,
            )
        out.append("--- !u!4 &" + block)
    if changed:
        prefab_path.write_text("".join(out), encoding="utf-8")
    return changed


def is_map_tile(name: str) -> bool:
    parts = name.split("_")
    return len(parts) == 2 and parts[0].isdigit() and parts[1].isdigit()


def main() -> int:
    fixed: list[str] = []
    for tile_dir in sorted(MAPS.iterdir()):
        if not tile_dir.is_dir() or not is_map_tile(tile_dir.name):
            continue
        tile = tile_dir.name
        info = tile_dir / "Meta" / "TerrainInfo0.txt"
        if not info.is_file():
            continue
        want_y = retail_unity_corner_y(*parse_terrain_info(info))
        for prefab in (
            tile_dir / f"{tile}.prefab",
            tile_dir / "UnityTerrain" / f"{tile}.prefab",
        ):
            if not prefab.is_file():
                continue
            if patch_root_y(prefab, want_y):
                fixed.append(str(prefab.relative_to(REPO_ROOT)))
    for path in fixed:
        print("fixed", path)
    print(f"fix-terrain-prefab-root-y: {len(fixed)} prefab(s) updated")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())