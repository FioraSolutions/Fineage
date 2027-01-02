#!/usr/bin/env python3
"""Official TerrainMap + placement for a streamed map tile (#3065 / 15_21).

Reads the committed #1670 map dump. When TerrainMap names another tile's height package
and TerrainInfo.Location matches that tile's world grid centre, the map filename still
defines the streaming cell — use this tile's grid for X/Y and keep Z from the dump.

When the TerrainMap package's .utx is not on the retail client (19_11 / 20_11), height comes
from the level TerrainInfo vertex grid when present, otherwise from flat G16 shared by every
shipped neighbor tile (streaming shell cells only; see map-summary interesting_actors=9).
"""
from __future__ import annotations

import json
import re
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

TILE_SIZE_UU = 32768.0
ORIGIN_TILE = (20, 18)
ORIGIN_UU = 16384.0
DUMP_REL = REPO_ROOT / "l2-unity/docs/interlude-ref/world/maps"
MAP_SUMMARY_REL = REPO_ROOT / "l2-unity/docs/interlude-ref/world/map-summary.tsv"
_REF_TILE_RE = re.compile(r"^T_(\d+_\d+)$", re.IGNORECASE)
_NEIGHBOR_DELTA = ((-1, 0), (1, 0), (0, -1), (0, 1), (-1, -1), (-1, 1), (1, -1), (1, 1))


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


def _map_summary_row(tile_id: str) -> dict[str, str] | None:
    if not MAP_SUMMARY_REL.is_file():
        return None
    for line in MAP_SUMMARY_REL.read_text(encoding="utf-8").splitlines():
        if line.startswith("map\t") or not line.strip():
            continue
        parts = line.split("\t")
        if parts[0] == tile_id:
            return {
                "export_count": parts[3],
                "import_count": parts[4],
                "interesting_actors": parts[6],
            }
    return None


def is_streaming_shell_tile(tile_id: str) -> bool:
    """Sky / ocean streaming placeholders (map-summary interesting_actors=9, no gameplay meshes)."""
    row = _map_summary_row(tile_id)
    return row is not None and row.get("interesting_actors") == "9"


def _grid_neighbors(tile_id: str) -> list[str]:
    tx, ty = (int(p) for p in tile_id.split("_", 1))
    return [f"{tx + dx}_{ty + dy}" for dx, dy in _NEIGHBOR_DELTA]


def _flat_g16_from_utx(utx_path: Path, jar: Path, work: Path) -> int:
    """Return the single G16 height sample when a tile package heightmap is flat."""
    work.mkdir(parents=True, exist_ok=True)
    proc = subprocess.run(
        [
            "java",
            "-jar",
            str(jar),
            str(utx_path.parent),
            "-p",
            utx_path.name,
            "-o",
            str(work),
            "--no-splatmaps",
        ],
        capture_output=True,
        text=True,
        check=False,
    )
    if proc.returncode != 0:
        raise SystemExit(
            f"ERROR extracting flat height from {utx_path}: "
            + (proc.stderr.strip() or proc.stdout.strip())
        )
    # output dir: <work>/<tile>/<tile>_heightmap.raw
    stem = utx_path.stem
    if stem.lower().startswith("t_"):
        tile = stem[2:]
    else:
        tile = stem
    raw = work / tile / f"{tile}_heightmap.raw"
    if not raw.is_file():
        raise SystemExit(f"ERROR {utx_path}: L2TerrainExtractor wrote no {raw}")
    samples = struct.unpack("<65536H", raw.read_bytes())
    unique = set(samples)
    if len(unique) != 1:
        raise SystemExit(
            f"ERROR {utx_path}: expected flat G16 height, got {len(unique)} distinct samples"
        )
    return next(iter(unique))


def flat_height_from_shell_neighbors(
    tile_id: str, client_root: Path, jar: Path, work: Path
) -> tuple[int, list[str]]:
    """Consensus flat G16 among every neighbor that ships a t_XX_YY.utx height package."""
    if not is_streaming_shell_tile(tile_id):
        raise SystemExit(
            f"ERROR {tile_id}: TerrainMap .utx is missing on the client and this tile is not a "
            f"streaming shell (map-summary interesting_actors!=9); cannot infer height"
        )
    values: list[int] = []
    used: list[str] = []
    for neighbor in _grid_neighbors(tile_id):
        utx = find_client_height_utx(client_root, f"t_{neighbor}")
        if utx is None:
            continue
        sample = _flat_g16_from_utx(utx, jar, work / f"neighbor-{neighbor}")
        values.append(sample)
        used.append(neighbor)
    if not used:
        raise SystemExit(
            f"ERROR {tile_id}: TerrainMap .utx missing and no orthogonal neighbor ships "
            f"t_* height packages under {client_root}"
        )
    consensus = set(values)
    if len(consensus) != 1:
        detail = ", ".join(f"{n}={v}" for n, v in zip(used, values))
        raise SystemExit(
            f"ERROR {tile_id}: neighbor flat G16 samples disagree among {{{detail}}}"
        )
    return values[0], used


def write_flat_height_raw(tile_id: str, sample: int, extract_dir: Path, official: OfficialTerrain) -> Path:
    raw = struct.pack("<65536H", *([sample] * (HEIGHTMAP_SIDE * HEIGHTMAP_SIDE)))
    dest_dir = extract_dir / tile_id
    dest_dir.mkdir(parents=True, exist_ok=True)
    dest = dest_dir / f"{tile_id}_heightmap.raw"
    dest.write_bytes(raw)
    (dest_dir / f"{official.terrain_map.name}_heightmap.raw").write_bytes(raw)
    return dest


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


def extract_level_height_raw(
    tile_id: str,
    client_root: Path,
    extract_dir: Path,
    jar: Path,
) -> Path:
    """Heightmap raw when the TerrainMap .utx is absent from the retail client."""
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
        if len(raw) != HEIGHTMAP_SIDE * HEIGHTMAP_SIDE * 2:
            raise SystemExit(f"ERROR {tile_id}: vertex grid raw size {len(raw)}")
        dest_dir = extract_dir / tile_id
        dest_dir.mkdir(parents=True, exist_ok=True)
        dest = dest_dir / f"{tile_id}_heightmap.raw"
        dest.write_bytes(raw)
        (dest_dir / f"{official.terrain_map.name}_heightmap.raw").write_bytes(raw)
        return dest
    except ValueError:
        sample, neighbors = flat_height_from_shell_neighbors(tile_id, client_root, jar, work)
        print(
            f"[TerrainMap] {tile_id}: retail missing {official.height_utx_basename()}.utx; "
            f"TerrainInfo has no vertex grid; using flat G16 {sample} "
            f"from neighbors {', '.join(neighbors)}",
            file=sys.stderr,
        )
        return write_flat_height_raw(tile_id, sample, extract_dir, official)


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


def stage_height_raw_for_tile(tile_id: str, extract_dir: Path) -> Path:
    """Copy/link the TerrainMap height into <extract>/<tile>/<tile>_heightmap.raw for prepare."""
    found = find_height_raw_path(tile_id, extract_dir)
    dest_dir = extract_dir / tile_id
    dest_dir.mkdir(parents=True, exist_ok=True)
    dest = dest_dir / f"{tile_id}_heightmap.raw"
    if found.resolve() != dest.resolve():
        dest.write_bytes(found.read_bytes())
    return dest


def _print_tile_info(tile_id: str, *, json_flag: bool, client: Path | None) -> None:
    off = load_official(tile_id)
    utx_path = find_client_height_utx(client, off.height_utx_basename()) if client else None
    if utx_path:
        height_source = "client_utx"
    elif client and is_streaming_shell_tile(tile_id):
        height_source = "shell_neighbor_flat_g16"
    elif client:
        height_source = "level_vertex_grid"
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
    args = ap.parse_args()
    _print_tile_info(args.tile_id, json_flag=args.json, client=args.client)


if __name__ == "__main__":
    if len(sys.argv) >= 3 and sys.argv[1] == "stage-height":
        stage_height_raw_for_tile(sys.argv[2], Path(sys.argv[3]))
    else:
        main()