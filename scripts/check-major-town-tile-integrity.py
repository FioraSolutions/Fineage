#!/usr/bin/env python3
"""Guard baked assets on Interlude major-town center map tiles (Refs FIN-1040).

Reads ``l2-unity/docs/interlude-ref/world/major-town-center-tiles.tsv`` and verifies every
shipped center tile has terrain, BSP brushes, static meshes, Meta terrain info, and (when the
catalogued official DecoLayer count is non-zero) a DecoLayer bake (_Deco.bytes or legacy prefab).

Unbaked towns and known Deco gaps use ``scripts/major-town-tile-integrity-baseline.txt``;
those lists only shrink as tiles land in the repo.
"""
from __future__ import annotations

import argparse
import csv
import re
import sys
from dataclasses import dataclass
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
DEFAULT_TOWNS = REPO / "l2-unity/docs/interlude-ref/world/major-town-center-tiles.tsv"
DEFAULT_BASELINE = REPO / "scripts/major-town-tile-integrity-baseline.txt"
MAPS = REPO / "l2-unity/Assets/Resources/Data/Maps"

sys.path.insert(0, str(REPO / "scripts" / "lib"))
import meta_dump_resolver  # noqa: E402

TILE_ID = re.compile(r"^\d{2}_\d{2}$")
L2DC_MAGIC = b"L2DC"


@dataclass(frozen=True)
class TownRow:
    town_name: str
    center_tile: str
    zone_nbr: str
    x_world_grid: str
    y_world_grid: str
    official_deco_layers: int


def load_towns(path: Path) -> list[TownRow]:
    if not path.is_file():
        raise FileNotFoundError(f"town catalog missing: {path}")
    rows: list[TownRow] = []
    with path.open(encoding="utf-8") as f:
        reader = csv.DictReader(f, delimiter="\t")
        required = {
            "town_name",
            "center_tile",
            "zone_nbr",
            "x_world_grid",
            "y_world_grid",
            "official_deco_layers",
        }
        if not reader.fieldnames or not required.issubset(set(reader.fieldnames)):
            missing = required - set(reader.fieldnames or [])
            raise SystemExit(f"check-major-town-tile-integrity: {path.name} missing columns: {sorted(missing)}")
        for line_no, raw in enumerate(reader, start=2):
            tile = (raw.get("center_tile") or "").strip()
            if not TILE_ID.match(tile):
                raise SystemExit(
                    f"check-major-town-tile-integrity: {path.relative_to(REPO)}:{line_no}: "
                    f"invalid center_tile {tile!r}"
                )
            xg = (raw.get("x_world_grid") or "").strip()
            yg = (raw.get("y_world_grid") or "").strip()
            expected = f"{int(xg):02d}_{int(yg):02d}"
            if expected != tile:
                raise SystemExit(
                    f"check-major-town-tile-integrity: {path.relative_to(REPO)}:{line_no}: "
                    f"center_tile {tile} disagrees with grid {xg},{yg} (expected {expected})"
                )
            try:
                deco = int((raw.get("official_deco_layers") or "0").strip())
            except ValueError as exc:
                raise SystemExit(
                    f"check-major-town-tile-integrity: {path.relative_to(REPO)}:{line_no}: "
                    f"official_deco_layers: {exc}"
                ) from exc
            rows.append(
                TownRow(
                    town_name=(raw.get("town_name") or "").strip(),
                    center_tile=tile,
                    zone_nbr=(raw.get("zone_nbr") or "").strip(),
                    x_world_grid=xg,
                    y_world_grid=yg,
                    official_deco_layers=deco,
                )
            )
    if len(rows) != 17:
        raise SystemExit(
            f"check-major-town-tile-integrity: expected 17 major towns in {path.relative_to(REPO)}, got {len(rows)}"
        )
    tiles = [r.center_tile for r in rows]
    if len(set(tiles)) != len(tiles):
        raise SystemExit("check-major-town-tile-integrity: duplicate center_tile in town catalog")
    return rows


def load_baseline(path: Path) -> tuple[set[str], set[str]]:
    if not path.is_file():
        raise FileNotFoundError(f"baseline missing: {path}")
    section = "unbaked_tile"
    unbaked: set[str] = set()
    missing_deco: set[str] = set()
    for raw in path.read_text(encoding="utf-8").splitlines():
        line = raw.strip()
        if not line or line.startswith("#"):
            if line.startswith("# section:"):
                section = line.split(":", 1)[1].strip()
            continue
        if not TILE_ID.match(line):
            raise SystemExit(f"check-major-town-tile-integrity: baseline invalid tile id {line!r}")
        if section == "missing_deco":
            missing_deco.add(line)
        else:
            unbaked.add(line)
    return unbaked, missing_deco


def tile_dir(tile: str) -> Path:
    return MAPS / tile


def tile_shipped(tile: str) -> bool:
    d = tile_dir(tile)
    return d.is_dir() and any(d.iterdir())


def required_artifacts(tile: str) -> list[tuple[str, Path]]:
    d = tile_dir(tile)
    return [
        ("terrain_info", d / "Meta" / "TerrainInfo0.txt"),
        ("unity_terrain", d / "UnityTerrain" / f"{tile}.prefab"),
        ("tile_prefab", d / f"{tile}.prefab"),
        ("static_meshes", d / "StaticMeshes.prefab"),
        ("bsp_brushes", d / "Brushes.prefab"),
    ]


def has_t3d(tile: str) -> bool:
    try:
        dump = meta_dump_resolver.resolve(tile, str(MAPS))
    except meta_dump_resolver.MetaDumpConflict as conflict:
        raise SystemExit(f"check-major-town-tile-integrity: {conflict}") from conflict
    return dump.t3d_path is not None and Path(dump.t3d_path).is_file()


def deco_shipped(tile: str) -> bool:
    d = tile_dir(tile)
    bytes_path = d / f"{tile}_Deco.bytes"
    if bytes_path.is_file():
        head = bytes_path.read_bytes()[:4]
        if head == L2DC_MAGIC and bytes_path.stat().st_size > 64:
            return True
    legacy = d / f"{tile}_DecoLayer.prefab"
    alt = d / "DecoLayer.prefab"
    return legacy.is_file() or alt.is_file()


def check(towns_path: Path, baseline_path: Path) -> list[str]:
    errors: list[str] = []
    towns = load_towns(towns_path)
    unbaked, missing_deco = load_baseline(baseline_path)
    known_tiles = {t.center_tile for t in towns}

    stray_ub = sorted(unbaked - known_tiles)
    if stray_ub:
        errors.append(
            "baseline section:unbaked_tile lists unknown center tiles: " + ", ".join(stray_ub)
        )
    stray_md = sorted(missing_deco - known_tiles)
    if stray_md:
        errors.append(
            "baseline section:missing_deco lists unknown center tiles: " + ", ".join(stray_md)
        )

    for town in towns:
        tile = town.center_tile
        shipped = tile_shipped(tile)
        if tile in unbaked:
            if shipped:
                errors.append(
                    f"{town.town_name} ({tile}): tile is baked in repo but still listed under "
                    f"baseline section:unbaked_tile — remove its line from "
                    f"{baseline_path.relative_to(REPO)}"
                )
            continue

        if not shipped:
            errors.append(
                f"{town.town_name} ({tile}): major town center tile is not in repo "
                f"(expected under {tile_dir(tile).relative_to(REPO)})"
            )
            continue

        for label, path in required_artifacts(tile):
            if not path.is_file():
                errors.append(
                    f"{town.town_name} ({tile}): missing {label} at {path.relative_to(REPO)}"
                )

        if not has_t3d(tile):
            errors.append(f"{town.town_name} ({tile}): Meta placement dump (.t3d) missing or unresolved")

        if town.official_deco_layers > 0 and tile not in missing_deco:
            if not deco_shipped(tile):
                errors.append(
                    f"{town.town_name} ({tile}): official TerrainInfo declares "
                    f"{town.official_deco_layers} DecoLayer(s) but neither {tile}_Deco.bytes nor "
                    f"{tile}_DecoLayer.prefab is shipped"
                )
        elif town.official_deco_layers > 0 and tile in missing_deco and deco_shipped(tile):
            errors.append(
                f"{town.town_name} ({tile}): DecoLayer bake is present but tile remains on "
                f"baseline section:missing_deco — remove its line from "
                f"{baseline_path.relative_to(REPO)}"
            )

    return errors


def self_test() -> None:
    towns = load_towns(DEFAULT_TOWNS)
    assert len(towns) == 17
    unbaked, missing_deco = load_baseline(DEFAULT_BASELINE)
    assert unbaked, "expected unbaked_tile baseline entries"
    assert len(unbaked & missing_deco) == 0
    assert deco_shipped("17_25"), "Talking Island should ship deco bytes or prefab"
    assert not tile_shipped("23_24"), "Heine tile should be unbaked in this snapshot"


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--towns", type=Path, default=DEFAULT_TOWNS)
    parser.add_argument("--baseline", type=Path, default=DEFAULT_BASELINE)
    parser.add_argument("--check", action="store_true")
    parser.add_argument("--self-test", action="store_true")
    args = parser.parse_args()
    if args.self_test:
        self_test()
        print("check-major-town-tile-integrity: self-test ok")
        return 0
    if not args.check:
        parser.print_help()
        return 2
    errors = check(args.towns, args.baseline)
    if errors:
        for err in errors:
            print(err, file=sys.stderr)
        return 1
    towns = load_towns(args.towns)
    unbaked, missing_deco = load_baseline(args.baseline)
    baked = sum(1 for t in towns if t.center_tile not in unbaked)
    print(
        "check-major-town-tile-integrity: OK "
        f"({len(towns)} major towns; {baked} baked; "
        f"baseline unbaked={len(unbaked)} missing_deco={len(missing_deco)})"
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())