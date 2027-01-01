#!/usr/bin/env python3
"""Reconcile a tile's Meta t3d static-mesh actors with the official (.unr) dump.

The t3d is the one dump the bake parses, so its actor set has to be the level the
client actually has. `17_25` was not: Phase A carried three `bDeleteMe` actors into
the sidecar, kept two actors whose meshes are not in that map at all
(`Statues_S.statue_MagicGirl_A` at the statue position of `23_24`,
`Giran_Village_S.Giran_Platform01`), renumbered `StaticMeshActor495` to `551`, and
dropped four live `SI_CH_ALL` torch actors (two `speaking1F_S.Cylinder01` posts and
their `FX_E_S.Flameset.Default_Flame01` flames). The deleted three are why the
sidecar said 984 and the t3d said 981 (#2064); the other five were in both files.

This tool owns that class of drift: it compares the tile's t3d actor set with the
official live actors of the committed lossless dump and reports, per actor:

  missing-from-t3d   live in the map, absent from the t3d
  foreign            in the t3d, not an actor of this map (any state)
  deleted-in-dump    in the t3d, but the map marks it bDeleteMe / bPendingDelete
  renamed            the t3d block describes an official actor under another name

`--write` applies the three mechanical repairs (drop a block, insert a block cloned
from a sibling of the same group, rename a block) and never rewrites the actor set's
formatting or the byte values it already shares with the dump: callers that patch
terrain fields keep owning those lines (`rebuild_terrain_layers.py`,
`rebuild_deco_layers.py`, `apply_quad_visibility.py`).

Observational drift this tool reports but does not rewrite: a location off by more
than `MATCH_TOLERANCE_UU` or a yaw off by more than `YAW_TOLERANCE_U`, which on this
tile is the Phase A float->degrees->rotator round-trip (26 actors, max 1.16 uu /
3 rotator units). It is sub-centimetre in world scale, and rewriting it is churn no
reader needs; the counts are printed so the gap stays visible.

  tools/interlude-extract/reconcile_sma_actors.py --check             # report drift
  tools/interlude-extract/reconcile_sma_actors.py --write --tile 17_25
"""
from __future__ import annotations

import argparse
import gzip
import json
import os
import re
import sys
from dataclasses import dataclass

REPO = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
WORLD = os.path.join(REPO, "l2-unity", "docs", "interlude-ref", "world")
MAPS = os.path.join(REPO, "l2-unity", "Assets", "Resources", "Data", "Maps")

sys.path.insert(0, os.path.join(REPO, "scripts", "lib"))

from meta_dump_resolver import MATCH_TOLERANCE_UU, canonical_mesh  # noqa: E402
from sma_collision_flags import (  # noqa: E402
    patch_static_mesh_actor_block,
    resolve_collision_flags_from_dump_properties,
)

# A Phase A yaw round-trips through degrees, which costs up to ~3 rotator units.
YAW_TOLERANCE_U = 4
SCALE3D_TOLERANCE = 1e-4

_ROT = re.compile(r"(Pitch|Yaw|Roll)=(-?\d+)")
_VEC = re.compile(r"([XYZ])=(-?[\d.]+)")
_BLOCK = re.compile(
    r"^(?P<indent>[ \t]*)Begin Actor Class=StaticMeshActor Name=(?P<name>\w+)\r?\n"
    r"(?P<body>.*?)^(?P=indent)End Actor[ \t]*\r?$",
    re.M | re.S,
)


@dataclass(frozen=True)
class OfficialActor:
    name: str
    mesh: str
    x: float
    y: float
    z: float
    yaw: int
    group: str | None
    draw_scale: float
    draw_scale3d: tuple[float, float, float] | None
    unlit: bool


def _prop(properties, name):
    for entry in properties or []:
        if entry.get("name") == name:
            return entry
    return None


def _object_path(imports, index):
    """Dotted path walked through package_index, the way the dump nests packages."""
    chain = []
    cursor = index
    while cursor < 0:
        entry = imports[-cursor - 1]
        chain.append(entry["object_name"])
        parent = entry.get("package_index", 0)
        if parent >= 0:
            break
        cursor = parent
    chain.reverse()
    return ".".join(chain)


# Tile id -> original package, mirroring L2InterludeWorldTileCatalog (C#): a grid tile
# `21_19` is `maps/21_19.unr`; the login lobby `l2_lobby` is `env/Lobby.unr`, the only name
# that differs. No default package and no guess.
TILE_PACKAGES = {"l2_lobby": ("env", "Lobby")}


def dump_candidates(tile: str) -> list[str]:
    sub, package = TILE_PACKAGES.get(tile, ("maps", tile))
    return [os.path.join(WORLD, sub, package + suffix) for suffix in (".unr.json.gz", ".unr.json")]


def load_dump(tile: str) -> dict:
    for path in dump_candidates(tile):
        if not os.path.isfile(path):
            continue
        if path.endswith(".gz"):
            with gzip.open(path, "rt", encoding="utf-8") as handle:
                return json.load(handle)
        with open(path, encoding="utf-8") as handle:
            return json.load(handle)
    raise SystemExit("ERROR no lossless dump for tile %s; looked for %s"
                     % (tile, ", ".join(dump_candidates(tile))))


def _is_deleted(properties) -> bool:
    return any((_prop(properties, flag) or {}).get("value")
               for flag in ("bDeleteMe", "bPendingDelete"))


def official_actors(tile: str) -> dict[str, OfficialActor]:
    """Live StaticMeshActors of the map, keyed by export name."""
    document = load_dump(tile)
    imports = document.get("imports") or []
    live: dict[str, OfficialActor] = {}
    for export in document.get("exports") or []:
        if export.get("class") != "StaticMeshActor":
            continue
        properties = export.get("properties") or []
        if _is_deleted(properties):
            continue
        mesh = _prop(properties, "StaticMesh")
        if not mesh or mesh.get("index", 0) >= 0:
            continue
        location = (_prop(properties, "Location") or {}).get("vector") or {}
        rotator = (_prop(properties, "SwayRotationOrig") or _prop(properties, "Rotation")
                   or {}).get("rotator") or {}
        scale3d = (_prop(properties, "DrawScale3D") or {}).get("vector")
        live[export["name"]] = OfficialActor(
            name=export["name"],
            mesh=_object_path(imports, mesh["index"]),
            x=float(location.get("x", 0.0)),
            y=float(location.get("y", 0.0)),
            z=float(location.get("z", 0.0)),
            yaw=int(rotator.get("yaw", 0)) % 65536,
            group=(_prop(properties, "Group") or {}).get("value"),
            draw_scale=float((_prop(properties, "DrawScale") or {}).get("value") or 1.0),
            draw_scale3d=(float(scale3d["x"]), float(scale3d["y"]), float(scale3d["z"]))
            if scale3d else None,
            unlit=bool((_prop(properties, "bUnlit") or {}).get("value")),
        )
    return live


def official_exports(tile: str) -> dict[str, dict]:
    """The map's live StaticMeshActor exports by name, for the block renderer."""
    document = load_dump(tile)
    return {
        export["name"]: export
        for export in document.get("exports") or []
        if export.get("class") == "StaticMeshActor"
        and not _is_deleted(export.get("properties") or [])
    }


def deleted_actor_names(tile: str) -> set[str]:
    document = load_dump(tile)
    names = set()
    for export in document.get("exports") or []:
        if export.get("class") != "StaticMeshActor":
            continue
        properties = export.get("properties") or []
        if any((_prop(properties, flag) or {}).get("value")
               for flag in ("bDeleteMe", "bPendingDelete")):
            names.add(export["name"])
    return names


def t3d_blocks(text: str) -> list[dict]:
    """Every StaticMeshActor block of a t3d, with the fields classification needs."""
    blocks = []
    for match in _BLOCK.finditer(text):
        body = match.group("body")
        mesh = re.search(r"^[ \t]*StaticMesh=StaticMesh'(.*?)'", body, re.M)
        location = re.search(r"^[ \t]*Location=\((.*?)\)", body, re.M)
        sway = re.search(r"^[ \t]*SwayRotationOrig=\((.*?)\)", body, re.M)
        rotation = re.search(r"^[ \t]*Rotation=\((.*?)\)", body, re.M)
        scale3d = re.search(r"^[ \t]*DrawScale3D=\((.*?)\)", body, re.M)
        vector = dict(_VEC.findall(location.group(1))) if location else {}
        rotator = dict(_ROT.findall((sway or rotation).group(1))) if (sway or rotation) else {}
        s3_map = dict(_VEC.findall(scale3d.group(1))) if scale3d else None
        draw_scale3d = (
            float(s3_map.get("X", 1.0)),
            float(s3_map.get("Y", 1.0)),
            float(s3_map.get("Z", 1.0)),
        ) if s3_map is not None else None
        blocks.append({
            "name": match.group("name"),
            "start": match.start(),
            "end": match.end(),
            "text": match.group(0),
            "indent": match.group("indent"),
            "mesh": mesh.group(1) if mesh else None,
            "x": float(vector.get("X", 0.0)),
            "y": float(vector.get("Y", 0.0)),
            "z": float(vector.get("Z", 0.0)),
            "yaw": int(rotator.get("Yaw", 0)) % 65536,
            "draw_scale3d": draw_scale3d,
        })
    return blocks


def _same_placement(block: dict, actor: OfficialActor) -> bool:
    if canonical_mesh(block["mesh"]) != canonical_mesh(actor.mesh):
        return False
    return max(abs(a - b) for a, b in
               zip((block["x"], block["y"], block["z"]), (actor.x, actor.y, actor.z))) <= MATCH_TOLERANCE_UU


def classify(tile: str) -> dict:
    """Differences between the tile's t3d actor set and the map's live actors."""
    t3d_path = os.path.join(MAPS, tile, "Meta", tile + ".t3d")
    if not os.path.isfile(t3d_path):
        raise SystemExit("ERROR %s has no Meta t3d" % tile)
    text = open(t3d_path, encoding="utf-8", errors="replace").read()
    blocks = t3d_blocks(text)
    live = official_actors(tile)
    deleted = deleted_actor_names(tile)

    by_name = {block["name"]: block for block in blocks}
    missing = [live[name] for name in live if name not in by_name]

    # A block whose name is not a live actor is foreign or deleted, unless it describes a
    # live actor that is absent under its own name: then the name is the only thing wrong.
    unmatched_missing = [actor for actor in missing]
    renamed = []
    foreign = []
    for block in blocks:
        if block["name"] in live:
            continue
        if block["name"] in deleted:
            foreign.append(("deleted-in-dump", block))
            continue
        if not block["mesh"]:
            foreign.append(("no-mesh", block))
            continue
        hit = next((actor for actor in unmatched_missing if _same_placement(block, actor)), None)
        if hit is None:
            foreign.append(("foreign", block))
            continue
        unmatched_missing.remove(hit)
        renamed.append((block, hit))

    # Placement and DrawScale3D drift on the actors both sides describe under the same name.
    drift = []
    scale3d_drift = []
    for block in blocks:
        actor = live.get(block["name"])
        if actor is None or not block["mesh"]:
            continue
        distance = max(abs(a - b) for a, b in
                       zip((block["x"], block["y"], block["z"]), (actor.x, actor.y, actor.z)))
        yaw_delta = abs(block["yaw"] - actor.yaw)
        yaw_delta = min(yaw_delta, 65536 - yaw_delta)
        if distance > MATCH_TOLERANCE_UU or yaw_delta > YAW_TOLERANCE_U:
            drift.append((distance, yaw_delta, block, actor))
        t3d_s3 = block["draw_scale3d"] or (1.0, 1.0, 1.0)
        official_s3 = actor.draw_scale3d or (1.0, 1.0, 1.0)
        if max(abs(a - b) for a, b in zip(t3d_s3, official_s3)) > SCALE3D_TOLERANCE:
            scale3d_drift.append((block, actor))

    return {
        "tile": tile,
        "t3d_path": t3d_path,
        "text": text,
        "blocks": blocks,
        "live": live,
        "exports": official_exports(tile),
        "imports": load_dump(tile).get("imports") or [],
        "missing": unmatched_missing,
        "foreign": foreign,
        "renamed": renamed,
        "scale3d_drift": scale3d_drift,
        "drift": drift,
    }


def _vec(x: float, y: float, z: float) -> str:
    return "(X=%.6f,Y=%.6f,Z=%.6f)" % (x, y, z)


def _rotator(rotator: dict | None) -> str:
    """`Rotation=`/`SwayRotationOrig=` body: only the axes the map actually stores.

    The dump omits a zero axis, so a yaw-only actor writes `(Yaw=120)` and a level
    actor writes no axes at all (`(Yaw=0)`, which is also what the bake parser reads).
    """
    rotator = rotator or {}
    parts = []
    for key, label in (("pitch", "Pitch"), ("yaw", "Yaw"), ("roll", "Roll")):
        value = int(rotator.get(key) or 0)
        if value:
            parts.append("%s=%d" % (label, value))
    return ",".join(parts) if parts else "Yaw=0"


# A t3d actor line this renderer writes from a dump property. Everything else the dump
# carries for the actor (StaticMeshInstance, Touching, ForcedRegionTag, StepSound_*) is
# written by the Phase A extract from the same map, so an inserted block leaves it out
# rather than inventing a reference the map does not hand it.
_FLAG_PROPERTIES = (
    "bDynamicActorFilterState", "bSunAffect", "bUnlit", "bShadowCast", "bStaticLighting",
    "bIgnoredRange", "bUpdateShadow", "bBlockActors", "bBlockPlayers", "bBlockZeroExtentTraces",
    "bBlockNonZeroExtentTraces", "bBlockKarma", "bCollideActors", "bLightChanged",
    "bAcceptsProjectors", "bDynamicSunlight", "bSelected", "bDeleteMe", "bPendingDelete",
)
_VECTOR_PROPERTIES = ("Location", "ColLocation", "DrawScale3D", "PrePivot")


def _dump_line(property_entry: dict, imports: list) -> str | None:
    """The t3d line for one dump property, or None when the actor set writer omits it.

    Mirrors the value templates the tile's own blocks use (verified against every block
    of `17_25`: mesh, Location, ColLocation, Rotation, SwayRotationOrig, DrawScale,
    DrawScale3D, Group, Tag, Level, PhysicsVolume, Region, TexModifyInfo, flags).
    """
    name = property_entry.get("name")
    if name == "StaticMesh":
        return "StaticMesh=StaticMesh'%s'" % _object_path(imports, property_entry["index"])
    if name in _VECTOR_PROPERTIES:
        return "%s=%s" % (name, _vec(**property_entry["vector"]))
    if name in ("Rotation", "SwayRotationOrig"):
        return "%s=(%s)" % (name, _rotator(property_entry.get("rotator")))
    if name in _FLAG_PROPERTIES:
        return "%s=%s" % (name, "True" if property_entry.get("value") else "False")
    if name == "DrawScale":
        return "DrawScale=%.6f" % float(property_entry["value"])
    if name in ("Level", "PhysicsVolume"):
        return "%s=%s'myLevel.%s'" % (
            name, "LevelInfo" if name == "Level" else "PhysicsVolume",
            property_entry["ref"].split(":")[-1])
    if name == "Region":
        fields = {entry["name"]: entry for entry in property_entry["subproperties"][0]}
        return "Region=(Zone=ZoneInfo'myLevel.%s',iLeaf=%d,ZoneNumber=%d)" % (
            fields["Zone"]["ref"].split(":")[-1], int(fields["iLeaf"]["value"]),
            int(fields["ZoneNumber"]["value"]))
    if name == "Tag":
        return 'Tag="%s"' % property_entry["value"]
    if name == "Group":
        return 'Group="%s"' % property_entry["value"]
    if name == "TexModifyInfo":
        return "TexModifyInfo=(Color=(B=255,G=255,R=255,A=255),AlphaOp=1,ColorOp=1)"
    return None


def _region_of(properties) -> tuple[str, int, int] | None:
    """(Zone, iLeaf, ZoneNumber) of a dump export's PointRegion."""
    region = _prop(properties, "Region")
    if not region or not region.get("subproperties"):
        return None
    fields = {entry["name"]: entry for entry in region["subproperties"][0]}
    try:
        return (fields["Zone"]["ref"].split(":")[-1],
                int(fields["iLeaf"]["value"]),
                int(fields["ZoneNumber"]["value"]))
    except (KeyError, TypeError, ValueError):
        return None


_REGION_LINE = re.compile(r"^[ \t]*Region=\((.*?)\)[ \t]*$", re.M)


def _t3d_region(report: dict, block: dict) -> str | None:
    match = _REGION_LINE.search(block["text"])
    return match.group(1) if match else None


def _translated_region(report: dict, actor: OfficialActor) -> str:
    """The `Region=` body this tile writes for the map cell the dump places the actor in.

    `17_25`'s t3d numbers its PointRegion leaves with the extractor's own zone walk, which
    is not the dump's `iLeaf` (every one of the 978 shared actors differs), so transcribing
    the dump's triple would put the inserted actor in a different zone cell than the rest of
    its group. The tile's own blocks are the translation: the same dump cell that 22
    `SI_CH_ALL` actors carry is the one cell the file writes for them. An ambiguous cell
    (the file writes two different regions for one dump cell) is refused rather than
    guessed, and a cell no committed actor shares keeps the dump's value and says so.
    """
    target = _region_of(report["exports"][actor.name].get("properties") or [])
    if target is None:
        raise SystemExit(
            "ERROR %s actor %s has no PointRegion in the dump; refusing to invent a Region"
            % (report["tile"], actor.name))

    seen: dict[str, list[str]] = {}
    for block in report["blocks"]:
        export = report["exports"].get(block["name"])
        if export is None or _region_of(export.get("properties") or []) != target:
            continue
        written = _t3d_region(report, block)
        if written is not None:
            seen.setdefault(written, []).append(block["name"])

    if len(seen) > 1:
        detail = "; ".join(
            "%s <- %d actor(s) e.g. %s" % (written, len(names), names[0])
            for written, names in sorted(seen.items()))
        raise SystemExit(
            "ERROR %s writes more than one Region for dump cell %s: %s. The tile has no "
            "single translation for it, so the inserted actor's Region cannot be derived."
            % (report["tile"], target, detail))

    if seen:
        written, names = next(iter(seen.items()))
        print("%s: %s takes Region=(%s) from %d actor(s) the dump places in %s"
              % (report["tile"], actor.name, written, len(names),
                 "ZoneInfo'%s',iLeaf=%d,ZoneNumber=%d" % target))
        return written

    print("%s: WARN %s is in dump cell %s, which no committed actor shares; its Region is "
          "written as the dump stores it" % (report["tile"], actor.name, target),
          file=sys.stderr)
    return "Zone=ZoneInfo'myLevel.%s',iLeaf=%d,ZoneNumber=%d" % target


def render_inserted_block(report: dict, actor: OfficialActor) -> str:
    """A block for an actor the t3d is missing, every line read from the official dump.

    The dump is the map the client has, so the block is a transcription of that map's
    own actor: the same mesh, location, rotator, scale, group and flags the map stores,
    in the map's own property order. Two things are not transcribed verbatim:

    * `Region` goes through :func:`_translated_region`, because the tile's leaf numbering
      comes from the extractor and not from the dump;
    * a shared reference the map gives this actor (`StaticMeshInstance`, `Touching`,
      `ForcedRegionTag`, `StepSound_*`) is left to the Phase A extract that owns it, so
      an insert never borrows another actor's instance or touching set.
    """
    export = report["exports"][actor.name]
    indent = report["blocks"][0]["indent"]
    region = _translated_region(report, actor)
    lines = [indent + "Begin Actor Class=StaticMeshActor Name=" + actor.name]
    for property_entry in export.get("properties") or []:
        if property_entry.get("name") == "Region":
            lines.append(indent + "    Region=(" + region + ")")
            continue
        line = _dump_line(property_entry, report["imports"])
        if line is not None:
            lines.append(indent + "    " + line)
    lines.append(indent + "End Actor")
    block = "\n".join(lines)
    flags = resolve_collision_flags_from_dump_properties(export.get("properties"))
    block, _ = patch_static_mesh_actor_block(block, flags)
    return block


def apply(tile: str, report: dict) -> str:
    """The t3d text with the actor set reconciled; placement drift is left alone."""
    text = report["text"]
    edits = []

    for reason, block in report["foreign"]:
        start, end = block["start"], block["end"]
        # Swallow the line break that follows the block so no blank line is left behind.
        if text[end:end + 2] == "\r\n":
            end += 2
        elif text[end:end + 1] == "\n":
            end += 1
        edits.append((start, end, ""))

    for block, actor in report["renamed"]:
        renamed = re.sub(r"(Begin Actor Class=StaticMeshActor Name=)\w+",
                         lambda match: match.group(1) + actor.name, block["text"], count=1)
        edits.append((block["start"], block["end"], renamed))

    for block, actor in report["scale3d_drift"]:
        eol = "\r\n" if "\r\n" in block["text"] else "\n"
        official_s3 = actor.draw_scale3d or (1.0, 1.0, 1.0)
        non_identity = any(abs(v - 1.0) > SCALE3D_TOLERANCE for v in official_s3)
        line_re = re.compile(r"^[ \t]*DrawScale3D=\(.*?\)[ \t]*\r?\n?", re.M)
        if non_identity:
            new_line = "%s    DrawScale3D=%s" % (block["indent"], _vec(*official_s3))
            if line_re.search(block["text"]):
                updated = line_re.sub(new_line + eol, block["text"], count=1)
            else:
                updated = re.sub(
                    r"(^[ \t]*End Actor[ \t]*\r?$)",
                    lambda m: new_line + eol + m.group(1),
                    block["text"],
                    count=1,
                    flags=re.M,
                )
        else:
            updated = line_re.sub("", block["text"], count=1)
        edits.append((block["start"], block["end"], updated))

    # A tile with no StaticMeshActor block at all has no block to anchor on: appending after
    # the last one keeps the map's own actor run together instead of splitting a sibling.
    anchor = report["blocks"][-1]["end"] if report["blocks"] else None
    if anchor is None:
        raise SystemExit("ERROR %s has no StaticMeshActor block to insert next to" % tile)
    inserts = [(anchor, anchor, "\n" + render_inserted_block(report, actor))
               for actor in report["missing"]]

    for start, end, replacement in sorted(edits + inserts, key=lambda item: item[0], reverse=True):
        text = text[:start] + replacement + text[end:]
    return text


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__,
                                     formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--tile", action="append", help="tile id (default: every committed tile)")
    parser.add_argument("--write", action="store_true", help="repair the t3d actor set")
    parser.add_argument("--check", action="store_true", help="fail when a tile needs repair")
    args = parser.parse_args()

    tiles = args.tile or sorted(
        name for name in os.listdir(MAPS)
        if name != "Meta" and os.path.isdir(os.path.join(MAPS, name))
    )

    failed = False
    for tile in tiles:
        try:
            report = classify(tile)
        except SystemExit as error:
            print(str(error), file=sys.stderr)
            failed = True
            continue

        problems = (len(report["missing"]) + len(report["foreign"])
                    + len(report["renamed"]) + len(report["scale3d_drift"]))
        if not problems and not report["drift"]:
            continue

        if problems:
            failed = True
            print("%s: %d missing, %d foreign, %d renamed, %d scale3d-drift"
                  % (tile, len(report["missing"]), len(report["foreign"]),
                     len(report["renamed"]), len(report["scale3d_drift"])))
            for actor in report["missing"]:
                print("  missing-from-t3d %s: %s @(%s,%s,%s)" % (actor.name, actor.mesh, actor.x, actor.y, actor.z))
            for reason, block in report["foreign"]:
                print("  %s %s: %s" % (reason, block["name"], block["mesh"]))
            for block, actor in report["renamed"]:
                print("  renamed %s -> %s: %s" % (block["name"], actor.name, actor.mesh))
            for block, actor in report["scale3d_drift"]:
                print("  scale3d-drift %s: t3d=%s official=%s (%s)"
                      % (block["name"], block["draw_scale3d"], actor.draw_scale3d, actor.mesh))

        if report["drift"]:
            worst = max(report["drift"], key=lambda item: item[0])
            print("%s: %d actor(s) drift beyond tolerance (worst %.4f uu / %d rotator units on %s); "
                  "reported, not rewritten (Phase A round-trip)"
                  % (tile, len(report["drift"]), worst[0], worst[1], worst[2]["name"]))

        if args.write and problems:
            repaired = apply(tile, report)
            with open(report["t3d_path"], "w", encoding="utf-8", newline="") as handle:
                handle.write(repaired)
            print("%s: wrote %s" % (tile, report["t3d_path"]))
            failed = False

    if failed and not args.write:
        print("\nreconcile_sma_actors: run --write for the tiles above", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
