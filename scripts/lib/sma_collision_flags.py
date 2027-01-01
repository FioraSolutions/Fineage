"""UE2 StaticMeshActor collision flags for Meta t3d dumps (#2815).

The bake pre-write guard requires all five explicit t3d lines on every StaticMeshActor.
Unreal serializes a bool only when it differs from the class default, so most actors in the
official map dump carry no collision properties at all. Defaults follow committed Engine.uc:

  Actor.uc defaultproperties: bBlockZeroExtentTraces / bBlockNonZeroExtentTraces = true
  StaticMeshActor.uc defaultproperties: bCollideActors / bBlockActors / bBlockPlayers = true

T3d block iteration and patching live in :mod:`meta_dump_resolver` so every consumer shares
one StaticMeshActor parser (#2064).
"""
from __future__ import annotations

from meta_dump_resolver import (
    count_missing_collision_flags,
    patch_static_mesh_actor_block,
    patch_t3d_static_mesh_collision,
)

__all__ = (
    "REQUIRED_T3D_FLAGS",
    "build_flag_map_from_static_meshes",
    "count_missing_collision_flags",
    "default_collision_flags",
    "patch_static_mesh_actor_block",
    "patch_t3d_static_mesh_collision",
    "resolve_collision_flags_from_dump_properties",
)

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