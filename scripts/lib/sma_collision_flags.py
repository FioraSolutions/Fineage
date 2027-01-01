"""UE2 StaticMeshActor collision flags for Meta t3d dumps (#2815).

The bake pre-write guard requires all five explicit t3d lines on every StaticMeshActor.
Unreal serializes a bool only when it differs from the class default, so most actors in the
official map dump carry no collision properties at all. Defaults follow committed Engine.uc:

  Actor.uc defaultproperties: bBlockZeroExtentTraces / bBlockNonZeroExtentTraces = true
  StaticMeshActor.uc defaultproperties: bCollideActors / bBlockActors / bBlockPlayers = true
"""
from __future__ import annotations

import re
from typing import Any

REQUIRED_T3D_FLAGS: tuple[str, ...] = (
    "bCollideActors",
    "bBlockActors",
    "bBlockPlayers",
    "bBlockZeroExtentTraces",
    "bBlockNonZeroExtentTraces",
)

# Authoritative UE2 defaults for Engine.StaticMeshActor (Actor trace flags included).
_CLASS_DEFAULTS: dict[str, bool] = {
    "bCollideActors": True,
    "bBlockActors": True,
    "bBlockPlayers": True,
    "bBlockZeroExtentTraces": True,
    "bBlockNonZeroExtentTraces": True,
}

_JSON_TO_T3D = {
    "collideActors": "bCollideActors",
    "blockActors": "bBlockActors",
    "blockPlayers": "bBlockPlayers",
    "blockZeroExtentTraces": "bBlockZeroExtentTraces",
    "blockNonZeroExtentTraces": "bBlockNonZeroExtentTraces",
}

_SMA_BLOCK = re.compile(
    r"^(?P<indent>[ \t]*)Begin Actor Class=StaticMeshActor Name=(?P<name>\w+)\r?\n"
    r"(?P<body>.*?)^(?P=indent)End Actor[ \t]*\r?$",
    re.M | re.S,
)


def _prop(properties: list[dict] | None, name: str) -> dict | None:
    for entry in properties or []:
        if entry.get("name") == name:
            return entry
    return None


def default_collision_flags() -> dict[str, bool]:
    return dict(_CLASS_DEFAULTS)


def resolve_collision_flags_from_dump_properties(properties: list[dict] | None) -> dict[str, bool]:
    """Merge serialized actor properties over Engine.StaticMeshActor class defaults."""
    resolved = default_collision_flags()
    for t3d_key in REQUIRED_T3D_FLAGS:
        entry = _prop(properties, t3d_key)
        if entry is not None and "value" in entry:
            resolved[t3d_key] = bool(entry["value"])
    return resolved


def build_flag_map_from_static_meshes(static_meshes: list[dict]) -> dict[str, dict[str, bool]]:
    out: dict[str, dict[str, bool]] = {}
    for mesh in static_meshes:
        name = mesh.get("name")
        if not name:
            continue
        flags_in = mesh.get("flags") or {}
        resolved = default_collision_flags()
        for json_key, t3d_key in _JSON_TO_T3D.items():
            if json_key in flags_in:
                resolved[t3d_key] = bool(flags_in[json_key])
        out[name] = resolved
    return out


def _flag_line_re(flag: str) -> re.Pattern[str]:
    return re.compile(r"^[ \t]*" + re.escape(flag) + r"=(True|False)[ \t]*\r?$", re.M)


def patch_static_mesh_actor_block(block_text: str, flags: dict[str, bool]) -> tuple[str, int]:
    """Ensure a single StaticMeshActor block carries all five collision lines."""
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

    for flag in REQUIRED_T3D_FLAGS:
        value = "True" if flags.get(flag, _CLASS_DEFAULTS[flag]) else "False"
        line_re = _flag_line_re(flag)
        desired = prop_indent + flag + "=" + value
        if line_re.search(body):
            body, count = line_re.subn(desired, body, count=1)
            if count:
                patched += 0  # present; value already authoritative from flags map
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
    """Patch every StaticMeshActor in a t3d; unknown actors use class defaults."""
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
    """Return [(actorName, [missingFlag, ...]), ...] for guard --check."""
    missing: list[tuple[str, list[str]]] = []
    for match in _SMA_BLOCK.finditer(text):
        body = match.group("body")
        absent = [flag for flag in REQUIRED_T3D_FLAGS if not _flag_line_re(flag).search(body)]
        if absent:
            missing.append((match.group("name"), absent))
    return missing