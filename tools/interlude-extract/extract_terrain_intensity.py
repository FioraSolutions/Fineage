#!/usr/bin/env python3
"""Write each shipped tile's official `TerrainInfo.TIntMap` into the tile asset tree.

The dumper (`ExportPackageProperties.java`, #1670) writes `TIntMap` as
`{"type": "Array", "array_size": 8}` and drops the payload, so every consumer that
wanted baked terrain light had to invent a grid. `TerrainInfo.uc` declares the shape:

    struct TerrainIntensityMap { var float Time; var array<byte> Intensity; };
    var int NumIntMap; var array<TerrainIntensityMap> TIntMap;

This reads the original package with `ue2_props.py` (the same tagged-property reader
the array repair uses), decodes all `NumIntMap` slices, and writes them byte-for-byte
as the tile's derived asset:

    Assets/Resources/Data/Maps/<tile>/<tile>_Intensity.bytes   (gzip, L2IG v2)

Slice order is the package order (Time ascending 1.5 .. 22.5). Every payload byte is
copied: nothing is filled, clamped, smoothed, or dropped. A missing/odd package is an
error, not a fallback.

The manifest (`docs/interlude-ref/world/terrain-intensity.tsv`) records the grid origin
and cell size the runtime needs, plus the sha256 of every slice payload, so the asset
can be re-derived and checked without the client.

Usage (Mac, original client present):

  python3 tools/interlude-extract/extract_terrain_intensity.py \
      --client "$HOME/Projects/Fineage/ref/l2-interlude-client/Lineage II" \
      [--tiles 17_25,20_22] [--check]
"""
from __future__ import annotations

import argparse
import gzip
import hashlib
import struct
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import decrypt  # noqa: E402
import ue2_props  # noqa: E402
from package_index import read_index  # noqa: E402

REPO = Path(__file__).resolve().parents[2]
MAPS = REPO / "l2-unity/Assets/Resources/Data/Maps"
MANIFEST = REPO / "l2-unity/docs/interlude-ref/world/terrain-intensity.tsv"

# UnrealScript fixed sizes for array element SizeCode (see UE2 EPropertySize).
FIXED = {0: 1, 1: 2, 2: 4, 3: 12, 4: 16}

# TerrainInfo.TerrainScale.x is the UU size of one heightmap vertex on every shipped
# tile (128). The intensity grid uses the same step, so 257 cells cover a 32768 UU
# tile plus the shared edge cell.
GRID = 257
CELL_UU = 128.0
# TerrainInfo.Location is the tile centre; the grid origin is half a tile back.
ORIGIN_OFFSET_UU = 16384.0
PLANE = GRID * GRID
MAGIC = b"L2IG"
# v3 carries the grid origin in the header so the runtime never has to look the tile up
# in a second table: magic, version, grid, slice count, origin X, origin Y.
VERSION = 3
HEADER = struct.Struct("<4siii ff")


class ExtractError(SystemExit):
    pass


def read_tags(buf: bytes, o: int, pkg: ue2_props.Package, end: int):
    """Tagged property stream inside a struct element. Stops at the `None` name."""
    props = []
    while True:
        if o >= end:
            raise ExtractError(f"ERROR {pkg.name}: struct element ran past its declared size")
        name_index, o = read_index(buf, o, pkg.version)
        name = pkg.names[name_index]
        if name == "None":
            return props, o
        info = buf[o]
        o += 1
        prop_type = info & 0x0F
        size_code = (info >> 4) & 0x07
        is_array = bool(info & 0x80)
        if prop_type == 10:
            _struct, o = read_index(buf, o, pkg.version)
        if size_code in FIXED:
            size = FIXED[size_code]
        elif size_code == 5:
            size = buf[o]
            o += 1
        elif size_code == 6:
            size = struct.unpack_from("<H", buf, o)[0]
            o += 2
        else:
            size = struct.unpack_from("<I", buf, o)[0]
            o += 4
        if is_array and prop_type != 3:
            first = buf[o]
            o += 1
            if first & 0x80 == 0:
                pass
            elif first & 0xC0 == 0x80:
                o += 1
            else:
                o += 3
        payload = buf[o:o + size]
        o += size
        props.append((name, payload))


def terrain_info_index(pkg: ue2_props.Package) -> int:
    found = [i for i, e in enumerate(pkg.exports) if pkg.class_name(e) == "TerrainInfo"]
    if len(found) != 1:
        raise ExtractError(f"ERROR {pkg.name}: {len(found)} TerrainInfo exports, expected exactly 1")
    return found[0]


def read_tint_map(pkg: ue2_props.Package, index: int):
    """Every `TIntMap` slice as (hours, 66049 raw bytes) in package order."""
    props = pkg.read_props(index).props
    by_name = {p.name: p for p in props}
    if "TIntMap" not in by_name:
        raise ExtractError(f"ERROR {pkg.name}: TerrainInfo has no TIntMap")
    num = by_name.get("NumIntMap")
    declared = int.from_bytes(num.payload, "little") if num is not None else None
    payload = by_name["TIntMap"].payload
    count, cursor = read_index(payload, 0, pkg.version)
    if declared is not None and num.type == "Int" and declared != count:
        raise ExtractError(f"ERROR {pkg.name}: NumIntMap {declared} != TIntMap count {count}")
    slices = []
    for s in range(count):
        element, cursor = read_tags(payload, cursor, pkg, len(payload))
        named = dict(element)
        if "Time" not in named or "Intensity" not in named:
            raise ExtractError(
                f"ERROR {pkg.name}: TIntMap[{s}] has {sorted(named)}, expected Time + Intensity")
        hours = struct.unpack("<f", named["Time"])[0]
        intensity_payload = named["Intensity"]
        n, q = read_index(intensity_payload, 0, pkg.version)
        raw = intensity_payload[q:q + n]
        if len(raw) != n:
            raise ExtractError(f"ERROR {pkg.name}: TIntMap[{s}].Intensity {n} bytes, got {len(raw)}")
        if n != PLANE:
            raise ExtractError(
                f"ERROR {pkg.name}: TIntMap[{s}].Intensity is {n} bytes, expected {GRID}x{GRID}={PLANE}")
        slices.append((hours, raw))
    if cursor != len(payload):
        raise ExtractError(
            f"ERROR {pkg.name}: TIntMap consumed {cursor} of {len(payload)} payload bytes")
    if not slices:
        raise ExtractError(f"ERROR {pkg.name}: TIntMap is empty")
    return slices


def terrain_origin(pkg: ue2_props.Package, index: int) -> tuple[float, float]:
    """`TerrainInfo.Location` is the tile centre; the grid starts half a tile back."""
    props = {p.name: p for p in pkg.read_props(index).props}
    if "Location" not in props:
        raise ExtractError(f"ERROR {pkg.name}: TerrainInfo has no Location")
    loc = props["Location"].payload
    if len(loc) != 12:
        raise ExtractError(f"ERROR {pkg.name}: TerrainInfo.Location is {len(loc)} bytes, expected 12")
    x, y, _z = struct.unpack("<fff", loc)
    return x - ORIGIN_OFFSET_UU, y - ORIGIN_OFFSET_UU


def encode(slices, origin_x: float, origin_y: float) -> bytes:
    body = HEADER.pack(MAGIC, VERSION, GRID, len(slices), origin_x, origin_y)
    for hours, raw in slices:
        body += struct.pack("<f", hours) + raw
    return body


def shipped_tiles() -> list[str]:
    out = []
    for d in sorted(MAPS.iterdir()):
        if d.is_dir() and len(d.name) == 5 and d.name[2] == "_" and d.name.replace("_", "").isdigit():
            out.append(d.name)
    return out


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--client", type=Path, required=True, help="Lineage II client root (contains maps/)")
    ap.add_argument("--tiles", default="", help="comma-separated subset; default = every shipped tile")
    ap.add_argument("--check", action="store_true", help="exit 1 when a written asset would change")
    args = ap.parse_args(argv)

    tiles = [t.strip() for t in args.tiles.split(",") if t.strip()] or shipped_tiles()
    if not tiles:
        raise ExtractError(f"ERROR no tile folders under {MAPS}")

    rows = []
    changed = []
    for tile in tiles:
        source = args.client / "maps" / f"{tile}.unr"
        if not source.exists():
            raise ExtractError(f"ERROR {tile}: original package missing at {source}")
        raw_pkg = source.read_bytes()
        data = raw_pkg if decrypt.is_upackage(raw_pkg) else decrypt.decrypt_xor_package(raw_pkg, source.name)
        pkg = ue2_props.Package(data, source.name)
        index = terrain_info_index(pkg)
        slices = read_tint_map(pkg, index)
        origin_x, origin_y = terrain_origin(pkg, index)
        blob = gzip.compress(encode(slices, origin_x, origin_y), 9, mtime=0)

        dest = MAPS / tile / f"{tile}_Intensity.bytes"
        if not dest.parent.is_dir():
            raise ExtractError(f"ERROR {tile}: tile folder missing at {dest.parent}")
        previous = dest.read_bytes() if dest.exists() else None
        if previous != blob:
            changed.append(tile)
            if not args.check:
                dest.write_bytes(blob)

        hashes = ";".join(hashlib.sha256(raw).hexdigest() for _h, raw in slices)
        times = ";".join(f"{h:g}" for h, _raw in slices)
        rows.append("\t".join([
            tile,
            str(GRID),
            f"{CELL_UU:g}",
            f"{origin_x:g}",
            f"{origin_y:g}",
            str(len(slices)),
            times,
            str(len(blob)),
            hashes,
        ]))

    header = "\t".join([
        "tile", "grid", "cell_uu", "origin_x_uu", "origin_y_uu",
        "slice_count", "slice_hours", "bytes_gzip", "slice_sha256",
    ])
    text = header + "\n" + "\n".join(rows) + "\n"
    manifest_previous = MANIFEST.read_text(encoding="utf-8") if MANIFEST.exists() else None
    if manifest_previous != text:
        changed.append("manifest")
        if not args.check:
            MANIFEST.parent.mkdir(parents=True, exist_ok=True)
            MANIFEST.write_text(text, encoding="utf-8")

    print(f"[terrain-intensity] tiles={len(tiles)} changed={len(changed)}")
    for name in changed:
        print(f"[terrain-intensity]   {name}")
    if args.check and changed:
        print("ERROR terrain intensity assets are stale; re-run without --check", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
