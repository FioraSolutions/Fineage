"""UE2 StaticMeshActor collision flags for Meta t3d dumps (#2815).

Collision line patching lives in meta_dump_resolver (the one StaticMeshActor parser).
This module maps official export JSON properties to the five t3d flag names.
"""
from __future__ import annotations

from meta_dump_resolver import (  # noqa: F401
    REQUIRED_T3D_COLLISION_FLAGS as REQUIRED_T3D_FLAGS,
    count_missing_collision_flags,
    patch_t3d_static_mesh_collision,
)

_JSON_TO_T3D = {
    "collideActors": "bCollideActors",
    "blockActors": "bBlockActors",
    "blockPlayers": "bBlockPlayers",
    "blockZeroExtentTraces": "bBlockZeroExtentTraces",
    "blockNonZeroExtentTraces": "bBlockNonZeroExtentTraces",
}

_CLASS_DEFAULTS: dict[str, bool] = {name: True for name in REQUIRED_T3D_FLAGS}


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