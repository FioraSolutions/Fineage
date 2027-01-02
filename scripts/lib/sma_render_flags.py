"""UE2 StaticMeshActor display / Lineage LOD flags for Meta t3d dumps (Refs #1688).

Defaults follow committed Engine.u StaticMeshActor.uc / Actor.uc:

  bUnlit=false, bShadowCast=true, bStaticLighting=true, bIgnoredRange=false
  L2LodViewDuration / L2CurrentLod are omitted when unset (not authored on the actor).
"""
from __future__ import annotations

CLASS_DEFAULTS: dict[str, bool] = {
    "bUnlit": False,
    "bShadowCast": True,
    "bStaticLighting": True,
    "bIgnoredRange": False,
}

BOOL_FLAGS: tuple[str, ...] = tuple(CLASS_DEFAULTS.keys())


def parse_t3d_bool_value(raw: str) -> bool:
    value = raw.strip()
    if value.lower() == "true" or value == "1":
        return True
    if value.lower() == "false" or value == "0":
        return False
    raise ValueError("unrecognized t3d bool value %r" % value)


def resolve_bool(flags: dict[str, bool], name: str) -> bool:
    return flags.get(name, CLASS_DEFAULTS[name])