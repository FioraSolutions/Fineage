#!/usr/bin/env python3
"""CI guard for Giran and Hunters Village town map tiles (Refs #2713).

Verifies for configured tiles:
- Tile is listed in TileStreamingManifest and has a streamable prefab tree.
- StaticMeshes.prefab MeshFilter count matches the Meta .t3d StaticMeshActor dump (parity slack).
- When the dump declares enough BSP Brush actors and the tile is not on the shrink-only
  pending_bsp_brush_bake baseline, Brushes.prefab must ship a baked mesh (not the empty stub).
- Giran 22_22 BSP brush bake prerequisites: committed Materials under Data/Textures for
  retail Giran_Village_T / Giran_V_TX textures that block BuildBrushes today.
"""

from __future__ import annotations

import argparse
import re
import sys
from dataclasses import dataclass
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(REPO / "scripts" / "lib"))
import meta_dump_resolver as mdr  # noqa: E402
MAPS = REPO / "l2-unity/Assets/Resources/Data/Maps"
TEX = REPO / "l2-unity/Assets/Resources/Data/Textures"
MANIFEST = REPO / "l2-unity/Assets/Resources/Settings/TileStreamingManifest.asset"
DEFAULT_BASELINE = REPO / "scripts/town-tile-geometry-baseline.txt"

MESH_FILTER = re.compile(r"^--- !u!33 &-?\d+\nMeshFilter:", re.MULTILINE)
MESH_FILTER_MESH = re.compile(
    r"^--- !u!33 &-?\d+\nMeshFilter:.*?^\s*m_Mesh: \{fileID: (-?\d+)",
    re.MULTILINE | re.DOTALL,
)
MESH_COLLIDER_MESH = re.compile(
    r"^--- !u!64 &-?\d+\nMeshCollider:.*?^\s*m_Mesh: \{fileID: (-?\d+)",
    re.MULTILINE | re.DOTALL,
)
BRUSH_ACTOR = re.compile(r"Begin Actor Class=Brush\b")

# Official center + harbor / field tiles named in #2713 and play-first Giran surround.
TOWN_TILES: dict[str, dict[str, int | str]] = {
    "22_22": {"town": "Giran Castle Town", "min_sma": 1800, "brush_bake_at_least": 50},
    "22_23": {"town": "Giran south / harbour approach", "min_sma": 1100, "brush_bake_at_least": 10},
    "23_20": {"town": "Hunters Village center", "min_sma": 1500, "brush_bake_at_least": 999},
    "23_21": {"town": "Hunters Village east field", "min_sma": 1200, "brush_bake_at_least": 999},
    "23_22": {"town": "Hunters Village south field", "min_sma": 1200, "brush_bake_at_least": 999},
}

# BuildBrushes preflight blockers on 22_22 (retail giran_village_t.utx / giran_v_tx.utx).
GIRAN_22_22_REQUIRED_BSP_MATS: tuple[str, ...] = (
    "Giran_Village_T.Giran_floor03",
    "Giran_Village_T.Giran_tent",
    "Giran_Village_T.Giran_floor04b",
    "Giran_Village_T.Giran_wall13",
    "Giran_V_TX.Gi_floor",
    "Giran_V_TX.Gi_floor04",
    "Giran_V_TX.Gi_metal",
)

EMPTY_BRUSHES_MAX_BYTES = 1200


@dataclass(frozen=True)
class TilePaths:
    tile: str
    root: Path
    t3d: Path
    static_meshes: Path
    brushes: Path
    terrain_prefab: Path


def tile_paths(tile: str) -> TilePaths:
    root = MAPS / tile
    dump = mdr.resolve(tile, str(MAPS))
    t3d = Path(dump.t3d_path) if dump.t3d_path else Path()
    return TilePaths(
        tile=tile,
        root=root,
        t3d=t3d,
        static_meshes=root / "StaticMeshes.prefab",
        brushes=root / "Brushes.prefab",
        terrain_prefab=root / f"{tile}.prefab",
    )


def load_streaming_manifest(path: Path) -> set[str]:
    if not path.is_file():
        raise SystemExit(f"check-town-tile-geometry: missing {path.relative_to(REPO)}")
    ids: set[str] = set()
    in_list = False
    for line in path.read_text(encoding="utf-8").splitlines():
        if line.strip().startswith("prefabTileIds:"):
            in_list = True
            continue
        if not in_list:
            continue
        m = re.match(r"\s*-\s*(\d+_\d+)\s*$", line)
        if m:
            ids.add(m.group(1))
    if not ids:
        raise SystemExit(f"check-town-tile-geometry: no prefabTileIds in {path.relative_to(REPO)}")
    return ids


def load_baseline(path: Path) -> set[str]:
    pending: set[str] = set()
    section: str | None = None
    for raw in path.read_text(encoding="utf-8").splitlines():
        line = raw.strip()
        if not line or line.startswith("#"):
            if line.startswith("# section:"):
                section = line.split(":", 1)[1].strip()
            continue
        if section != "pending_bsp_brush_bake":
            continue
        if not re.fullmatch(r"\d+_\d+", line):
            raise SystemExit(f"check-town-tile-geometry: invalid baseline tile id {line!r}")
        pending.add(line)
    return pending


def count_mesh_filters(prefab: Path) -> int:
    return len(MESH_FILTER.findall(prefab.read_text(encoding="utf-8", errors="replace")))


def count_static_mesh_actors(tile: str) -> int:
    dump = mdr.resolve(tile, str(MAPS))
    if dump.source != "t3d" or not dump.t3d_path:
        return 0
    return len(dump.actors)


def count_brush_actors(t3d: Path) -> int:
    if not t3d.is_file():
        return 0
    return len(BRUSH_ACTOR.findall(t3d.read_text(encoding="utf-8", errors="replace")))


def _mesh_components_wired(text: str) -> bool:
    filter_refs = MESH_FILTER_MESH.findall(text)
    collider_refs = MESH_COLLIDER_MESH.findall(text)
    if not filter_refs or not collider_refs:
        return False
    return all(ref != "0" for ref in filter_refs) and all(ref != "0" for ref in collider_refs)


def brushes_prefab_baked(prefab: Path) -> bool:
    if not prefab.is_file():
        return False
    if prefab.stat().st_size <= EMPTY_BRUSHES_MAX_BYTES:
        return False
    text = prefab.read_text(encoding="utf-8", errors="replace")
    if "m_VertexCount:" in text:
        return True
    return _mesh_components_wired(text)


def mat_path_for_bsp_texture(texture_ref: str) -> Path | None:
    parts = texture_ref.split(".")
    if len(parts) < 2:
        return None
    pkg, name = parts[0], parts[-1]
    pkg_dir = None
    for child in TEX.iterdir():
        if child.is_dir() and child.name.lower() == pkg.lower():
            pkg_dir = child
            break
    if pkg_dir is None:
        return None
    return pkg_dir / "Materials" / f"{name}.mat"


def check(pending_brush: set[str]) -> list[str]:
    errors: list[str] = []
    streaming = load_streaming_manifest(MANIFEST)

    stray = pending_brush - set(TOWN_TILES)
    if stray:
        errors.append(
            "baseline pending_bsp_brush_bake lists tiles outside #2713 guard set: "
            + ", ".join(sorted(stray))
        )

    for tile, spec in TOWN_TILES.items():
        town = str(spec["town"])
        min_sma = int(spec["min_sma"])
        brush_bake_at_least = int(spec["brush_bake_at_least"])
        paths = tile_paths(tile)

        if tile not in streaming:
            errors.append(f"{town} ({tile}): missing from TileStreamingManifest.prefabTileIds")

        if not paths.root.is_dir():
            errors.append(f"{town} ({tile}): missing map folder {paths.root.relative_to(REPO)}")
            continue

        for label, path in (
            ("terrain prefab", paths.terrain_prefab),
            ("StaticMeshes.prefab", paths.static_meshes),
            ("placement dump", paths.t3d),
        ):
            if not path.is_file():
                errors.append(f"{town} ({tile}): missing {label} at {path.relative_to(REPO)}")

        if not paths.static_meshes.is_file() or not paths.t3d.is_file():
            continue

        sma_prefab = count_mesh_filters(paths.static_meshes)
        sma_t3d = count_static_mesh_actors(tile)
        if sma_prefab < min_sma:
            errors.append(
                f"{town} ({tile}): StaticMeshes.prefab has only {sma_prefab} MeshFilter(s); "
                f"expected at least {min_sma}"
            )
        if sma_t3d > 0 and sma_prefab < sma_t3d - 2:
            errors.append(
                f"{town} ({tile}): StaticMeshes.prefab ({sma_prefab}) below Meta t3d "
                f"StaticMeshActor count ({sma_t3d})"
            )

        brush_actors = count_brush_actors(paths.t3d)
        needs_brush_bake = brush_actors >= brush_bake_at_least and tile not in pending_brush
        if brush_actors >= brush_bake_at_least and tile in pending_brush:
            if brushes_prefab_baked(paths.brushes):
                errors.append(
                    f"{town} ({tile}): Brushes.prefab is baked but tile remains on "
                    f"pending_bsp_brush_bake baseline — remove its line from "
                    f"{DEFAULT_BASELINE.relative_to(REPO)}"
                )
        elif needs_brush_bake and not brushes_prefab_baked(paths.brushes):
            errors.append(
                f"{town} ({tile}): Meta .t3d declares {brush_actors} Brush actors but "
                f"Brushes.prefab is still the empty stub ({paths.brushes.relative_to(REPO)})"
            )

        if tile == "22_22" and tile not in pending_brush:
            for ref in GIRAN_22_22_REQUIRED_BSP_MATS:
                mat = mat_path_for_bsp_texture(ref)
                if mat is None or not mat.is_file():
                    errors.append(
                        f"{town} ({tile}): BuildBrushes blocked — missing committed BSP material "
                        f"for {ref} (expected under Data/Textures/*/Materials/)"
                    )

    return errors


def self_test() -> None:
    tmp = REPO / "l2-unity/Assets/Resources/Data/Maps/22_22/StaticMeshes.prefab"
    assert tmp.is_file()
    n = count_mesh_filters(tmp)
    assert n >= 1800, n
    assert brushes_prefab_baked(MAPS / "22_22/Brushes.prefab")
    assert brushes_prefab_baked(MAPS / "22_23/Brushes.prefab")
    print("check-town-tile-geometry: self-test ok")


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--check", action="store_true")
    parser.add_argument("--self-test", action="store_true")
    parser.add_argument("--baseline", type=Path, default=DEFAULT_BASELINE)
    args = parser.parse_args()
    if args.self_test:
        self_test()
        return 0
    if not args.check:
        parser.print_help()
        return 2

    pending = load_baseline(args.baseline)
    errors = check(pending)
    if errors:
        sys.stderr.write("check-town-tile-geometry: FAIL\n")
        for e in errors:
            sys.stderr.write("  - " + e + "\n")
        return 1
    print(
        "check-town-tile-geometry: OK "
        f"(tiles={len(TOWN_TILES)} pending_bsp_brush_bake={len(pending)})"
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())