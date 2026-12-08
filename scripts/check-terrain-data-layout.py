#!/usr/bin/env python3
"""Every baked tile keeps its terrain artifacts in one folder: ``UnityTerrain/``.

A tile used to be able to keep its ``TerrainData`` (``<tile>.asset``), its terrain prefab and its
per-layer ``.asset`` files under ``<tile>/TerrainData/`` instead of ``<tile>/UnityTerrain/``. The loader
checked one folder and then the other, so a tile that used the other layout was silently loaded with a
``TerrainData`` of size ``(0, 0, 0)`` and failed much later with an unrelated error.

The layout is now single-path: ``L2InterludeMapPaths.TerrainAssetFolder`` points at ``UnityTerrain/`` and
nothing else, and a missing asset throws naming the tile. This guard keeps a stray ``TerrainData/`` (or a
terrain prefab / ``TerrainData`` asset anywhere outside ``UnityTerrain/``) from landing in the repo again.

Fails when a tile has:

* a ``TerrainData/`` directory at all;
* a ``<tile>.prefab`` at the tile root that is a Terrain prefab (the ground belongs in ``UnityTerrain/``);
* a ``<tile>.asset`` that serialises a ``TerrainData`` outside ``UnityTerrain/``.
"""

from __future__ import annotations

import re
import sys
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[1]
MAPS = REPO_ROOT / "l2-unity/Assets/Resources/Data/Maps"
CANONICAL = "UnityTerrain"
TILE_DIR = re.compile(r"^\d+_\d+$")


def tiles() -> list[Path]:
    return sorted(p for p in MAPS.iterdir() if p.is_dir() and TILE_DIR.fullmatch(p.name))


def looks_like_terrain_asset(path: Path) -> bool:
    """A TerrainData asset declares ``m_TerrainData:`` (or the Terrain script guid block) in its YAML."""
    head = path.read_text(encoding="utf-8", errors="ignore")[:4000]
    return "TerrainData:" in head or "m_Heightmap:" in head


def looks_like_terrain_prefab(path: Path) -> bool:
    text = path.read_text(encoding="utf-8", errors="ignore")
    return "!u!218 &" in text or "TerrainCollider:" in text


def main() -> int:
    problems: list[str] = []
    checked = 0

    for tile in tiles():
        name = tile.name
        checked += 1

        stray_dir = tile / "TerrainData"
        if stray_dir.is_dir():
            problems.append(
                f"{stray_dir.relative_to(REPO_ROOT)}: TerrainData folder must not exist; "
                f"terrain assets belong in {name}/{CANONICAL}/"
            )

        canonical = tile / CANONICAL
        for asset in sorted(tile.glob("*.asset")):
            if asset.name.startswith(name + "_layer_"):
                problems.append(
                    f"{asset.relative_to(REPO_ROOT)}: terrain layer asset outside {name}/{CANONICAL}/"
                )
            elif looks_like_terrain_asset(asset):
                problems.append(
                    f"{asset.relative_to(REPO_ROOT)}: TerrainData asset outside {name}/{CANONICAL}/"
                )

        root_prefab = tile / f"{name}.prefab"
        if root_prefab.is_file() and looks_like_terrain_prefab(root_prefab):
            problems.append(
                f"{root_prefab.relative_to(REPO_ROOT)}: terrain prefab outside {name}/{CANONICAL}/"
            )

        prefab = canonical / f"{name}.prefab"
        data = canonical / f"{name}.asset"
        if not prefab.is_file() and not any(canonical.glob("*.asset")):
            # A tile that has no terrain artifacts at all is just an imported map, not a baked terrain.
            continue
        if prefab.is_file() and not data.is_file():
            problems.append(
                f"{name}/{CANONICAL}/: has {name}.prefab but no {name}.asset (TerrainData)"
            )

    if problems:
        for problem in problems:
            print(f"check-terrain-data-layout: {problem}", file=sys.stderr)
        print(
            f"check-terrain-data-layout: {len(problems)} terrain assets live outside the single "
            f"{CANONICAL}/ folder; move them with their .meta files (git mv) so GUIDs survive",
            file=sys.stderr,
        )
        return 1

    print(f"check-terrain-data-layout: {checked} tiles keep terrain assets in {CANONICAL}/")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
