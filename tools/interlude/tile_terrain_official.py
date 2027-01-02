#!/usr/bin/env python3
"""Official TerrainMap + placement for a streamed map tile (#3065 / 15_21).

Reads the committed #1670 map dump. When TerrainMap names another tile's height package
and TerrainInfo.Location matches that tile's world grid centre, the map filename still
defines the streaming cell — use this tile's grid for X/Y and keep Z from the dump.

Retail Interlude never shipped t_19_11.utx / t_20_11.utx (see retail-missing-terrain-height-utx.tsv).
Those levels still carry TerrainInfo referencing Texture'T_XX_YY.Height.XX_YY', but the height
texture and TerrainInfo vertex grid are absent — only sky/zone actors are baked; terrain steps
log an error and skip. Any other map missing height data is a broken extract, not a retail omission.
"""
from __future__ import annotations

import json
import re
import shutil
import struct
import subprocess
import sys
from dataclasses import dataclass
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(REPO_ROOT / "tools" / "interlude-extract"))
import terrain_map_ref as ref  # noqa: E402

HEIGHTMAP_SIDE = 256
TEXTURE_SUBDIRS = ("textures", "systextures", "Textures", "SysTextures")
TERRAIN_HEIGHT_UNAVAILABLE_JSON = "terrain_height_unavailable.json"

TILE_SIZE_UU = 32768.0
ORIGIN_TILE = (20, 18)
ORIGIN_UU = 16384.0
DUMP_REL = REPO_ROOT / "l2-unity/docs/interlude-ref/world/maps"
RETAIL_MISSING_HEIGHT_UTX_TSV = (
    REPO_ROOT / "l2-unity/docs/interlude-ref/world/retail-missing-terrain-height-utx.tsv"
)
_REF_TILE_RE = re.compile(r"^T_(\d+_\d+)$", re.IGNORECASE)

HEIGHT_SOURCE_CLIENT_UTX = "client_utx"
HEIGHT_SOURCE_LEVEL_VERTEX_GRID = "level_vertex_grid"
HEIGHT_SOURCE_MISSING_RETAIL = "missing_retail_height_package"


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


def find_client_height_utx(client_root: Path, height_utx_basename: str) -> Path | None:
    """Resolve TerrainMap package to a client .utx path, or None when retail did not ship it."""
    want = f"{height_utx_basename}.utx"
    hits: list[Path] = []
    for sub in TEXTURE_SUBDIRS:
        root = client_root / sub
        if not root.is_dir():
            continue
        for entry in root.iterdir():
            if entry.is_file() and entry.name.lower() == want.lower():
                hits.append(entry)
    if not hits:
        return None
    unique: dict[str, Path] = {}
    for hit in hits:
        try:
            real = hit.resolve()
            dev = real.stat().st_dev
            ino = real.stat().st_ino
            unique[f"{dev}:{ino}"] = real
        except OSError:
            unique[str(hit)] = hit
    if len(unique) > 1:
        raise SystemExit(
            f"ERROR {height_utx_basename}: more than one client utx: {sorted(unique.values())}"
        )
    return next(iter(unique.values()))


def _load_retail_missing_height_tile_ids() -> frozenset[str]:
    if not RETAIL_MISSING_HEIGHT_UTX_TSV.is_file():
        raise SystemExit(f"ERROR missing catalog {RETAIL_MISSING_HEIGHT_UTX_TSV}")
    tiles: set[str] = set()
    for line in RETAIL_MISSING_HEIGHT_UTX_TSV.read_text(encoding="utf-8").splitlines():
        line = line.strip()
        if not line or line.startswith("#") or line.startswith("tile_id\t"):
            continue
        tiles.add(line.split("\t", 1)[0])
    return frozenset(tiles)


RETAIL_MISSING_HEIGHT_TILE_IDS = _load_retail_missing_height_tile_ids()


def is_retail_missing_height_package_tile(tile_id: str) -> bool:
    """Maps whose TerrainMap .utx was never shipped on retail Interlude (authoritative TSV)."""
    return tile_id in RETAIL_MISSING_HEIGHT_TILE_IDS


def height_raw_from_terrain_info(
    terrain_info: bytes,
    loc: tuple[float, float, float],
    scale: tuple[float, float, float],
    *,
    n: int = HEIGHTMAP_SIDE,
) -> bytes:
    """G16 height samples (little-endian uint16, top-origin row-major) from TerrainInfo export bytes."""
    sx, sy, sz = scale
    loc_z = loc[2]
    grid = ref.find_vertex_grid(terrain_info, float(sx), float(sy), n)
    if grid is None:
        raise ValueError(
            "TerrainInfo export has no 256×256 vertex height grid "
            f"(TerrainScale=({sx}, {sy}, {sz}))"
        )
    align, start, y_sign = grid
    chosen: list[int] | None = None
    for world_z in (True, False):
        samples = ref.grid_samples(terrain_info, align, start, n, y_sign, loc_z, float(sz), world_z)
        in_range = sum(1 for s in samples if 0 <= s <= 65535)
        if in_range != n * n:
            continue
        chosen = samples
        break
    if chosen is None:
        raise ValueError("TerrainInfo vertex grid Z values do not encode a uint16 height field")
    return struct.pack("<" + "H" * len(chosen), *chosen)


def dump_terrain_info_from_map(map_path: Path, work_dir: Path, jar: Path) -> tuple[bytes, dict]:
    work_dir.mkdir(parents=True, exist_ok=True)
    proc = subprocess.run(
        [
            "java",
            "-cp",
            str(jar),
            str(REPO_ROOT / "tools" / "interlude" / "DumpTerrainInfoForHeight.java"),
            str(map_path),
            str(work_dir),
        ],
        capture_output=True,
        text=True,
        check=False,
    )
    if proc.returncode != 0:
        raise SystemExit(proc.stderr.strip() or proc.stdout.strip() or "DumpTerrainInfoForHeight failed")
    info_path = work_dir / "terrain-info.bin"
    if not info_path.is_file():
        raise SystemExit(f"ERROR {map_path}: DumpTerrainInfoForHeight did not write terrain-info.bin")
    meta = json.loads(proc.stdout)
    return info_path.read_bytes(), meta


def classify_height_source(tile_id: str, client_root: Path, jar: Path) -> str:
    """How Phase A should obtain G16 height for this tile."""
    official = load_official(tile_id)
    if find_client_height_utx(client_root, official.height_utx_basename()):
        return HEIGHT_SOURCE_CLIENT_UTX
    map_path = client_root / "maps" / f"{tile_id}.unr"
    if not map_path.is_file():
        raise SystemExit(f"ERROR {tile_id}: missing map {map_path}")
    work = Path("/tmp") / f"fineage-height-classify-{tile_id}"
    if work.is_dir():
        shutil.rmtree(work)
    try:
        info_bytes, meta = dump_terrain_info_from_map(map_path, work, jar)
        if meta.get("reference") != official.terrain_map.qualified:
            raise SystemExit(
                f"ERROR {tile_id}: live map TerrainMap {meta.get('reference')!r} != "
                f"dump {official.terrain_map.qualified!r}"
            )
        loc = tuple(float(v) for v in meta["location"])
        scale = tuple(float(v) for v in meta["scale"])
        try:
            height_raw_from_terrain_info(info_bytes, loc, scale)
            return HEIGHT_SOURCE_LEVEL_VERTEX_GRID
        except ValueError:
            return HEIGHT_SOURCE_MISSING_RETAIL
    finally:
        if work.is_dir():
            shutil.rmtree(work, ignore_errors=True)


def missing_height_reason(tile_id: str, official: OfficialTerrain) -> str:
    utx = official.height_utx_basename()
    return (
        f"Retail client has no {utx}.utx for TerrainMap {official.terrain_map.qualified}; "
        "TerrainInfo carries no decodable 256×256 vertex height grid. "
        "Terrain mesh/material bake is skipped; sky brushes and other map actors may still be baked."
    )


def write_terrain_height_unavailable_marker(meta_dir: Path, tile_id: str, official: OfficialTerrain) -> Path:
    if not is_retail_missing_height_package_tile(tile_id):
        raise SystemExit(
            f"ERROR {tile_id}: height raw missing but tile is not listed in "
            f"{RETAIL_MISSING_HEIGHT_UTX_TSV.name}; fix the extract instead of writing "
            f"{TERRAIN_HEIGHT_UNAVAILABLE_JSON}"
        )
    meta_dir.mkdir(parents=True, exist_ok=True)
    path = meta_dir / TERRAIN_HEIGHT_UNAVAILABLE_JSON
    payload = {
        "tile_id": tile_id,
        "terrain_map": official.terrain_map.qualified,
        "height_utx": official.height_utx_basename(),
        "reason": missing_height_reason(tile_id, official),
    }
    path.write_text(json.dumps(payload, indent=2) + "\n", encoding="utf-8")
    return path


def write_shell_extractor_metadata(dest_dir: Path, tile_id: str, location: tuple[float, float, float]) -> Path:
    dest_dir.mkdir(parents=True, exist_ok=True)
    path = dest_dir / f"{tile_id}_metadata.txt"
    lx, ly, lz = location
    path.write_text(
        f"location_x={lx}\nlocation_y={ly}\nlocation_z={lz}\n",
        encoding="utf-8",
    )
    return path


def ensure_shell_tile_extract_dir(
    tile_id: str,
    client_root: Path,
    extract_dir: Path,
    jar: Path,
) -> Path:
    """Minimal L2TerrainExtractor-shaped output when the TerrainMap .utx is absent from retail."""
    official = load_official(tile_id)
    dest = extract_dir / tile_id
    dest.mkdir(parents=True, exist_ok=True)
    sm_path = dest / "staticmeshes.json"
    if not sm_path.is_file():
        sm_path.write_text('{"staticMeshes": []}\n', encoding="utf-8")
    map_path = client_root / "maps" / f"{tile_id}.unr"
    work = dest / ".shell-extract-work"
    info_bytes, meta = dump_terrain_info_from_map(map_path, work, jar)
    if meta.get("reference") != official.terrain_map.qualified:
        raise SystemExit(
            f"ERROR {tile_id}: live map TerrainMap {meta.get('reference')!r} != "
            f"dump {official.terrain_map.qualified!r}"
        )
    loc = tuple(float(v) for v in meta["location"])
    loc = resolve_placement(tile_id, loc, official)
    write_shell_extractor_metadata(dest, tile_id, loc)
    for stale in dest.glob(f"{tile_id}_heightmap.raw"):
        stale.unlink()
    for stale in dest.glob(f"{official.terrain_map.name}_heightmap.raw"):
        stale.unlink()
    print(
        f"ERROR {tile_id}: retail missing {official.height_utx_basename()}.utx; "
        f"no TerrainInfo vertex grid — terrain height will not be synthesized",
        file=sys.stderr,
    )
    return dest


def extract_level_height_raw(
    tile_id: str,
    client_root: Path,
    extract_dir: Path,
    jar: Path,
) -> Path:
    """Heightmap raw when the TerrainMap .utx is absent but TerrainInfo encodes a vertex grid."""
    map_path = client_root / "maps" / f"{tile_id}.unr"
    if not map_path.is_file():
        raise SystemExit(f"ERROR {tile_id}: missing map {map_path}")
    official = load_official(tile_id)
    work = extract_dir / tile_id / ".level-height-work"
    info_bytes, meta = dump_terrain_info_from_map(map_path, work, jar)
    if meta.get("reference") != official.terrain_map.qualified:
        raise SystemExit(
            f"ERROR {tile_id}: live map TerrainMap {meta.get('reference')!r} != "
            f"dump {official.terrain_map.qualified!r}"
        )
    loc = tuple(float(v) for v in meta["location"])
    scale = tuple(float(v) for v in meta["scale"])
    try:
        raw = height_raw_from_terrain_info(info_bytes, loc, scale)
    except ValueError as exc:
        raise SystemExit(f"ERROR {tile_id}: {exc}") from exc
    if len(raw) != HEIGHTMAP_SIDE * HEIGHTMAP_SIDE * 2:
        raise SystemExit(f"ERROR {tile_id}: vertex grid raw size {len(raw)}")
    dest_dir = extract_dir / tile_id
    dest_dir.mkdir(parents=True, exist_ok=True)
    dest = dest_dir / f"{tile_id}_heightmap.raw"
    dest.write_bytes(raw)
    (dest_dir / f"{official.terrain_map.name}_heightmap.raw").write_bytes(raw)
    return dest


def audit_retail_height_utx(client_root: Path) -> list[dict[str, str]]:
    """Every committed map dump with TerrainMap vs client .utx presence."""
    maps_dir = client_root / "maps"
    if not maps_dir.is_dir():
        raise SystemExit(f"ERROR missing maps dir {maps_dir}")
    rows: list[dict[str, str]] = []
    for dump in sorted(DUMP_REL.glob("*.unr.json.gz")):
        tile_id = dump.name.replace(".unr.json.gz", "")
        unr = maps_dir / f"{tile_id}.unr"
        if not unr.is_file():
            continue
        doc = ref.load_doc(dump)
        try:
            tm = ref.one_terrain_map(doc)
        except SystemExit as exc:
            rows.append(
                {
                    "tile_id": tile_id,
                    "terrain_map": str(exc),
                    "height_utx": "",
                    "utx_on_client": "no_terrain",
                }
            )
            continue
        utx_base = tm.package.replace("T_", "t_", 1)
        path = find_client_height_utx(client_root, utx_base)
        rows.append(
            {
                "tile_id": tile_id,
                "terrain_map": tm.qualified,
                "height_utx": utx_base,
                "utx_on_client": "yes" if path else "no",
            }
        )
    return rows


def height_raw_available(tile_id: str, extract_dir: Path) -> bool:
    try:
        find_height_raw_path(tile_id, extract_dir)
        return True
    except SystemExit:
        return False


def stage_height_raw_for_tile(tile_id: str, extract_dir: Path) -> Path:
    """Copy/link the TerrainMap height into <extract>/<tile>/<tile>_heightmap.raw for prepare."""
    found = find_height_raw_path(tile_id, extract_dir)
    dest_dir = extract_dir / tile_id
    dest_dir.mkdir(parents=True, exist_ok=True)
    dest = dest_dir / f"{tile_id}_heightmap.raw"
    if found.resolve() != dest.resolve():
        dest.write_bytes(found.read_bytes())
    return dest


def _print_tile_info(tile_id: str, *, json_flag: bool, client: Path | None, jar: Path | None) -> None:
    off = load_official(tile_id)
    utx_path = find_client_height_utx(client, off.height_utx_basename()) if client else None
    if utx_path:
        height_source = HEIGHT_SOURCE_CLIENT_UTX
    elif client and jar and jar.is_file():
        height_source = classify_height_source(tile_id, client, jar)
    elif utx_path is None and is_retail_missing_height_package_tile(tile_id):
        height_source = HEIGHT_SOURCE_MISSING_RETAIL
    elif client:
        height_source = HEIGHT_SOURCE_LEVEL_VERTEX_GRID
    else:
        height_source = "unknown"
    if json_flag:
        gx, gy = grid_location_xy(tile_id)
        print(
            json.dumps(
                {
                    "tile_id": tile_id,
                    "terrain_map": off.terrain_map.qualified,
                    "texture_package": off.texture_package,
                    "height_utx": off.height_utx_basename(),
                    "height_utx_path": str(utx_path) if utx_path else None,
                    "height_source": height_source,
                    "height_raw": off.height_raw_basename(),
                    "grid_xy": [gx, gy],
                    "dump_location": list(off.location),
                }
            )
        )
        return
    print(off.terrain_map_texture_line())
    print("utx", off.height_utx_basename())


def main() -> None:
    import argparse

    jar_default = REPO_ROOT / "tools/interlude/L2TerrainExtractor/build/libs/l2terrain-1.0.0-all.jar"

    if len(sys.argv) > 1 and sys.argv[1] == "extract-level-height":
        ap = argparse.ArgumentParser(description=__doc__)
        ap.add_argument("cmd")
        ap.add_argument("tile_id")
        ap.add_argument("--client", type=Path, required=True)
        ap.add_argument("--extract", type=Path, required=True)
        ap.add_argument("--jar", type=Path, required=True)
        args = ap.parse_args()
        path = extract_level_height_raw(args.tile_id, args.client, args.extract, args.jar)
        print(path)
        return

    if len(sys.argv) > 1 and sys.argv[1] == "ensure-shell-extract":
        ap = argparse.ArgumentParser(description=__doc__)
        ap.add_argument("cmd")
        ap.add_argument("tile_id")
        ap.add_argument("--client", type=Path, required=True)
        ap.add_argument("--extract", type=Path, required=True)
        ap.add_argument("--jar", type=Path, required=True)
        args = ap.parse_args()
        path = ensure_shell_tile_extract_dir(args.tile_id, args.client, args.extract, args.jar)
        print(path)
        return

    if len(sys.argv) > 1 and sys.argv[1] == "audit-height-utx":
        ap = argparse.ArgumentParser(description=__doc__)
        ap.add_argument("cmd")
        ap.add_argument("--client", type=Path, required=True)
        args = ap.parse_args()
        missing = [r for r in audit_retail_height_utx(args.client) if r["utx_on_client"] == "no"]
        print(json.dumps(missing, indent=2))
        return

    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("tile_id")
    ap.add_argument("--json", action="store_true", help="print machine-readable fields")
    ap.add_argument("--client", type=Path, help="Lineage II root for utx presence")
    ap.add_argument("--jar", type=Path, default=jar_default, help="L2TerrainExtractor jar for classify")
    args = ap.parse_args()
    jar = args.jar if args.jar.is_file() else None
    _print_tile_info(args.tile_id, json_flag=args.json, client=args.client, jar=jar)


if __name__ == "__main__":
    if len(sys.argv) >= 3 and sys.argv[1] == "stage-height":
        stage_height_raw_for_tile(sys.argv[2], Path(sys.argv[3]))
    else:
        main()