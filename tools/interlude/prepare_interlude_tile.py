#!/usr/bin/env python3
"""Phase A helper: L2TerrainExtractor output -> Fineage Maps/Meta + texture bins (#476)."""

from __future__ import annotations

import argparse
import json
import re
import shutil
import struct
import subprocess
import sys
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[2]
UNITY = REPO_ROOT / "l2-unity"
sys.path.insert(0, str(REPO_ROOT / "tools" / "interlude"))
sys.path.insert(0, str(REPO_ROOT / "scripts" / "lib"))
from tile_terrain_official import (  # noqa: E402
    TERRAIN_HEIGHT_UNAVAILABLE_JSON,
    height_raw_available,
    is_retail_missing_height_package_tile,
    load_official,
    resolve_placement,
    write_terrain_height_unavailable_marker,
)
from sma_collision_flags import (  # noqa: E402
    REQUIRED_T3D_FLAGS,
    _JSON_TO_T3D,
    build_flag_map_from_static_meshes,
    default_collision_flags,
    patch_t3d_static_mesh_collision,
)
MAPS = UNITY / "Assets/Resources/Data/Maps"
TEXTURES = UNITY / "Assets/Resources/Data/Textures"
QUAD_VIS_CATALOG = UNITY / "docs/interlude-ref/world/quadvisibility"

def unreal_rotator(deg: float) -> int:
    return int(round(deg * 65536.0 / 360.0))


def write_height_bmp(raw_path: Path, bmp_path: Path) -> None:
    raw = raw_path.read_bytes()
    side = int((len(raw) // 2) ** 0.5)
    if side * side * 2 != len(raw):
        raise ValueError(f"unexpected height raw size {len(raw)}")
    # BMP: 54-byte header + 16-bit grayscale rows (bottom-up)
    row_bytes = side * 2
    padded = (row_bytes + 3) & ~3
    pixel_offset = 54
    file_size = pixel_offset + padded * side
    header = bytearray(54)
    header[0:2] = b"BM"
    struct.pack_into("<I", header, 2, file_size)
    struct.pack_into("<I", header, 10, pixel_offset)
    struct.pack_into("<I", header, 14, 40)
    struct.pack_into("<i", header, 18, side)
    struct.pack_into("<i", header, 22, side)
    struct.pack_into("<H", header, 26, 1)
    struct.pack_into("<H", header, 28, 16)
    out = bytearray(header)
    pad = padded - row_bytes
    for row in range(side - 1, -1, -1):
        start = row * row_bytes
        out.extend(raw[start : start + row_bytes])
        if pad:
            out.extend(b"\x00" * pad)
    bmp_path.parent.mkdir(parents=True, exist_ok=True)
    bmp_path.write_bytes(out)


def find_ground_texture(extract_dir: Path, ground: str) -> Path | None:
    d = extract_dir / "terraintextures"
    if not d.is_dir():
        return None
    want = ground.lower() + ".png"
    for f in d.iterdir():
        if f.name.lower() == want:
            return f
    return None


def parse_metadata(meta_path: Path) -> dict:
    splats: list[tuple[int, str, str]] = []
    loc = (0.0, 0.0, 0.0)
    has_location = False
    for line in meta_path.read_text(encoding="utf-8").splitlines():
        line = line.strip()
        if line.startswith("location_x="):
            loc = (float(line.split("=", 1)[1]), loc[1], loc[2])
            has_location = True
        elif line.startswith("location_y="):
            loc = (loc[0], float(line.split("=", 1)[1]), loc[2])
            has_location = True
        elif line.startswith("location_z="):
            loc = (loc[0], loc[1], float(line.split("=", 1)[1]))
            has_location = True
        m = re.match(r"splatmap_(\d+)=[^,]+,(\S+)", line)
        if m:
            ground_ref = m.group(2)
            # Metadata may use Package.TextureName from TerrainInfo refs.
            ground_name = ground_ref.split(".", 1)[-1] if "." in ground_ref else ground_ref
            splats.append((int(m.group(1)), ground_name, ""))
    splats.sort(key=lambda x: x[0])
    return {"location": loc, "has_location": has_location, "splats": splats}


TILE_SIZE_UU = 32768.0
ORIGIN_TILE = (20, 18)
ORIGIN_UU = 16384.0


def grid_location(tile_id: str) -> tuple[float, float, float]:
    """Tile id -> the X/Y the world grid requires; Z is 0 because the id cannot carry height."""
    tx, ty = (int(p) for p in tile_id.split("_", 1))
    return (
        ORIGIN_UU + (tx - ORIGIN_TILE[0]) * TILE_SIZE_UU,
        ORIGIN_UU + (ty - ORIGIN_TILE[1]) * TILE_SIZE_UU,
        0.0,
    )


def check_grid_location(tile_id: str, loc: tuple[float, float, float]) -> None:
    """Refuse a dumped Location whose X/Y disagree with the tile id. Z is measured, not derived."""
    gx, gy, _ = grid_location(tile_id)
    if abs(loc[0] - gx) > 0.5 or abs(loc[1] - gy) > 0.5:
        raise SystemExit(
            f"ERROR {tile_id}: dumped location ({loc[0]}, {loc[1]}, {loc[2]}) disagrees with the "
            f"world grid ({gx}, {gy}); the dump is wrong, re-export the tile"
        )



def _quad_visibility_lines(meta: dict) -> list[str]:
    if meta.get("retail_missing_height_package"):
        return []
    words = meta.get("quad_words")
    if not words:
        words = [-1] * 2048
    if len(words) != 2048:
        raise SystemExit(
            f"ERROR QuadVisibilityBitmap must have 2048 words (256x256 bits), got {len(words)}"
        )
    return [f"QuadVisibilityBitmap({i})={int(w)}" for i, w in enumerate(words)]


def load_quad_visibility(path: Path) -> list[int] | None:
    """Official 2048 signed words, one per line, from DumpTerrainHoles / a Phase A sidecar."""
    if not path.is_file():
        return None
    words = []
    for line in path.read_text(encoding="utf-8").splitlines():
        s = line.split("#", 1)[0].strip()
        if not s:
            continue
        words.append(int(s))
    return words


def load_quad_visibility_from_terrain_info0(path: Path) -> list[int] | None:
    """Read the committed 2048-word bitmap from TerrainInfo0.txt (if complete)."""
    if not path.is_file():
        return None
    words: dict[int, int] = {}
    for line in path.read_text(encoding="utf-8").splitlines():
        m = re.match(r"QuadVisibilityBitmap\((\d+)\)=(-?\d+)", line.strip())
        if m:
            words[int(m.group(1))] = int(m.group(2))
    if len(words) != 2048:
        return None
    return [words[i] for i in range(2048)]


def resolve_quad_visibility_words(tile_id: str, extract_src: Path) -> list[int]:
    """Official 2048-word QuadVisibilityBitmap for Phase A meta / new TerrainInfo0.

    L2TerrainExtractor does not emit quadvisibility.txt today. Falling back to all-visible on
    Giran-scale town tiles cuts terrain in the wrong places (#2713). Order: extract sidecar,
    interlude-ref catalog (Cruma dump), then the shipped TerrainInfo0.txt.
    """
    sidecar = extract_src / "quadvisibility.txt"
    qwords = load_quad_visibility(sidecar)
    if qwords is not None:
        if len(qwords) != 2048:
            raise SystemExit(
                f"ERROR {tile_id}: {sidecar} must have 2048 words, got {len(qwords)}"
            )
        return qwords

    catalog = QUAD_VIS_CATALOG / f"{tile_id}.quadvisibility.txt"
    qwords = load_quad_visibility(catalog)
    if qwords is not None:
        if len(qwords) != 2048:
            raise SystemExit(
                f"ERROR {tile_id}: catalog {catalog} must have 2048 words, got {len(qwords)}"
            )
        print(
            f"{tile_id}: QuadVisibilityBitmap from catalog "
            f"{catalog.relative_to(REPO_ROOT)} ({_hidden_quad_count(qwords)} hidden quads)"
        )
        if not sidecar.is_file():
            sidecar.write_text("\n".join(str(int(w)) for w in qwords) + "\n", encoding="utf-8")
        return qwords

    info0 = MAPS / tile_id / "Meta" / "TerrainInfo0.txt"
    qwords = load_quad_visibility_from_terrain_info0(info0)
    if qwords is not None:
        print(
            f"{tile_id}: QuadVisibilityBitmap from committed {info0.relative_to(REPO_ROOT)} "
            f"({_hidden_quad_count(qwords)} hidden quads)"
        )
        return qwords

    print(
        f"WARN {tile_id}: no {sidecar} — writing 2048 all-visible words; "
        "add docs/interlude-ref/world/quadvisibility/<tile>.quadvisibility.txt when the tile has holes"
    )
    return [-1] * 2048


def _hidden_quad_count(words: list[int]) -> int:
    hidden = 0
    for qy in range(256):
        for qx in range(256):
            i = qy * 256 + qx
            if ((words[i // 32] >> (i % 32)) & 1) == 0:
                hidden += 1
    return hidden

def build_terrain_info0(
    tile_id: str, meta: dict, tile_tex_pkg: str, terrain_map_line: str
) -> str:
    # Layer 0 uses shared base; splat layers use T_XX_YY ground + Height alphas.
    lines = [
        terrain_map_line,
        "TerrainScale=(X=128.000000,Y=128.000000,Z=76.000000)",
    ]
    layer0 = (
        "Layers(0)=(Texture=Texture'T_texture.Texture.Base',"
        "AlphaMap=Texture'T_texture.Texture.layer0',"
        "UScale=1.000000,VScale=1.000000,"
        "TerrainMatrix=(XPlane=(X=0.007813),YPlane=(Y=0.007813),ZPlane=(Z=3.368421),"
        "WPlane=(W=1.000000,X=0.062500,Y=-0.093750,Z=365031.500000)),"
        "KFriction=196608.000000,KRestitution=-9567.051758,"
        "Scale=(X=128.000000,Y=128.000000,Z=76.000000),"
        "ToWorld(0)=(X=1024.000000,Y=-1536.000000,Z=32171.964844),"
        "ToWorld(1)=(X=128.000000),ToWorld(2)=(Y=128.000000),ToWorld(3)=(Z=0.296875),"
        "ToMaskmap(0)=(X=-131072.000000,Y=196608.000000,Z=-9551.051758),"
        "ToMaskmap(1)=(X=0.007813),ToMaskmap(2)=(Y=0.007813),ToMaskmap(3)=(Z=3.368421))"
    )
    lines.append(layer0)
    idx = 1
    for layer_num, ground, _ in meta["splats"]:
        if layer_num == 0:
            continue
        alpha = f"{tile_id}_splat{layer_num}"
        layer = (
            f"Layers({idx})=(Texture=Texture'{tile_tex_pkg}.{ground}',"
            f"AlphaMap=Texture'{tile_tex_pkg}.Height.{alpha}',"
            "UScale=1.000000,VScale=1.000000,"
            "TerrainMatrix=(XPlane=(X=0.007813),YPlane=(Y=0.007813),ZPlane=(Z=3.368421),"
            "WPlane=(W=1.000000,X=0.062500,Y=-0.093750,Z=365031.500000)),"
            "KFriction=196608.000000,KRestitution=-9567.051758,"
            "Scale=(X=32.000000,Y=32.000000,Z=76.000000),"
            "ToWorld(0)=(X=4096.000000,Y=-6144.000000,Z=32171.964844),"
            "ToWorld(1)=(X=32.000000),ToWorld(2)=(Y=32.000000),ToWorld(3)=(Z=0.296875),"
            "ToMaskmap(0)=(X=-131072.000000,Y=196608.000000,Z=-9551.051758),"
            "ToMaskmap(1)=(X=0.031250),ToMaskmap(2)=(Y=0.031250),ToMaskmap(3)=(Z=3.368421))"
        )
        lines.append(layer)
        idx += 1
    # Official bitmap is 256x256 bits = 2048 uint32 words (not 64). All-visible is -1.
    # If Phase A wrote quadvisibility.txt (one signed int per line), use those words.
    lines.extend(_quad_visibility_lines(meta))
    # World placement: without these the Unity terrain bakes at origin (#559 / Elven Village).
    if not meta.get("has_location"):
        raise SystemExit(
            f"ERROR {tile_id}: extract metadata has no location_x/y/z; the tile cannot be placed"
        )
    check_grid_location(tile_id, meta["location"])
    lx, ly, lz = meta["location"]
    lines.append(f"Location=(X={lx:.6f},Y={ly:.6f},Z={lz:.6f})")
    lines.append("DrawScale=10.000000")
    sectors = int(meta.get("sectors") or 0)
    if sectors <= 0:
        raise SystemExit(
            f"ERROR {tile_id}: heightmap sector count missing; cannot write GeneratedSectorCounter"
        )
    lines.append(f"GeneratedSectorCounter={sectors}")
    return "\n".join(lines) + "\n"


def build_t3d(tile_id: str, terrain_info0: str, static_meshes: list[dict]) -> tuple[str, list[str]]:
    out = ["Begin Map", f"Begin Actor Class=TerrainInfo Name=TerrainInfo0"]
    for line in terrain_info0.splitlines():
        if line.startswith("TerrainMap=") or line.startswith("TerrainScale=") or line.startswith("Layers("):
            out.append("    " + line)
        elif line.startswith((
            "DecoLayers(",
            "QuadVisibilityBitmap(",
            "EdgeTurnBitmap(",
            "Location=",
            "DrawScale=",
            "GeneratedSectorCounter=",
        )):
            out.append("    " + line)
    out.append("End Actor")
    individuals: list[str] = []
    for mesh in static_meshes:
        name = mesh.get("name") or "StaticMeshActor"
        mesh_path = mesh.get("meshPath") or f"{mesh['package']}.{mesh['mesh']}"
        loc = mesh["location"]
        rot = mesh.get("rotation") or {}
        pitch = unreal_rotator(float(rot.get("pitch", 0)))
        yaw = unreal_rotator(float(rot.get("yaw", 0)))
        roll = unreal_rotator(float(rot.get("roll", 0)))
        scale = mesh.get("scale") or {}
        draw = float(scale.get("uniform") or 1.0)
        rot_parts = []
        if pitch:
            rot_parts.append(f"Pitch={pitch}")
        if yaw:
            rot_parts.append(f"Yaw={yaw}")
        if roll:
            rot_parts.append(f"Roll={roll}")
        rot_str = ",".join(rot_parts) if rot_parts else "Yaw=0"
        out.append(f"Begin Actor Class=StaticMeshActor Name={name}")
        out.append(f"    StaticMesh=StaticMesh'{mesh_path}'")
        out.append(
            f"    Location=(X={loc['x']:.6f},Y={loc['y']:.6f},Z={loc['z']:.6f})"
        )
        out.append(f"    Rotation=({rot_str})")
        sway_rot = mesh.get("swayRotationOrig") or mesh.get("swayRotation") or {}
        sway_pitch = unreal_rotator(float(sway_rot.get("pitch", 0)))
        sway_yaw = unreal_rotator(float(sway_rot.get("yaw", 0)))
        sway_roll = unreal_rotator(float(sway_rot.get("roll", 0)))
        sway_parts = []
        if sway_pitch:
            sway_parts.append(f"Pitch={sway_pitch}")
        if sway_yaw:
            sway_parts.append(f"Yaw={sway_yaw}")
        if sway_roll:
            sway_parts.append(f"Roll={sway_roll}")
        if sway_parts:
            out.append(f"    SwayRotationOrig=({','.join(sway_parts)})")
        out.append(f"    DrawScale={draw:.6f}")
        # DrawScale3D carries mirroring (e.g. X=-1 on Elven plaza pillars); dropping it
        # rendered mirrored instances 90deg off along the curb.
        sx = float(scale.get("x", 1.0)); sy = float(scale.get("y", 1.0)); sz = float(scale.get("z", 1.0))
        if (sx, sy, sz) != (1.0, 1.0, 1.0) and not (sx == sy == sz == draw):
            out.append(f"    DrawScale3D=(X={sx:.6f},Y={sy:.6f},Z={sz:.6f})")
        flags = mesh.get("flags") or {}
        resolved = default_collision_flags()
        for json_key, t3d_key in _JSON_TO_T3D.items():
            if json_key in flags:
                resolved[t3d_key] = bool(flags[json_key])
        for t3d_key in REQUIRED_T3D_FLAGS:
            out.append(f"    {t3d_key}={'True' if resolved[t3d_key] else 'False'}")
        out.append("End Actor")
        individuals.append(mesh_path)
    out.append("End Map")
    return "\n".join(out) + "\n", individuals


# TerrainInfo0 fields this importer owns (Phase A baseline). Layers, DecoLayers and the
# QuadVisibilityBitmap belong to tools/interlude-extract/rebuild_*.py and apply_quad_visibility.py;
# GeneratedSectorCounter is not owned here either — it is the original map's UE2 regenerate counter
# (16_25 = 2816, 17_24 = 512), and the Phase A extract carries no value for it.
OWNED_FIELDS = (
    "TerrainMap=",
    "TerrainScale=",
    "Location=",
    "DrawScale=",
    "GeneratedSectorCounter=",
)

# Of the owned fields, only these are ever inserted into a file that already exists: the bake
# cannot build a tile without them. DrawScale is part of the original dump but no parser reads it
# (only StaticMeshActor's DrawScale is read), so adding it to an existing tile would be churn.
REQUIRED_FIELDS = (
    "TerrainMap=",
    "TerrainScale=",
    "Location=",
    "GeneratedSectorCounter=",
)


def _owned_key(stripped: str) -> str | None:
    for key in OWNED_FIELDS:
        if stripped.startswith(key):
            return key
    return None


def owned_values(terrain_info0: str) -> dict[str, str]:
    values: dict[str, str] = {}
    for line in terrain_info0.splitlines():
        key = _owned_key(line.strip())
        if key is not None:
            values[key] = line.strip()
    return values


def fill_missing_fields(lines: list[str], terrain_info0: str, indent: str = "") -> list[str]:
    """Insert only the owned fields a block is missing; never rewrite an existing value.

    Everything else — `Layers(`, `DecoLayers(`, `QuadVisibilityBitmap(`, brushes, static-mesh actors,
    and any owned field already present — is left byte-for-byte as it was, because another writer or
    an earlier, more precise step owns it. The indentation already on the block is kept so a `.t3d`
    actor stays valid.
    """
    values = owned_values(terrain_info0)
    present = {_owned_key(line.strip()) for line in lines}
    missing = [values[key] for key in REQUIRED_FIELDS if key in values and key not in present]
    if not missing:
        return list(lines)

    out = list(lines)
    last_owned = -1
    for i, line in enumerate(out):
        if _owned_key(line.strip()) is not None:
            last_owned = i
    insert_at = last_owned + 1 if last_owned >= 0 else 0
    out[insert_at:insert_at] = [indent + line for line in missing]
    return out


def strip_brush_actors(text: str) -> str:
    """Remove every top-level Brush actor block; static meshes may sit after early sky brushes (#2064 17_25)."""
    lines = text.splitlines()
    out: list[str] = []
    i = 0
    while i < len(lines):
        if lines[i].startswith("Begin Actor Class=Brush Name="):
            while i < len(lines) and lines[i].strip() != "End Actor":
                i += 1
            if i < len(lines):
                i += 1
            continue
        out.append(lines[i])
        i += 1
    body = "\n".join(out)
    if text.endswith("\n") and body and not body.endswith("\n"):
        body += "\n"
    return body


def append_merged_brush_dump(base_t3d: str, merged_brush_text: str) -> str:
    merged_brush_text = merged_brush_text.lstrip("\n")
    base = base_t3d.rstrip("\n") + "\n"
    return base + merged_brush_text + ("\n" if not merged_brush_text.endswith("\n") else "")


def patch_t3d_terrain_actor(text: str, terrain_info0: str) -> str:
    lines = text.splitlines()
    start = end = None
    for i, line in enumerate(lines):
        if line.strip().startswith("Begin Actor Class=TerrainInfo Name=TerrainInfo0"):
            start = i
            for j in range(i + 1, len(lines)):
                if lines[j].strip().startswith("End Actor"):
                    end = j
                    break
            break
    if start is None or end is None:
        raise SystemExit("ERROR no TerrainInfo0 actor block to patch; re-dump the tile t3d")
    patched = fill_missing_fields(lines[start + 1 : end], terrain_info0, "    ")
    nl = "\r\n" if text.endswith("\r\n") else "\n"
    body = nl.join(lines[: start + 1] + patched + lines[end:])
    return body + (nl if text.endswith(("\n", "\r\n")) else "")


def merge_terrain_info0(existing: str, generated: str) -> str:
    """Fill only the owned fields an existing TerrainInfo0.txt is missing.

    This importer is the Phase A baseline generator, not the owner of a shipped tile: once a tile
    exists, its `TerrainMap` (e.g. the shoreline `T_16_25_Classic` packages), its exact `Location`
    and its counters came from the original dump or a later, more precise step. Overwriting them
    would silently revert those choices, so an existing value always wins and only a gap is filled
    — reported by name, never guessed.
    """
    trailing = "\n" if existing.endswith("\n") else ""
    return "\n".join(fill_missing_fields(existing.splitlines(), generated)) + trailing


def _finish_t3d_and_static_mesh_list(
    tile_id: str,
    src: Path,
    meta_dir: Path,
    t3d_body: str,
    individuals: list[str],
    static_meshes: list[dict],
    terrain_info0: str,
) -> None:
    brushes_t3d = src / "brushes.t3d"
    level_bsp_t3d = src / "level_bsp.t3d"
    merged_brush_text = ""
    if level_bsp_t3d.is_file() and not brushes_t3d.is_file():
        raise SystemExit(
            f"ERROR {tile_id}: {brushes_t3d} is missing but {level_bsp_t3d} exists; "
            f"BrushDump must succeed (tools/interlude/BrushDump.java) before merge"
        )
    if brushes_t3d.is_file():
        if not level_bsp_t3d.is_file():
            raise SystemExit(
                f"ERROR {tile_id}: {level_bsp_t3d} is missing; the compiled level BSP is the source of the "
                f"tile's CSG boundary (tools/interlude/LevelBspDump.java) and the authored brush polygons "
                f"alone lose every surface drawn on a CSG_Subtract brush"
            )
        merged_t3d = src / "brushes_merged.t3d"
        subprocess.run(
            [
                sys.executable,
                str(REPO_ROOT / "tools/interlude/merge_level_bsp.py"),
                "--authored",
                str(brushes_t3d),
                "--compiled",
                str(level_bsp_t3d),
                "--out",
                str(merged_t3d),
            ],
            check=True,
        )
        merged_brush_text = merged_t3d.read_text(encoding="utf-8")
        t3d_body = append_merged_brush_dump(t3d_body, merged_brush_text)
        print(f"{tile_id}: appended BSP brushes (sky authored + compiled level BSP) from {merged_t3d}")
    elif level_bsp_t3d.is_file():
        raise SystemExit(
            f"ERROR {tile_id}: {level_bsp_t3d} without {brushes_t3d}; BrushDump must succeed before prepare"
        )
    else:
        print(f"WARN {tile_id}: no {brushes_t3d} (BSP decks/floors will be missing)")
    uniq_individuals = sorted(set(individuals))
    t3d_path = meta_dir / f"{tile_id}.t3d"
    if t3d_path.is_file():
        existing = t3d_path.read_text(encoding="utf-8")
        body = patch_t3d_terrain_actor(existing, terrain_info0)
        if brushes_t3d.is_file():
            body = strip_brush_actors(body)
            body = append_merged_brush_dump(body, merged_brush_text)
        collision_map = build_flag_map_from_static_meshes(static_meshes)
        body, flag_lines = patch_t3d_static_mesh_collision(body, collision_map)
        if body != existing:
            t3d_path.write_text(body, encoding="utf-8")
            print(
                f"{tile_id}: updated {t3d_path.name} (terrain patch"
                + (" + compiled BSP brushes)" if brushes_t3d.is_file() else "")
                + (f"; +{flag_lines} SMA collision flag line(s)" if flag_lines else "")
                + ")"
            )
    else:
        collision_map = build_flag_map_from_static_meshes(static_meshes)
        t3d_body, flag_lines = patch_t3d_static_mesh_collision(t3d_body, collision_map)
        t3d_path.write_text(t3d_body, encoding="utf-8")
        if flag_lines:
            print(f"{tile_id}: wrote {flag_lines} SMA collision flag line(s) into new {t3d_path.name}")
    (meta_dir / "StaticMeshActorIndividuals.txt").write_text(
        "\n".join(uniq_individuals) + "\n", encoding="utf-8"
    )


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("tile_id", help="e.g. 22_22")
    ap.add_argument(
        "--extract-dir",
        type=Path,
        default=REPO_ROOT / ".work/interlude-extract",
    )
    ap.add_argument(
        "--tile-texture-package",
        default="",
        help="Unreal texture package name (default T_{tile_id})",
    )
    args = ap.parse_args()
    tile_id = args.tile_id
    tile_tex = args.tile_texture_package or f"T_{tile_id}"
    official = load_official(tile_id)
    src = args.extract_dir / tile_id
    if not src.is_dir():
        raise SystemExit(f"missing extract dir {src}")

    meta_path = src / f"{tile_id}_metadata.txt"
    if not meta_path.is_file():
        ref_pkg = official.terrain_map.package
        if ref_pkg.upper().startswith("T_"):
            ref_tile = ref_pkg[2:]
            alt = args.extract_dir / ref_tile / f"{ref_tile}_metadata.txt"
            if alt.is_file():
                print(
                    f"WARN {tile_id}: no {meta_path.name}; metadata from referenced tile {ref_tile}"
                )
                meta_path = alt
    sm_path = src / "staticmeshes.json"
    for p in (meta_path, sm_path):
        if not p.is_file():
            raise SystemExit(f"missing {p}")

    meta_dir = MAPS / tile_id / "Meta"
    meta_dir.mkdir(parents=True, exist_ok=True)
    unavailable_marker = meta_dir / TERRAIN_HEIGHT_UNAVAILABLE_JSON

    has_height = height_raw_available(tile_id, args.extract_dir)
    if not has_height:
        if not is_retail_missing_height_package_tile(tile_id):
            from tile_terrain_official import find_height_raw_path

            find_height_raw_path(tile_id, args.extract_dir)
        meta = parse_metadata(meta_path)
        meta["location"] = resolve_placement(tile_id, meta["location"], official)
        meta["sectors"] = 256
        meta["splats"] = meta.get("splats") or []
        meta["retail_missing_height_package"] = True
        write_terrain_height_unavailable_marker(meta_dir, tile_id, official)
        sm_data = json.loads(sm_path.read_text(encoding="utf-8"))
        static_meshes = sm_data["staticMeshes"]
        terrain_info0 = build_terrain_info0(
            tile_id,
            meta,
            tile_tex,
            official.terrain_map_texture_line(),
        )
        info0_path = meta_dir / "TerrainInfo0.txt"
        info0_path.write_text(terrain_info0, encoding="utf-8")
        print(f"ERROR {tile_id}: retail TerrainMap height unavailable — wrote {unavailable_marker.name}")
        t3d_body, individuals = build_t3d(tile_id, terrain_info0, static_meshes)
        _finish_t3d_and_static_mesh_list(
            tile_id, src, meta_dir, t3d_body, individuals, static_meshes, terrain_info0
        )
        print(
            f"Wrote meta for {tile_id} without height bmp ({len(static_meshes)} actors); "
            "terrain bake steps will skip in Unity"
        )
        return

    if unavailable_marker.is_file():
        unavailable_marker.unlink()
        print(f"{tile_id}: removed stale {unavailable_marker.name} (height raw is present)")

    from tile_terrain_official import find_height_raw_path

    raw_path = find_height_raw_path(tile_id, args.extract_dir)
    if raw_path.parent != src:
        staged = src / f"{tile_id}_heightmap.raw"
        if not staged.is_file() or staged.read_bytes() != raw_path.read_bytes():
            staged.write_bytes(raw_path.read_bytes())
        raw_path = staged

    meta = parse_metadata(meta_path)
    meta["location"] = resolve_placement(tile_id, meta["location"], official)
    raw_bytes = raw_path.read_bytes()
    side = int((len(raw_bytes) // 2) ** 0.5)
    if side * side * 2 != len(raw_bytes):
        raise SystemExit(f"ERROR {tile_id}: unexpected heightmap raw size {len(raw_bytes)}")
    meta["sectors"] = side
    meta["quad_words"] = resolve_quad_visibility_words(tile_id, src)
    sm_data = json.loads(sm_path.read_text(encoding="utf-8"))
    static_meshes = sm_data["staticMeshes"]

    tex_dir = TEXTURES / tile_tex
    tex_dir.mkdir(parents=True, exist_ok=True)
    height_pkg_dir = TEXTURES / official.texture_package
    height_pkg_dir.mkdir(parents=True, exist_ok=True)
    height_tex_name = official.terrain_map.name

    write_height_bmp(raw_path, height_pkg_dir / f"Height.{height_tex_name}.bmp")

    for layer_num, ground, _ in meta["splats"]:
        splat_file = src / f"{tile_id}_splatmap{layer_num}_layer{layer_num}.png"
        if not splat_file.is_file():
            continue
        if layer_num == 0:
            dest = TEXTURES / "T_texture" / "layer0.png"
            if dest.exists():
                # Shared across tiles; do not clobber a good base alpha with a later tile's splat.
                print(f"{tile_id}: keeping existing {dest}")
            else:
                shutil.copy2(splat_file, dest)
            continue
        alpha_name = f"{tile_id}_splat{layer_num}"
        shutil.copy2(splat_file, tex_dir / f"{alpha_name}.png")
        # Ground diffuse comes from the extractor's terraintextures/ dump. Never fall back to the
        # splat PNG: that made _Layer.asset == _Alphamap.asset (grayscale masks as ground diffuse)
        # => black/dark holes on the ground (Elven 20_19..21_20).
        ground_png = tex_dir / f"{ground}.png"
        ground_src = find_ground_texture(args.extract_dir, ground)
        if ground_src is not None:
            if not ground_png.exists() or ground_png.read_bytes() == splat_file.read_bytes():
                shutil.copy2(ground_src, ground_png)
        elif not ground_png.exists():
            raise SystemExit(
                f"ERROR {tile_id}: ground texture '{ground}' missing — not in "
                f"{args.extract_dir / 'terraintextures'} and no {ground_png}"
            )

    # In an existing tile only this importer's own fields are rewritten: Layers, DecoLayers and the
    # QuadVisibilityBitmap belong to tools/interlude-extract/rebuild_*.py and apply_quad_visibility.py.
    # Regenerating them here from the Phase A extract silently dropped official values (#1686/#1687/#1685).
    terrain_info0 = build_terrain_info0(
        tile_id,
        meta,
        tile_tex,
        official.terrain_map_texture_line(),
    )
    info0_path = meta_dir / "TerrainInfo0.txt"
    if info0_path.is_file():
        existing = info0_path.read_text(encoding="utf-8")
        merged = merge_terrain_info0(existing, terrain_info0)
        if merged != existing:
            info0_path.write_text(merged, encoding="utf-8")
            print(f"{tile_id}: updated placement/scale fields in {info0_path.name}")
        terrain_info0 = merged
    else:
        info0_path.write_text(terrain_info0, encoding="utf-8")
        print(f"{tile_id}: wrote {info0_path.name}")

    t3d_body, individuals = build_t3d(tile_id, terrain_info0, static_meshes)
    _finish_t3d_and_static_mesh_list(
        tile_id, src, meta_dir, t3d_body, individuals, static_meshes, terrain_info0
    )
    # watervolumes.json is owned by tools/interlude-extract/rebuild_water_volumes.py (official brush
    # bounds + the map's water shader from the #1670 dump). This importer does not write it at all:
    # a Phase A extract carries coarser volumes, and replacing them broke the water on 17_25 (#2050).


    print(f"Wrote meta for {tile_id}: {len(static_meshes)} actors")


if __name__ == "__main__":
    main()
