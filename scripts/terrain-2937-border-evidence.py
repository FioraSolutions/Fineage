#!/usr/bin/env python3
"""#2937 retail rebake: border vertex world-space seam table (border grid points, not quad centers).

Writes TSV + PNG charts under fineage-review/2937/ for PR evidence.
Compares stitched border Y/XZ and mesh world Y vs heightmap (geodata source height field).
"""
from __future__ import annotations

import re
import struct
import sys
import zipfile
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
MAPS = REPO / "l2-unity" / "Assets" / "Resources" / "Data" / "Maps"
TEXTURES = REPO / "l2-unity" / "Assets" / "Resources" / "Data" / "Textures"
STREAM_GEO = REPO / "l2-unity" / "Assets" / "StreamingAssets" / "Data" / "Maps" / "Geodata"
UU_PER_M = 52.5
RETAIL_VERTS = 257
QUADS = 256


def sheet_mesh_paths() -> dict[str, Path]:
    out: dict[str, Path] = {}
    for path in sorted(MAPS.glob("*/*.asset")):
        tile = path.parent.name
        name = path.stem
        if name in (tile + "_Mesh", "l2_lobby_Mesh"):
            out[tile] = path
    return out


def int_field(raw: bytes, field: str) -> int:
    m = re.search(rb"^ *" + re.escape(field.encode()) + rb": *(\d+) *$", raw, re.MULTILINE)
    if not m:
        raise ValueError(f"no {field}")
    return int(m.group(1))


def hex_field(raw: bytes, field: str) -> bytes:
    m = re.search(
        rb"^ *" + re.escape(field.encode()) + rb": *([0-9a-fA-F]*) *$", raw, re.MULTILINE
    )
    if not m:
        raise ValueError(f"no {field}")
    text = m.group(1).decode()
    return bytes.fromhex(text) if text else b""


def read_positions(mesh: Path) -> list[tuple[float, float, float]]:
    raw = mesh.read_bytes()
    vc = int_field(raw, "m_VertexCount")
    data = hex_field(raw, "_typelessdata")
    channels_at = raw.find(b"m_Channels:")
    if channels_at < 0:
        raise ValueError("no m_Channels")
    offsets: list[int] = []
    dimensions: list[int] = []
    at = channels_at
    for _ in range(14):
        offset_at = raw.find(b"offset:", at)
        dim_at = raw.find(b"dimension:", offset_at)
        offsets.append(int(re.match(rb"offset: *(\d+)", raw[offset_at : offset_at + 32]).group(1)))
        dimensions.append(int(re.match(rb"dimension: *(\d+)", raw[dim_at : dim_at + 32]).group(1)))
        at = dim_at + 10
    stride = len(data) // vc
    pos_off = offsets[0]
    positions = []
    for i in range(vc):
        base = i * stride + pos_off
        positions.append(struct.unpack_from("<3f", data, base))
    return positions


def parse_tile_id(tile: str) -> tuple[int, int]:
    a, b = tile.split("_", 1)
    return int(a), int(b)


def terrain_info_path(tile: str) -> Path:
    return MAPS / tile / "Meta" / "TerrainInfo0.txt"


def read_terrain_info(tile: str) -> dict[str, str]:
    info = terrain_info_path(tile)
    if not info.is_file():
        raise FileNotFoundError(info)
    lines = {}
    for raw in info.read_text(encoding="utf-8", errors="replace").splitlines():
        line = raw.strip()
        if "=" in line:
            k, v = line.split("=", 1)
            lines[k.strip()] = v.strip()
    return lines


def height_bmp_path(tile: str, meta: dict[str, str]) -> Path:
    m = re.search(r"Texture'([^']+)'", meta.get("TerrainMap", ""))
    if not m:
        raise ValueError(f"{tile}: no TerrainMap")
    parts = m.group(1).split(".")
    if len(parts) < 2:
        raise ValueError(f"{tile}: TerrainMap is not Package.Name")
    return TEXTURES / parts[0] / f"Height.{parts[-1]}.bmp"


def read_bmp_heights(path: Path) -> tuple[int, int, list[int]]:
    raw = path.read_bytes()
    if len(raw) < 54 or raw[:2] != b"BM":
        raise ValueError(path)
    w = struct.unpack_from("<i", raw, 18)[0]
    h = struct.unpack_from("<i", raw, 22)[0]
    if h < 0:
        h = -h
    bpp = struct.unpack_from("<h", raw, 28)[0]
    if bpp != 16:
        raise ValueError(f"{path}: expected 16bpp BMP, got {bpp}")
    off = struct.unpack_from("<I", raw, 10)[0]
    count = w * h
    pixels = list(struct.unpack_from(f"<{count}H", raw, off))
    return w, h, pixels


def bmp_texel(samples: list[int], w: int, h: int, iu: int, iv: int) -> int:
    file_row = h - 1 - iv
    return samples[file_row * w + iu]


def location_scale(meta: dict[str, str]) -> tuple[tuple[float, float, float], tuple[float, float, float]]:
    def vec(key: str) -> tuple[float, float, float]:
        m = re.search(r"\(X=([^,]+),Y=([^,]+),Z=([^)]+)\)", meta.get(key, ""))
        if not m:
            raise ValueError(f"missing {key}")
        return float(m.group(1)), float(m.group(2)), float(m.group(3))

    return vec("Location"), vec("TerrainScale")


def sheet_size_uu(scale: tuple[float, float, float]) -> tuple[float, float, float]:
    return (256 * scale[0], 256 * scale[1], 256 * scale[2])


def unity_corner_m(meta: dict[str, str]) -> tuple[float, float, float]:
    loc, scale = location_scale(meta)
    sheet = sheet_size_uu(scale)
    return (
        (loc[1] - sheet[1] * 0.5) / UU_PER_M,
        (loc[2] - sheet[2] * 0.5) / UU_PER_M,
        (loc[0] - sheet[0] * 0.5) / UU_PER_M,
    )


def sheet_extent_m(meta: dict[str, str]) -> tuple[float, float]:
    _, scale = location_scale(meta)
    sheet = sheet_size_uu(scale)
    return (sheet[1] / UU_PER_M, sheet[0] / UU_PER_M)


def world_pos(
    corner: tuple[float, float, float],
    extent: tuple[float, float],
    local: tuple[float, float, float],
) -> tuple[float, float, float]:
    return (
        corner[0] + local[0] * extent[0],
        corner[1] + local[1],
        corner[2] + local[2] * extent[1],
    )


def vertex_index(vx: int, vz: int) -> int:
    return vz * RETAIL_VERTS + vx


def height_from_bmp(
    samples: list[int],
    w: int,
    h: int,
    gx: int,
    gz: int,
    loc_z_uu: float,
    scale_z_uu: float,
) -> float:
    if gx >= QUADS:
        gx = QUADS - 1
    if gz >= QUADS:
        gz = QUADS - 1
    iu, iv = gx, gz
    iu, iv = iv, iu  # RetailBakeOrientation = 1
    texel = bmp_texel(samples, w, h, iu, iv)
    world_y_uu = loc_z_uu + (texel - 32768.0) * (scale_z_uu / 256.0)
    return world_y_uu / UU_PER_M


_GEO_CACHE: dict[str, bytes | None] = {}


def try_geodata_y(tile: str, world_x: float, world_z: float) -> float | None:
    """Nearest geodata node when a .geodata zip exists (sparse tiles only)."""
    zpath = STREAM_GEO / f"{tile}.geodata"
    if not zpath.is_file():
        return None
    if tile not in _GEO_CACHE:
        with zipfile.ZipFile(zpath) as zf:
            with zf.open("geodata") as fh:
                _GEO_CACHE[tile] = fh.read()
    data = _GEO_CACHE[tile]
    if not data:
        return None
    node_size_uu = 8.0
    best = None
    best_d = 1e30
    for i in range(0, len(data) - 5, 6):
        x, y, z = struct.unpack_from("<hhh", data, i)
        wx_m = x * node_size_uu / UU_PER_M
        wy_m = y * node_size_uu / UU_PER_M
        wz_m = z * node_size_uu / UU_PER_M
        d = (wx_m - world_x) ** 2 + (wz_m - world_z) ** 2
        if d < best_d:
            best_d = d
            best = wy_m
    return best


def border_row(
    tile_a: str,
    tile_b: str,
    edge: str,
    positions_a: list,
    positions_b: list,
    meta_a: dict,
    meta_b: dict,
    bmp_a,
    bmp_b,
) -> list[dict]:
    corner_a = unity_corner_m(meta_a)
    corner_b = unity_corner_m(meta_b)
    ext_a = sheet_extent_m(meta_a)
    ext_b = sheet_extent_m(meta_b)
    loc_a, scale_a = location_scale(meta_a)
    loc_b, scale_b = location_scale(meta_b)
    wa, ha, samp_a = bmp_a
    wb, hb, samp_b = bmp_b
    rows = []
    for vx in range(RETAIL_VERTS):
        if edge == "+Z":
            ia = vertex_index(vx, QUADS)
            ib = vertex_index(vx, 0)
            gx, gz = vx, QUADS
            tb = (vx, 0)
        elif edge == "+X":
            ia = vertex_index(QUADS, vx)
            ib = vertex_index(0, vx)
            gx, gz = QUADS, vx
            tb = (0, vx)
        else:
            raise ValueError(edge)
        wa_pos = world_pos(corner_a, ext_a, positions_a[ia])
        wb_pos = world_pos(corner_b, ext_b, positions_b[ib])
        hm_y = height_from_bmp(samp_a, wa, ha, gx, gz, loc_a[2], scale_a[2])
        geo_y = try_geodata_y(tile_a, wa_pos[0], wa_pos[2]) if vx == QUADS // 2 else None
        rows.append(
            {
                "tile_a": tile_a,
                "tile_b": tile_b,
                "edge": edge,
                "vx": vx,
                "world_x": wa_pos[0],
                "world_z": wa_pos[2],
                "y_a": wa_pos[1],
                "y_b": wb_pos[1],
                "dy_ab": abs(wa_pos[1] - wb_pos[1]),
                "dxz_ab": ((wa_pos[0] - wb_pos[0]) ** 2 + (wa_pos[2] - wb_pos[2]) ** 2) ** 0.5,
                "y_heightmap_m": hm_y,
                "dy_mesh_heightmap": abs(wa_pos[1] - hm_y),
                "y_geodata": geo_y,
                "dy_mesh_geodata": abs(wa_pos[1] - geo_y) if geo_y is not None else None,
            }
        )
    return rows


def main() -> int:
    out_dir = Path("/Users/nikitarakitin/fineage-review/2937")
    out_dir.mkdir(parents=True, exist_ok=True)
    meshes = sheet_mesh_paths()
    all_rows: list[dict] = []
    failures: list[str] = []

    tiles = sorted(meshes.keys())
    by_id = {parse_tile_id(t): t for t in tiles if "_" in t and t[0].isdigit()}

    for (tx, ty), tile_a in sorted(by_id.items()):
        try:
            meta_a = read_terrain_info(tile_a)
            pos_a = read_positions(meshes[tile_a])
            if len(pos_a) != RETAIL_VERTS * RETAIL_VERTS:
                failures.append(f"{tile_a}: vertex count {len(pos_a)} != {RETAIL_VERTS ** 2}")
                continue
            bmp_a = read_bmp_heights(height_bmp_path(tile_a, meta_a))
        except Exception as ex:
            failures.append(f"{tile_a}: {ex}")
            continue

        for ntx, nty, edge in ((tx + 1, ty, "+Z"), (tx, ty + 1, "+X")):
            tile_b = by_id.get((ntx, nty))
            if not tile_b:
                continue
            try:
                meta_b = read_terrain_info(tile_b)
                pos_b = read_positions(meshes[tile_b])
                if len(pos_b) != RETAIL_VERTS * RETAIL_VERTS:
                    failures.append(f"{tile_b}: vertex count {len(pos_b)} != {RETAIL_VERTS ** 2}")
                    continue
                bmp_b = read_bmp_heights(height_bmp_path(tile_b, meta_b))
                all_rows.extend(border_row(tile_a, tile_b, edge, pos_a, pos_b, meta_a, meta_b, bmp_a, bmp_b))
            except Exception as ex:
                failures.append(f"{tile_a}->{tile_b} {edge}: {ex}")

    tsv = out_dir / "border-seams.tsv"
    with tsv.open("w", encoding="utf-8") as fh:
        fh.write(
            "tile_a\ttile_b\tedge\tvx\tworld_x_m\tworld_z_m\ty_a_m\ty_b_m\tdy_ab_m\tdxz_ab_m\t"
            "y_heightmap_m\tdy_mesh_heightmap_m\ty_geodata_m\tdy_mesh_geodata_m\n"
        )
        for r in all_rows:
            fh.write(
                f"{r['tile_a']}\t{r['tile_b']}\t{r['edge']}\t{r['vx']}\t"
                f"{r['world_x']:.6f}\t{r['world_z']:.6f}\t{r['y_a']:.6f}\t{r['y_b']:.6f}\t"
                f"{r['dy_ab']:.6f}\t{r['dxz_ab']:.6f}\t{r['y_heightmap_m']:.6f}\t{r['dy_mesh_heightmap']:.6f}\t"
                f"{(r['y_geodata'] if r['y_geodata'] is None else format(r['y_geodata'], '.6f'))}\t"
                f"{(r['dy_mesh_geodata'] if r['dy_mesh_geodata'] is None else format(r['dy_mesh_geodata'], '.6f'))}\n"
            )

    pair_summary = out_dir / "border-pair-summary.tsv"
    pairs: dict[tuple[str, str, str], list[dict]] = {}
    for r in all_rows:
        pairs.setdefault((r["tile_a"], r["tile_b"], r["edge"]), []).append(r)

    with pair_summary.open("w", encoding="utf-8") as fh:
        fh.write("tile_a\ttile_b\tedge\tmax_dy_ab_m\tmax_dxz_ab_m\tmax_dy_heightmap_m\tmax_dy_geodata_m\n")
        for key, rows in sorted(pairs.items()):
            fh.write(
                f"{key[0]}\t{key[1]}\t{key[2]}\t"
                f"{max(r['dy_ab'] for r in rows):.6f}\t"
                f"{max(r['dxz_ab'] for r in rows):.6f}\t"
                f"{max(r['dy_mesh_heightmap'] for r in rows):.6f}\t"
                f"{max((r['dy_mesh_geodata'] or 0) for r in rows):.6f}\n"
            )

    try:
        import matplotlib.pyplot as plt

        for label, tiles_focus in (
            ("pilot-19_18-20_18", [("19_18", "20_18", "+Z")]),
            ("outliers", [("18_24", "19_24", "+Z"), ("19_13", "20_13", "+Z"), ("21_17", "22_17", "+Z")]),
        ):
            fig, axes = plt.subplots(1, 2, figsize=(12, 4))
            for tile_a, tile_b, edge in tiles_focus:
                key = (tile_a, tile_b, edge)
                if key not in pairs:
                    continue
                rows = pairs[key]
                vx = [r["vx"] for r in rows]
                axes[0].plot(vx, [r["dy_ab"] for r in rows], label=f"{tile_a}->{tile_b} {edge}")
                axes[1].plot(vx, [r["dxz_ab"] for r in rows], label=f"{tile_a}->{tile_b} {edge}")
            axes[0].set_title("Border |ΔY| (m)")
            axes[1].set_title("Border XZ gap (m)")
            for ax in axes:
                ax.legend(fontsize=8)
                ax.set_xlabel("border vertex index")
            fig.tight_layout()
            fig.savefig(out_dir / f"{label}.png", dpi=150)
            plt.close(fig)
    except ImportError:
        print("matplotlib not installed; skipped PNG charts", file=sys.stderr)

    highlight = out_dir / "inspect-notes.txt"
    with highlight.open("w", encoding="utf-8") as fh:
        fh.write("Individual inspection targets (#2937 PR C)\n")
        for tile in ("18_24", "19_13", "21_17", "18_14"):
            m = meshes.get(tile)
            if m:
                try:
                    vc = int_field(m.read_bytes(), "m_VertexCount")
                    fh.write(f"{tile}: m_VertexCount={vc}\n")
                except Exception as ex:
                    fh.write(f"{tile}: {ex}\n")
        fh.write("\nFailures during scan:\n")
        for line in failures:
            fh.write(line + "\n")

    if failures:
        print("terrain-2937-border-evidence: issues:", *failures, sep="\n  ", file=sys.stderr)
        return 1
    print(f"Wrote {tsv} ({len(all_rows)} border samples) and {pair_summary}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())