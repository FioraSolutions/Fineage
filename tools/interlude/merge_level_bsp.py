#!/usr/bin/env python3
"""Build a tile's BSP brush dump from the ORIGINAL COMPILED level BSP (#2333).

UnrealEd compiled every brush of an Interlude map into the level model
(`ULevel.Model`: `Model500` on 20_18, `Model30` on 18_14, `Model<level>` on the
rest). That model holds the final CSG boundary: the floor, wall and ramp
surfaces that CSG_Subtract brushes produce inside additive solids (a hall floor
drawn on a subtract brush, a corridor ramp, a doorway reveal) are ordinary
polygons of the compiled model, each attributed to the brush that produced it.

Fineage used to export only the AUTHORED brush polygons (`BrushDump.java`).
`L2BrushBuilder` renders CSG_Add faces and uses CSG_Subtract brushes purely as
carving volumes, so every surface that the map author drew on a subtract brush
disappeared from the mesh — that is the lost temple staircase and the missing
floor beside the brazier columns on 18_14. The cooked `.unr` also does not carry
`Level.Brushes`, so the sequential CSG cannot be replayed in the original order
from the dump; the compiled model is the only lossless source.

Sky is the one exception. `FSkySceneNode` renders the sky zone from its own
child scene, and `L2BrushBuilder.BuildSkyFromT3d` rebuilds it from authored
`CSG_Add` sky brushes only (`L2BrushBuilder.Sky.cs` skips `CSG_Subtract`).
`BuildMerged` likewise never consumes subtract brushes for world mesh. Authored
sky-room subtract shells (L2_Skies textures on a subtract volume) are therefore
omitted from the merged dump; their compiled cap polygons are non-renderable and
excluded from `compiled_world` by the sky-actor partition. Every other actor
comes from the compiled model (renderable polygons only).

Not losing anything silently: every actor of either source must appear in
exactly one output group; an actor present in both sources is a partition error,
not a merge decision.

Usage:
  python3 tools/interlude/merge_level_bsp.py \
      --authored <extract>/brushes.t3d \
      --compiled <extract>/level_bsp.t3d \
      --out <extract>/brushes.t3d
"""

from __future__ import annotations

import argparse
import re
import sys
from pathlib import Path

ACTOR_RE = re.compile(r"^Begin Actor Class=Brush Name=(\S+)$", re.M)
POLY_BEGIN_RE = re.compile(r"^(\s+)Begin Polygon Texture=(\S+) Flags=(\d+)\s*$", re.M)
SKY_TEXTURE_PREFIX = "L2_Skies"

# UE2 PolyFlags bits (Fineage.TerrainBsp.L2BspPolyFlags).
_PF_INVISIBLE = 1
_PF_NOT_SOLID = 8
_PF_FAKE_BACKDROP = 128
_PF_PORTAL = 67108864


def split_actors(text: str, path: Path) -> list[tuple[str, str]]:
    """[(actor name, verbatim block)] in file order; refuses anything that is not a brush block."""
    blocks: list[tuple[str, str]] = []
    matches = list(ACTOR_RE.finditer(text))
    for i, m in enumerate(matches):
        start = m.start()
        end = matches[i + 1].start() if i + 1 < len(matches) else len(text)
        block = text[start:end]
        if not block.rstrip("\r\n").endswith("End Actor"):
            raise SystemExit(
                f"ERROR {path}: brush block '{m.group(1)}' does not end with 'End Actor'; the dump is malformed"
            )
        blocks.append((m.group(1), block))
    return blocks


def is_sky_block(block: str) -> bool:
    textures = re.findall(r"^\s+Begin Polygon Texture=(\S+)", block, re.M)
    if not textures:
        raise SystemExit("ERROR brush block with no polygons cannot be classified as sky or world")
    return any(t.lower().startswith(SKY_TEXTURE_PREFIX.lower()) for t in textures)


def csg_oper(block: str) -> str:
    m = re.search(r"^\s+CsgOper=(\S+)$", block, re.M)
    if not m:
        raise SystemExit("ERROR brush block has no CsgOper; the dump is malformed")
    return m.group(1)


def should_render_world_polygon(flags: int, texture: str) -> bool:
    """Match Fineage.TerrainBsp.L2BspPolyFlags.ShouldRenderPolygon (PF_NotSolid renders without collision)."""
    if flags & _PF_INVISIBLE:
        return False
    if flags & _PF_PORTAL:
        return False
    if flags & _PF_FAKE_BACKDROP:
        return False
    tl = texture.lower()
    if "antiportal" in tl or tl.startswith("l2_etc_textures."):
        return False
    return True


def filter_compiled_world_block(block: str) -> str | None:
    """Drop compiled BSP polygons the builder never renders; omit actor if none remain."""
    lines = block.splitlines(keepends=True)
    if not lines:
        return None
    out: list[str] = []
    i = 0
    while i < len(lines):
        line = lines[i]
        pm = POLY_BEGIN_RE.match(line.rstrip("\r\n"))
        if pm:
            indent, texture, flags_s = pm.group(1), pm.group(2), int(pm.group(3))
            poly = [line]
            i += 1
            end_pat = f"{indent}End Polygon"
            while i < len(lines) and lines[i].rstrip("\r\n") != end_pat:
                poly.append(lines[i])
                i += 1
            if i < len(lines):
                poly.append(lines[i])
                i += 1
            if should_render_world_polygon(flags_s, texture):
                out.extend(poly)
            continue
        out.append(line)
        i += 1
    if not re.search(r"Begin Polygon", "".join(out)):
        return None
    return "".join(out)


# The portal world shell: the map is authored as a CSG_Subtract box around the whole UE2 world
# (±327680 on X, the UE2 world limit). UnrealEd compiles it too, so the compiled level model of every
# map carries its faces as ordinary surfaces attributed to that same brush actor. Fineage's carver
# already refuses to carve it (L2BspCsgCarver.IsWorldShellSubtract), but as compiled geometry it would
# become a rendering/collision box around the whole tile. It is identified exactly as the carver does:
# an authored CSG_Subtract whose world X bounds are exactly ±327680.
UE2_WORLD_X_BOUND = 327680.0
DEPREV_RE = re.compile(r"^\s+PrePivot=\(X=(-?[0-9.]+),Y=-?[0-9.]+,Z=-?[0-9.]+\)$", re.M)
VERTEX_RE = re.compile(r"^\s+Vertex\s+([+-][0-9.]+),([+-][0-9.]+),([+-][0-9.]+)\s*$", re.M)
LOCATION_RE = re.compile(r"^\s+Location=\(X=(-?[0-9.]+),Y=-?[0-9.]+,Z=-?[0-9.]+\)$", re.M)


def world_shell_actors(authored: list[tuple[str, str]], path: Path) -> set[str]:
    """Names of authored CSG_Subtract brushes whose world X bounds are exactly the UE2 world limit.

    World X is computed exactly as the builder does it (L2BrushBuilder.Helpers.cs): the brush origin is
    `Location - PrePivot` and the polygons are stored relative to that origin, so a shell authored with
    Location == PrePivot spans the whole bound from local vertices alone.
    """
    shells: set[str] = set()
    for name, block in authored:
        if csg_oper(block) != "CSG_Subtract":
            continue
        loc = LOCATION_RE.search(block)
        pivot = DEPREV_RE.search(block)
        if not loc or not pivot:
            raise SystemExit(f"ERROR {path}: brush block '{name}' has no Location/PrePivot; the dump is malformed")
        x0 = float(loc.group(1)) - float(pivot.group(1))
        xs = [x0 + float(v[0]) for v in VERTEX_RE.findall(block)]
        if not xs:
            raise SystemExit(f"ERROR {path}: brush block '{name}' has no vertices; the dump is malformed")
        if min(xs) == -UE2_WORLD_X_BOUND and max(xs) == UE2_WORLD_X_BOUND:
            shells.add(name)
    return shells



BRUSH_MODEL_RE = re.compile(r"^(\s*)Begin Brush Name=(\S+)\s*$", re.M)
BRUSH_MODEL_REF_RE = re.compile(r"Brush=Model'([^']+)'")


def brush_model_name(block: str) -> str | None:
    m = BRUSH_MODEL_RE.search(block)
    return m.group(2) if m else None


def restore_authored_model_name(block: str, authored_block: str | None) -> str:
    """Compiled dumps name the brush model '<LevelModel>_<Actor>'; the export identity is the authored ModelN."""
    actor_m = ACTOR_RE.search(block)
    actor_label = actor_m.group(1) if actor_m else "<unknown>"
    if authored_block is None:
        raise ValueError(
            f"cannot restore authored model name for compiled brush '{actor_label}': "
            "no matching authored brush block"
        )
    authored_model = brush_model_name(authored_block)
    if authored_model is None:
        raise ValueError(
            f"cannot restore authored model name for brush '{actor_label}': "
            "authored block has no 'Begin Brush Name=...' line"
        )
    compiled_model = brush_model_name(block)
    if compiled_model is None:
        raise ValueError(
            f"cannot restore authored model name for brush '{actor_label}': "
            "compiled block has no 'Begin Brush Name=...' line"
        )
    updated, count = BRUSH_MODEL_RE.subn(
        lambda m: f"{m.group(1)}Begin Brush Name={authored_model}",
        block,
        count=1,
    )
    if count != 1:
        raise ValueError(
            f"failed to replace 'Begin Brush Name=' in compiled brush '{actor_label}'"
        )
    updated = BRUSH_MODEL_REF_RE.sub(lambda _m: f"Brush=Model'{authored_model}'", updated)
    return updated


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("--authored", type=Path, required=True, help="authored brush dump (BrushDump.java)")
    ap.add_argument("--compiled", type=Path, required=True, help="compiled level BSP dump (LevelBspDump.java)")
    ap.add_argument("--out", type=Path, required=True, help="brush dump written for the tile t3d")
    ap.add_argument(
        "--keep-authored-exports",
        action="store_true",
        help=(
            "keep every authored brush export in the output: compiled world brushes keep their authored "
            "'Begin Brush Name=ModelN' (the Model export that owns the brush), and authored brushes that "
            "produced no renderable compiled surface (world-shell subtract, sky-room subtracts, invisible "
            "portal brushes) are appended verbatim. The world-export classifier maps Model exports by that "
            "name and requires every reconstructed brush export to be present in the tile t3d."
        ),
    )
    args = ap.parse_args()

    authored = split_actors(args.authored.read_text(encoding="utf-8"), args.authored)
    compiled = split_actors(args.compiled.read_text(encoding="utf-8"), args.compiled)

    # The compiled model carries the final boundary; every emitted actor must be additive,
    # otherwise the builder would again use it as a carving volume and drop its surfaces.
    for name, block in compiled:
        oper = csg_oper(block)
        if oper != "CSG_Add":
            raise SystemExit(
                f"ERROR {args.compiled}: compiled actor '{name}' has CsgOper={oper}; "
                "a compiled level BSP is a final boundary and must be CSG_Add"
            )

    all_authored_sky_names = {n for n, b in authored if is_sky_block(b)}
    authored_sky = [(n, b) for n, b in authored if is_sky_block(b)]
    omitted_sky_subtract = [n for n, b in authored_sky if csg_oper(b) == "CSG_Subtract"]
    authored_sky = [(n, b) for n, b in authored_sky if csg_oper(b) != "CSG_Subtract"]
    if omitted_sky_subtract:
        print(
            f"{args.authored.name}: omitted authored sky CSG_Subtract shell(s) {omitted_sky_subtract} "
            "(L2BrushBuilder.BuildSkyFromT3d / BuildMerged skip subtract; compiled caps are non-renderable)"
        )
    compiled_sky = [(n, b) for n, b in compiled if is_sky_block(b)]
    authored_world = [(n, b) for n, b in authored if not is_sky_block(b)]
    compiled_world = [(n, b) for n, b in compiled if not is_sky_block(b)]

    partition_overlap = sorted({n for n, _ in compiled_world} & all_authored_sky_names)
    if partition_overlap:
        raise SystemExit(
            f"ERROR partition: actor(s) {partition_overlap} are authored sky and compiled world; "
            "each actor must come from exactly one BSP source"
        )

    # The portal world shell is not world geometry: it is the subtract box around the whole UE2 world,
    # and the original client never renders it as a wall inside the map. It is excluded by the same
    # exact rule the carver uses, from the authored dump, and the compiled copies are dropped with it.
    shells = world_shell_actors(authored, args.authored)
    compiled_world = [
        (n, b) for n, b in compiled_world if n not in shells and n not in all_authored_sky_names
    ]
    shell_polys = sum(len(re.findall(r"Begin Polygon", b)) for n, b in compiled if n in shells)
    if shells:
        print(
            f"{args.authored.name}: world-shell subtract {sorted(shells)} excluded by the UE2 bound rule "
            f"(compiled copies: {shell_polys} polys, not rendered, as in the original client)"
        )

    # Sky geometry is rebuilt from the authored sky section (L2BrushBuilder.Sky). Every authored sky
    # actor name is excluded from compiled_world (subtract shells included), so cap geometry is not
    # duplicated as CSG_Add world brushes.
    compiled_sky_dup = sorted({n for n, _ in compiled_world if n in all_authored_sky_names})
    if compiled_sky_dup:
        raise SystemExit(
            f"ERROR compiled world still lists sky actors {compiled_sky_dup}; "
            "partition must drop every authored sky name from compiled_world"
        )

    # The sky assets come from the authored brushes (that is what L2BrushBuilder.Sky expects), so the
    # compiled copies of those same actors are dropped deliberately. A sky actor the authored dump does
    # not have would lose its sky role, so name it instead of guessing.
    unknown_sky = sorted({n for n, _ in compiled_sky} - all_authored_sky_names)
    if unknown_sky:
        raise SystemExit(
            f"ERROR sky actor(s) {unknown_sky} appear only in the compiled level BSP; "
            "the sky source must come from the authored brushes so L2BrushBuilder.Sky can rebuild it"
        )
    if not authored_sky:
        raise SystemExit(
            f"ERROR {args.authored}: no sky brush (texture prefix '{SKY_TEXTURE_PREFIX}'); "
            "the tile t3d would lose its sky zone"
        )
    filtered_world: list[tuple[str, str]] = []
    dropped_empty = 0
    dropped_polys = 0
    for name, block in compiled_world:
        raw_polys = len(re.findall(r"Begin Polygon", block))
        filtered = filter_compiled_world_block(block)
        if filtered is None:
            dropped_empty += 1
            dropped_polys += raw_polys
            continue
        kept = len(re.findall(r"Begin Polygon", filtered))
        dropped_polys += raw_polys - kept
        filtered_world.append((name, filtered))
    compiled_world = filtered_world
    if dropped_polys:
        print(
            f"{args.compiled.name}: dropped {dropped_polys} non-renderable compiled polygons "
            f"({dropped_empty} actors omitted entirely; matches L2BspPolyFlags.ShouldRenderPolygon)"
        )
    if not compiled_world:
        print(
            f"WARN {args.compiled}: no renderable compiled world geometry after filtering; "
            "output is authored sky additive brushes only (sky-room / backdrop tiles)"
        )
    # An authored brush with no surfaces in the compiled model is normal BSP output, not lost data: a
    # subtract volume fully filled by later additive geometry, or an additive brush enclosed by real
    # geometry, contributes no boundary face and the original client draws none of it either. The names
    # are printed so a human still sees which brushes produced nothing.
    compiled_names = {n for n, _ in compiled}
    absent = [n for n, _ in authored_world if n not in compiled_names and n not in shells]

    if compiled_world and not any(
        not any(t.lower().startswith(SKY_TEXTURE_PREFIX.lower()) for t in re.findall(r"^\s+Begin Polygon Texture=(\S+)", b, re.M))
        for _, b in compiled_world
    ):
        raise SystemExit(
            f"ERROR {args.compiled}: every compiled world actor is sky geometry; nothing to bake"
        )

    # Order: the authored sky rooms first (they are not part of the world CSG chain), then every
    # world actor in the compiled model's own order.
    out: list[str] = [b if b.endswith("\n") else b + "\n" for _, b in authored_sky]
    out.extend(b if b.endswith("\n") else b + "\n" for _, b in compiled_world)
    if args.keep_authored_exports:
        authored_by_name = dict(authored)
        renamed = dict(
            (n, restore_authored_model_name(b, authored_by_name.get(n))) for n, b in compiled_world
        )
        sky_names = {n for n, _ in authored_sky}
        rebuilt: list[str] = [b if b.endswith("\n") else b + "\n" for _, b in authored_sky]
        rebuilt.extend(renamed[n] if renamed[n].endswith("\n") else renamed[n] + "\n" for n, _ in compiled_world)
        emitted = sky_names | {n for n, _ in compiled_world}
        retained = [(n, b) for n, b in authored if n not in emitted]
        rebuilt.extend(b if b.endswith("\n") else b + "\n" for _, b in retained)
        out = rebuilt
        if retained:
            print(
                f"{args.out.name}: retained {len(retained)} authored brush export(s) without renderable compiled "
                f"surface {[n for n, _ in retained]} (world-export identity; not rendered)"
            )
    args.out.write_text("".join(out), encoding="utf-8")

    print(
        f"{args.out.name}: sky actors {len(authored_sky)} (authored verbatim, "
        f"{sum(len(re.findall(r'Begin Polygon', b)) for _, b in authored_sky)} polys), "
        f"world actors {len(compiled_world)} (compiled, "
        f"{sum(len(re.findall(r'Begin Polygon', b)) for _, b in compiled_world)} polys)"
    )
    if absent:
        print(f"{args.out.name}: authored brushes with no compiled surface (fully cut away): {absent}")


if __name__ == "__main__":
    sys.exit(main())
