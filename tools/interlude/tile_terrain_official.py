#!/usr/bin/env python3
"""Official TerrainMap + placement for a streamed map tile (#3065 / 15_21).

Reads the committed #1670 map dump. When TerrainMap names another tile's height package
and TerrainInfo.Location matches that tile's world grid centre, the map filename still
defines the streaming cell — use this tile's grid for X/Y and keep Z from the dump.
"""
from __future__ import annotations

import re
import sys
from dataclasses import dataclass
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(REPO_ROOT / "tools" / "interlude-extract"))
import terrain_map_ref as ref  # noqa: E402

TILE_SIZE_UU = 32768.0
ORIGIN_TILE = (20, 18)
ORIGIN_UU = 16384.0
DUMP_REL = REPO_ROOT / "l2-unity/docs/interlude-ref/world/maps"
_REF_TILE_RE = re.compile(r"^T_(\d+_\d+)$", re.IGNORECASE)


@dataclass(frozen=True)
class OfficialTerrain:
    tile_id: str
    terrain_map: ref.TerrainMapRef
    location: tuple[float, float, float]

    @property
    def texture_package(self) -> str:
        return self.terrain_map.package

    def terrain_map_texture_line(self) -> str:
        tm = self.terrain_map
        if tm.group:
            inner = f"{tm.package}.{tm.group}.{tm.name}"
        else:
            inner = f"{tm.package}.{tm.name}"
        return f"TerrainMap=Texture'{inner}'"

    def height_utx_basename(self) -> str:
        """Client textures package file stem, e.g. t_15_20 for T_15_20."""
        return self.terrain_map.package.replace("T_", "t_", 1)

    def height_raw_basename(self) -> str:
        """L2TerrainExtractor raw name inside the tile dir (XX_YY_heightmap.raw)."""
        return f"{self.terrain_map.name}_heightmap"


def grid_location_xy(tile_id: str) -> tuple[float, float]:
    tx, ty = (int(p) for p in tile_id.split("_", 1))
    return (
        ORIGIN_UU + (tx - ORIGIN_TILE[0]) * TILE_SIZE_UU,
        ORIGIN_UU + (ty - ORIGIN_TILE[1]) * TILE_SIZE_UU,
    )


def _terrain_info_location(doc: dict) -> tuple[float, float, float]:
    for exp in doc.get("exports") or []:
        if exp.get("class") != "TerrainInfo":
            continue
        for prop in exp.get("properties") or []:
            if prop.get("name") == "Location" and prop.get("vector"):
                v = prop["vector"]
                return float(v["x"]), float(v["y"]), float(v["z"])
    raise SystemExit("ERROR official dump has no TerrainInfo Location")


def load_official(tile_id: str) -> OfficialTerrain:
    dump = DUMP_REL / f"{tile_id}.unr.json.gz"
    if not dump.is_file():
        raise SystemExit(f"ERROR {tile_id}: missing official map dump {dump}")
    doc = ref.load_doc(dump)
    tm = ref.one_terrain_map(doc)
    loc = _terrain_info_location(doc)
    return OfficialTerrain(tile_id, tm, loc)


def resolve_placement(
    tile_id: str, dumped: tuple[float, float, float], official: OfficialTerrain | None = None
) -> tuple[float, float, float]:
    """Return Location X/Y/Z to write into TerrainInfo0 for this map id."""
    if official is None:
        official = load_official(tile_id)
    lx, ly, lz = dumped
    m = _REF_TILE_RE.match(official.terrain_map.package)
    if m:
        ref_tile = m.group(1)
        if ref_tile != tile_id:
            rx, ry = grid_location_xy(ref_tile)
            if abs(lx - rx) <= 0.5 and abs(ly - ry) <= 0.5:
                gx, gy = grid_location_xy(tile_id)
                return gx, gy, lz
    return dumped


def find_height_raw_path(tile_id: str, extract_dir: Path) -> Path:
    """Locate the heightmap raw produced by L2TerrainExtractor for this map."""
    off = load_official(tile_id)
    raw_base = f"{off.terrain_map.name}_heightmap.raw"
    dest_dir = extract_dir / tile_id
    candidates = [
        dest_dir / f"{tile_id}_heightmap.raw",
        dest_dir / raw_base,
    ]
    m = _REF_TILE_RE.match(off.terrain_map.package)
    if m:
        candidates.append(extract_dir / m.group(1) / raw_base)
    for path in candidates:
        if path.is_file():
            return path
    raise SystemExit(
        f"ERROR {tile_id}: no heightmap raw among "
        + ", ".join(str(c) for c in candidates)
        + f"; extract -p {off.height_utx_basename()}.utx first"
    )


def stage_height_raw_for_tile(tile_id: str, extract_dir: Path) -> Path:
    """Copy/link the TerrainMap height into <extract>/<tile>/<tile>_heightmap.raw for prepare."""
    found = find_height_raw_path(tile_id, extract_dir)
    dest_dir = extract_dir / tile_id
    dest_dir.mkdir(parents=True, exist_ok=True)
    dest = dest_dir / f"{tile_id}_heightmap.raw"
    if found.resolve() != dest.resolve():
        dest.write_bytes(found.read_bytes())
    return dest


def main() -> None:
    import argparse
    import json

    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("tile_id")
    ap.add_argument("--json", action="store_true", help="print machine-readable fields")
    args = ap.parse_args()
    off = load_official(args.tile_id)
    if args.json:
        gx, gy = grid_location_xy(args.tile_id)
        print(
            json.dumps(
                {
                    "tile_id": args.tile_id,
                    "terrain_map": off.terrain_map.qualified,
                    "texture_package": off.texture_package,
                    "height_utx": off.height_utx_basename(),
                    "height_raw": off.height_raw_basename(),
                    "grid_xy": [gx, gy],
                    "dump_location": list(off.location),
                }
            )
        )
        return
    print(off.terrain_map_texture_line())
    print("utx", off.height_utx_basename())


if __name__ == "__main__":
    if len(sys.argv) >= 3 and sys.argv[1] == "stage-height":
        stage_height_raw_for_tile(sys.argv[2], Path(sys.argv[3]))
    else:
        main()