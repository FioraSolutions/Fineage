"""The one answer to "which Meta placement dump does this tile carry".

A tile describes its static mesh actors in ``Data/Maps/<tile>/Meta/<tile>.t3d``, the
full level dump the shared bake parses (``L2T3DInfoParser``, brushes, the TerrainInfo
actor). That is the only placement dump: this module is the one place a tool may build
its path, and every consumer (the editor bake, ``world-export-report``, the sway TSV,
the material binder, ``L2TileFaceAudit``) asks it here.

Until #2064 three tiles (``16_24``, ``16_25``, ``17_25``) also carried the Phase A
``StaticMeshActor.json`` sidecar (tile-relative positions, no DrawScale3D, an
``eulerAngles`` field the client never bound). Different tools read different files, so
the sway index and the world-export report described a level nobody placed: ``17_25``
was 984 JSON rows against 981 t3d actors, and the four missing actors were the two
``SI_CH_ALL`` torch posts and their flames.

Both dumps are gone in favour of the t3d. A tile that still carries a sidecar raises
:class:`MetaDumpConflict` naming the tile, both paths and the actor diff, so a second
read path cannot silently come back (#2064). Nothing prefers one file over the other:
a stray sidecar is broken data, not a fallback.

Mirrors ``l2-unity/Assets/Scripts/Fineage.Domain/World/L2MetaDumpResolver.cs``;
the two must agree (``scripts/test_meta_dump_resolver.py`` pins this side and the
shared rules, ``tools/client-domain.Tests`` the C# side).
"""

from __future__ import annotations

import json
import os
import re
from dataclasses import dataclass, field
from typing import Iterator, Sequence

from sma_render_flags import parse_t3d_bool_value

REPO_ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
MAPS_ROOT = os.path.join(REPO_ROOT, "l2-unity", "Assets", "Resources", "Data", "Maps")
MESH_SWAY_TABLE = os.path.join(
    REPO_ROOT, "l2-unity", "Assets", "StreamingAssets", "Data", "Meta", "World", "ue2-staticmesh-sway.tsv"
)

T3D_SUFFIX = ".t3d"
LEGACY_JSON = "StaticMeshActor.json"

# Two exports of one UWorld round differently (text floats print ~1e-4 relative)
# and the sidecar stores positions at 0.1 uu, so "same actor" is one world unit,
# not exact equality.
MATCH_TOLERANCE_UU = 1.0

# UE rotators are ints with 65536 per full turn, and exporters disagree on the
# sign/wrap of that representation; only yaw is compared, reduced to one turn.
ROTATOR_UNITS = 65536

# A rotator that round-tripped through degrees (Phase A wrote `yaw` in degrees)
# is the same pose within ~3 units; beyond this the actor faces another way.
YAW_TOLERANCE_UNITS = 4

_T3D_ACTOR = "Begin Actor Class=StaticMeshActor Name="
_ROT = re.compile(r"(Pitch|Yaw|Roll)=(-?\d+)")
_VEC = re.compile(r"([XYZ])=(-?[\d.]+)")
_SKIN = re.compile(
    r"^Skins\((\d+)\)\s*=\s*(?:Material|Texture|Shader)'([^']+)'$",
    re.IGNORECASE,
)


class MetaDumpConflict(RuntimeError):
    """A tile carries two placement dumps that do not describe the same actors."""


@dataclass(frozen=True)
class Actor:
    """One static mesh actor as a placement dump writes it."""

    name: str
    # Mesh reference exactly as the dump writes it (``Pkg.Mesh`` or ``Pkg.Group.Mesh``).
    mesh_ref: str
    x: float
    y: float
    z: float
    # Rotation= / SwayRotationOrig= as written; (0, 0, 0) when the dump omits both.
    rotation: tuple[int, int, int] = (0, 0, 0)
    sway_rotation: tuple[int, int, int] | None = None
    has_rotation: bool = False
    has_sway_rotation: bool = False
    # Yaw in UE rotator units after #2095 bake-field selection (set when parsing a t3d).
    resolved_yaw: int | None = None
    # Actor Skins(i)= overrides from the map t3d (sparse slot index → UE material path).
    skin_overrides: tuple[tuple[int, str], ...] = ()
    # UE2 display / Lineage LOD (#1688). Omitted t3d lines use sma_render_flags.CLASS_DEFAULTS.
    b_unlit: bool | None = None
    b_shadow_cast: bool | None = None
    b_static_lighting: bool | None = None
    b_ignored_range: bool | None = None
    l2_lod_view_duration: float | None = None
    l2_current_lod: int | None = None
    range_for_ignored_range: float | None = None
    # References baked StaticMeshInstance vertex/sun data when the map authored it (#1688).
    has_static_mesh_instance: bool = False

    @property
    def mesh(self) -> str:
        """Canonical ``package.mesh``, lowercased: the package folder plus the leaf."""
        return canonical_mesh(self.mesh_ref)

    def bake_pose(self, mesh_sways: dict[str, bool]) -> tuple[int, int, int]:
        """Bake rotator in UE units: bSwayObject ? SwayRotationOrig : Rotation (#2095)."""
        return resolve_bake_rotator(
            mesh_sways.get(self.mesh_ref.lower(), False),
            self.rotation,
            self.sway_rotation,
            self.has_rotation,
            self.has_sway_rotation,
        )

    def bake_yaw(self, mesh_sways: dict[str, bool]) -> int:
        return self.bake_pose(mesh_sways)[1] % ROTATOR_UNITS

    @property
    def yaw(self) -> int:
        if self.resolved_yaw is not None:
            return self.resolved_yaw % ROTATOR_UNITS
        return self.bake_yaw(load_mesh_sway_flags())

    @property
    def placement(self) -> str:
        return "%s @(%s,%s,%s) yaw=%d" % (
            self.mesh, _f(self.x), _f(self.y), _f(self.z), self.yaw)


@dataclass
class MetaDump:
    """The resolved dump of one tile."""

    tile: str
    meta_dir: str
    t3d_path: str | None
    # Always None: the retired sidecar is refused, kept in the dataclass so a caller that
    # still asks "which file is the legacy copy" gets a documented answer instead of a path.
    json_path: str | None
    # "t3d" or "none" -- the t3d is the only placement dump a tile may carry.
    source: str
    # The one file every consumer parses: the tile's t3d, or None when it has none.
    dump_path: str | None
    actors: list[Actor] = field(default_factory=list)

    @property
    def has_actors(self) -> bool:
        return self.source != "none"

    def meta_path(self, name: str) -> str:
        return os.path.join(self.meta_dir, name)

    def mesh_packages(self) -> set[str]:
        """Packages the tile's actors reference, for a tile-scoped material bind."""
        packages: set[str] = set()
        for actor in self.actors:
            package = actor.mesh.split(".", 1)[0]
            if package:
                packages.add(package)
        return packages


def canonical_mesh(reference: str | None) -> str:
    """``Pkg[.Group].Mesh`` -> ``pkg.mesh`` (lowercase). Empty for an empty reference."""
    if not reference:
        return ""
    parts = reference.split(".")
    return (parts[0] + "." + parts[-1]).strip().lower()


def _f(value: float) -> str:
    return ("%.3f" % value).rstrip("0").rstrip(".")


def _rot(line: str) -> tuple[int, int, int]:
    values = dict(_ROT.findall(line))
    return (int(values.get("Pitch", 0)), int(values.get("Yaw", 0)), int(values.get("Roll", 0)))


def load_mesh_sway_flags(path: str = MESH_SWAY_TABLE) -> dict[str, bool]:
    """Lowercased ``package.mesh`` → ``bSwayObject`` from ``ue2-staticmesh-sway.tsv``."""
    import importlib.util

    spec = importlib.util.spec_from_file_location(
        "staticmesh_sway_actors",
        os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "staticmesh_sway_actors.py"),
    )
    module = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    spec.loader.exec_module(module)
    table = module.load_mesh_table(path)
    return {key: row[2] for key, row in table.items()}


def resolve_bake_rotator(
    mesh_sways: bool,
    rotation: tuple[int, int, int],
    sway_rotation: tuple[int, int, int] | None,
    has_rotation: bool,
    has_sway_rotation: bool,
) -> tuple[int, int, int]:
    """``bSwayObject ? SwayRotationOrig : Rotation`` with legacy single-field fallback (#2095)."""
    sway = sway_rotation or (0, 0, 0)
    if mesh_sways:
        if has_sway_rotation:
            return sway
        if has_rotation:
            return rotation
    else:
        if has_rotation:
            return rotation
        if has_sway_rotation:
            return sway
    return rotation


def parse_t3d_actors(path: str, mesh_sways: dict[str, bool] | None = None) -> list[Actor]:
    """Static mesh actors of a full level dump, in file order."""
    if mesh_sways is None:
        mesh_sways = load_mesh_sway_flags()
    actors: list[Actor] = []
    with open(path, encoding="utf-8", errors="replace") as handle:
        lines = [line.strip() for line in handle]

    index = 0
    while index < len(lines):
        line = lines[index]
        if not line.startswith(_T3D_ACTOR):
            index += 1
            continue

        name = line[len(_T3D_ACTOR):].strip()
        mesh: str | None = None
        location = (0.0, 0.0, 0.0)
        rotation = (0, 0, 0)
        sway: tuple[int, int, int] | None = None
        has_rotation = False
        has_sway_rotation = False
        skins: dict[int, str] = {}
        b_unlit = None
        b_shadow_cast = None
        b_static_lighting = None
        b_ignored_range = None
        l2_lod_view_duration = None
        l2_current_lod = None
        range_for_ignored_range = None
        has_static_mesh_instance = False
        index += 1
        while index < len(lines) and "End Actor" not in lines[index]:
            entry = lines[index]
            if entry.startswith("StaticMesh=StaticMesh'") and entry.endswith("'"):
                mesh = entry[len("StaticMesh=StaticMesh'"):-1]
            elif entry == "StaticMesh=None":
                mesh = None
            elif entry.startswith("SwayRotationOrig="):
                sway = _rot(entry)
                has_sway_rotation = True
            elif entry.startswith("Rotation="):
                rotation = _rot(entry)
                has_rotation = True
            elif entry.startswith("Location="):
                vector = dict(_VEC.findall(entry))
                location = tuple(float(vector.get(axis, 0)) for axis in "XYZ")  # type: ignore[assignment]
            elif entry.startswith("bUnlit="):
                b_unlit = parse_t3d_bool_value(entry.split("=", 1)[1])
            elif entry.startswith("bShadowCast="):
                b_shadow_cast = parse_t3d_bool_value(entry.split("=", 1)[1])
            elif entry.startswith("bStaticLighting="):
                b_static_lighting = parse_t3d_bool_value(entry.split("=", 1)[1])
            elif entry.startswith("bIgnoredRange="):
                b_ignored_range = parse_t3d_bool_value(entry.split("=", 1)[1])
            elif entry.startswith("L2LodViewDuration="):
                l2_lod_view_duration = float(entry.split("=", 1)[1])
            elif entry.startswith("L2CurrentLod="):
                l2_current_lod = int(float(entry.split("=", 1)[1]))
            elif entry.startswith("RangeForIgnoredRange="):
                range_for_ignored_range = float(entry.split("=", 1)[1])
            elif entry.startswith("StaticMeshInstance=") and entry != "StaticMeshInstance=None":
                has_static_mesh_instance = True
            else:
                skin_match = _SKIN.match(entry)
                if skin_match:
                    skins[int(skin_match.group(1))] = skin_match.group(2)
            index += 1

        if mesh:
            skin_tuple = tuple(sorted(skins.items()))
            bake = resolve_bake_rotator(
                mesh_sways.get(mesh.lower(), False),
                rotation,
                sway,
                has_rotation,
                has_sway_rotation,
            )
            actors.append(
                Actor(
                    name,
                    mesh,
                    location[0],
                    location[1],
                    location[2],
                    rotation,
                    sway,
                    has_rotation,
                    has_sway_rotation,
                    bake[1],
                    skin_tuple,
                    b_unlit,
                    b_shadow_cast,
                    b_static_lighting,
                    b_ignored_range,
                    l2_lod_view_duration,
                    l2_current_lod,
                    range_for_ignored_range,
                    has_static_mesh_instance,
                )
            )
        index += 1

    return actors


_SMA_BLOCK = re.compile(
    r"^(?P<indent>[ \t]*)" + re.escape(_T3D_ACTOR) + r"(?P<name>\w+)\r?\n"
    r"(?P<body>.*?)^(?P=indent)End Actor[ \t]*\r?$",
    re.M | re.S,
)


def static_mesh_actor_header(name: str) -> str:
    """One ``Begin Actor Class=StaticMeshActor`` line (shared t3d block prefix)."""
    return _T3D_ACTOR + name


def patch_static_mesh_actor_block(block_text: str, flags: dict[str, bool]) -> tuple[str, int]:
    """Ensure a single StaticMeshActor block carries all five collision lines (#2815)."""
    from sma_collision_flags import REQUIRED_T3D_FLAGS, default_collision_flags

    match = _SMA_BLOCK.match(block_text)
    if not match:
        return block_text, 0

    defaults = default_collision_flags()
    indent = match.group("indent")
    prop_indent = indent + "    "
    body = match.group("body")
    insertions: list[str] = []
    patched = 0

    for flag in REQUIRED_T3D_FLAGS:
        value = "True" if flags.get(flag, defaults[flag]) else "False"
        line_re = re.compile(r"^[ \t]*" + re.escape(flag) + r"=(True|False)[ \t]*\r?$", re.M)
        desired = prop_indent + flag + "=" + value
        if line_re.search(body):
            body, _ = line_re.subn(desired, body, count=1)
            continue
        insertions.append(desired)
        patched += 1

    if not insertions:
        return block_text, 0

    new_body = body.rstrip("\r\n") + "\n" + "\n".join(insertions) + "\n"
    name = match.group("name")
    return (
        indent + static_mesh_actor_header(name) + "\n"
        + new_body
        + indent + "End Actor",
        patched,
    )


def patch_t3d_static_mesh_collision(
    text: str,
    flags_by_name: dict[str, dict[str, bool]],
) -> tuple[str, int]:
    """Patch every StaticMeshActor in a t3d; unknown actors use class defaults (#2815)."""
    from sma_collision_flags import default_collision_flags

    total = 0
    out_parts: list[str] = []
    last_end = 0
    for match in _SMA_BLOCK.finditer(text):
        out_parts.append(text[last_end : match.start()])
        name = match.group("name")
        flags = flags_by_name.get(name) or default_collision_flags()
        patched_block, count = patch_static_mesh_actor_block(match.group(0), flags)
        total += count
        out_parts.append(patched_block)
        last_end = match.end()
    out_parts.append(text[last_end:])
    return "".join(out_parts), total


def count_missing_collision_flags(text: str) -> list[tuple[str, list[str]]]:
    """Return [(actorName, [missingFlag, ...]), ...] for guard --check (#2815)."""
    from sma_collision_flags import REQUIRED_T3D_FLAGS

    missing: list[tuple[str, list[str]]] = []
    for match in _SMA_BLOCK.finditer(text):
        body = match.group("body")
        absent = [
            flag
            for flag in REQUIRED_T3D_FLAGS
            if not re.compile(r"^[ \t]*" + re.escape(flag) + r"=(True|False)[ \t]*\r?$", re.M).search(
                body
            )
        ]
        if absent:
            missing.append((match.group("name"), absent))
    return missing


def parse_json_actors(path: str) -> list[Actor]:
    """Static mesh actors of the retired sidecar, only to report one that came back.

    Nothing reads a sidecar as a bake input any more (see :func:`resolve_from_meta_dir`);
    this parser exists so a lingering file is compared against the t3d and named in the
    conflict message instead of being silently ignored.
    """
    with open(path, encoding="utf-8") as handle:
        document = json.load(handle)

    origin = (float(document.get("x", 0.0)), float(document.get("y", 0.0)),
              float(document.get("z", 0.0)))
    actors: list[Actor] = []
    for index, entry in enumerate(document.get("staticMeshes") or []):
        reference = entry.get("staticMesh")
        if not reference:
            continue
        actors.append(
            Actor(
                entry.get("name") or "json#%d" % index,
                reference,
                float(entry.get("x", 0.0)) + origin[0],
                float(entry.get("y", 0.0)) + origin[1],
                float(entry.get("z", 0.0)) + origin[2],
                (int(entry.get("pitch", 0)), int(entry.get("yaw", 0)), int(entry.get("roll", 0))),
            )
        )
    return actors


def yaw_close(left: int, right: int) -> bool:
    """Two yaw values within :data:`YAW_TOLERANCE_UNITS` of one turn."""
    delta = abs(left % ROTATOR_UNITS - right % ROTATOR_UNITS)
    return min(delta, ROTATOR_UNITS - delta) <= YAW_TOLERANCE_UNITS


def same_placement(left: Actor, right: Actor) -> bool:
    """Same mesh, location within tolerance, and the same yaw.

    Only yaw is compared: the bake poses an actor with ``SwayRotationOrig`` when
    its mesh has ``bSwayObject`` and ``Rotation`` otherwise (#2095), so two dumps
    agree when their poses agree. Pitch and roll are not compared for the same
    reason a rotator may have round-tripped through degrees.
    """
    if left.mesh.lower() != right.mesh.lower():
        return False
    if max(abs(a - b) for a, b in zip((left.x, left.y, left.z), (right.x, right.y, right.z))) > MATCH_TOLERANCE_UU:
        return False
    return yaw_close(left.yaw, right.yaw)


def describe_actor_diff(left: Sequence[Actor], right: Sequence[Actor]) -> str | None:
    """The actor diff between two dumps, or None when they describe the same placements."""
    used = [False] * len(right)
    unmatched_left: list[Actor] = []
    for actor in left:
        for position, other in enumerate(right):
            if used[position] or not same_placement(actor, other):
                continue
            used[position] = True
            break
        else:
            unmatched_left.append(actor)

    unmatched_right = [actor for position, actor in enumerate(right) if not used[position]]
    if not unmatched_left and not unmatched_right:
        return None

    lines = [
        "%d vs %d actor(s): %d only on the left, %d only on the right"
        % (len(left), len(right), len(unmatched_left), len(unmatched_right))
    ]
    lines += ["  left-only  %s: %s" % (actor.name, actor.placement) for actor in unmatched_left]
    lines += ["  right-only %s: %s" % (actor.name, actor.placement) for actor in unmatched_right]
    return "\n".join(lines)


def resolve_from_meta_dir(meta_dir: str, tile: str) -> MetaDump:
    """Resolve a tile's dump from its ``.../Data/Maps/<tile>/Meta`` folder.

    Raises :class:`MetaDumpConflict` when the retired ``StaticMeshActor.json`` sidecar is
    still committed: that is the second read path #2064 removed, and it must not come back
    quietly next to the t3d.
    """
    if not meta_dir:
        raise ValueError("Meta folder is empty")
    if not tile:
        raise ValueError("tile id is empty")

    meta_dir = os.path.abspath(meta_dir)
    t3d_path = os.path.join(meta_dir, tile + T3D_SUFFIX)
    json_path = os.path.join(meta_dir, LEGACY_JSON)
    has_t3d = os.path.isfile(t3d_path)
    has_json = os.path.isfile(json_path)

    if has_json:
        from_json = parse_json_actors(json_path)
        if has_t3d:
            diff = describe_actor_diff(parse_t3d_actors(t3d_path), from_json)
            detail = ("actor diff (t3d vs json): " + diff) if diff else (
                "the sidecar describes the same actors as the t3d, so it is a redundant "
                "second read path")
        else:
            detail = ("the sidecar has %d actor(s) but the tile has no t3d, so the bake "
                      "input is missing" % len(from_json))
        raise MetaDumpConflict(
            "tile '%s' still carries the retired Meta placement sidecar. A tile keeps one "
            "dump: the t3d the bake parses. Delete the JSON and regenerate the reports:\n"
            "  t3d : %s\n  json: %s\n%s"
            % (tile, t3d_path if has_t3d else "(missing)", json_path, detail))

    if has_t3d:
        return MetaDump(tile, meta_dir, t3d_path, None, "t3d", t3d_path,
                        parse_t3d_actors(t3d_path))

    return MetaDump(tile, meta_dir, None, None, "none", None, [])


def require_t3d_path(dump: MetaDump) -> str:
    """The tile's t3d path, or an error naming the tile and the path it expected.

    Mirrors ``L2MetaDumpResolver.RequireT3dPath`` (C#): a baked tile always has its dump, so
    "no file" is a missing bake input, never an empty level.
    """
    if dump.t3d_path is None:
        raise FileNotFoundError(
            "tile '%s' has no Meta placement dump at '%s'. Every baked tile keeps its actors "
            "in Meta/<tile>.t3d (#2064)."
            % (dump.tile, os.path.join(dump.meta_dir, dump.tile + T3D_SUFFIX)))
    return dump.t3d_path


def resolve(tile: str, maps_root: str = MAPS_ROOT) -> MetaDump:
    """Resolve a tile's dump from the committed Maps folder."""
    return resolve_from_meta_dir(os.path.join(maps_root, tile, "Meta"), tile)


def committed_tiles(maps_root: str = MAPS_ROOT) -> list[str]:
    """Tile folders under ``Data/Maps`` (the container folder ``Meta`` is not a tile)."""
    if not os.path.isdir(maps_root):
        return []
    return sorted(
        name for name in os.listdir(maps_root)
        if name != "Meta" and os.path.isdir(os.path.join(maps_root, name))
    )


def resolve_all(maps_root: str = MAPS_ROOT) -> Iterator[MetaDump]:
    """Every committed tile's resolved dump; a divergent tile raises, never skips."""
    for tile in committed_tiles(maps_root):
        yield resolve(tile, maps_root)


# --------------------------------------------------------------------------- StaticMeshActor collision flags (#2815)
REQUIRED_T3D_COLLISION_FLAGS: tuple[str, ...] = (
    "bCollideActors",
    "bBlockActors",
    "bBlockPlayers",
    "bBlockZeroExtentTraces",
    "bBlockNonZeroExtentTraces",
)

_SMA_COLLISION_DEFAULTS: dict[str, bool] = {name: True for name in REQUIRED_T3D_COLLISION_FLAGS}

_SMA_BLOCK = re.compile(
    r"^(?P<indent>[ \t]*)Begin Actor Class=StaticMeshActor Name=(?P<name>\w+)\r?\n"
    r"(?P<body>.*?)^(?P=indent)End Actor[ \t]*\r?$",
    re.M | re.S,
)


def _collision_flag_line_re(flag: str) -> re.Pattern[str]:
    return re.compile(r"^[ \t]*" + re.escape(flag) + r"=(True|False)[ \t]*\r?$", re.M)


def _patch_static_mesh_actor_collision_block(block_text: str, flags: dict[str, bool]) -> tuple[str, int]:
    match = re.match(
        r"^(?P<indent>[ \t]*)Begin Actor Class=StaticMeshActor Name=(?P<name>\w+)\r?\n(?P<body>.*?)"
        r"^(?P=indent)End Actor[ \t]*\r?$",
        block_text,
        re.M | re.S,
    )
    if not match:
        return block_text, 0

    indent = match.group("indent")
    prop_indent = indent + "    "
    body = match.group("body")
    insertions: list[str] = []
    patched = 0

    for flag in REQUIRED_T3D_COLLISION_FLAGS:
        value = "True" if flags.get(flag, _SMA_COLLISION_DEFAULTS[flag]) else "False"
        line_re = _collision_flag_line_re(flag)
        desired = prop_indent + flag + "=" + value
        if line_re.search(body):
            body, _ = line_re.subn(desired, body, count=1)
            continue
        insertions.append(desired)
        patched += 1

    if not insertions:
        return block_text, 0

    new_body = body.rstrip("\r\n") + "\n" + "\n".join(insertions) + "\n"
    return (
        indent + "Begin Actor Class=StaticMeshActor Name=" + match.group("name") + "\n"
        + new_body
        + indent + "End Actor",
        patched,
    )


def patch_t3d_static_mesh_collision(
    text: str,
    flags_by_name: dict[str, dict[str, bool]],
) -> tuple[str, int]:
    """Ensure every StaticMeshActor block carries explicit UE2 collision flag lines."""
    total = 0
    out_parts: list[str] = []
    last_end = 0
    for match in _SMA_BLOCK.finditer(text):
        out_parts.append(text[last_end : match.start()])
        name = match.group("name")
        flags = flags_by_name.get(name) or dict(_SMA_COLLISION_DEFAULTS)
        patched_block, count = _patch_static_mesh_actor_collision_block(match.group(0), flags)
        total += count
        out_parts.append(patched_block)
        last_end = match.end()
    out_parts.append(text[last_end:])
    return "".join(out_parts), total


def count_missing_collision_flags(text: str) -> list[tuple[str, list[str]]]:
    """[(actorName, [missingFlag, ...]), ...] for guard --check."""
    missing: list[tuple[str, list[str]]] = []
    for match in _SMA_BLOCK.finditer(text):
        body = match.group("body")
        absent = [flag for flag in REQUIRED_T3D_COLLISION_FLAGS if not _collision_flag_line_re(flag).search(body)]
        if absent:
            missing.append((match.group("name"), absent))
    return missing
