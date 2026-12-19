#!/usr/bin/env python3
"""Build official world-map static Light placements from lossless .unr.json.gz dumps.

Reads l2-unity/docs/interlude-ref/world/maps/<tile>.unr.json.gz for every shipped
world tile under l2-unity/Assets/Resources/Data/Maps/<tileX>_<tileY>.
Writes l2-unity/Assets/StreamingAssets/Data/Meta/World/official-world-lights.json.gz.

Excludes disabled lights (LightType=LT_None / 0), directional sunlight
(LightEffect=LE_Sunlight / 9, handled by L2EnvWorldLut), hidden actors,
and lights with non-positive brightness or radius.
"""
from __future__ import annotations

import gzip
import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
MAPS_DIR = ROOT / "l2-unity/Assets/Resources/Data/Maps"
DUMP_DIR = ROOT / "l2-unity/docs/interlude-ref/world/maps"
JSON_OUT = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/World/official-world-lights.json.gz"

TILE_RE = re.compile(r"^(\d+)_(\d+)$")

# UE2 Engine.Actor ELightType / ELightEffect numeric enum values
LT_NONE = 0
LT_STEADY = 1
LE_NONE = 0
LE_SUNLIGHT = 9


def prop_map(export: dict) -> dict:
    out = {}
    for p in export.get("properties", []):
        name = p.get("name")
        if name:
            out[name] = p
    return out


def extract_vec3(prop: dict | None) -> dict | None:
    if not isinstance(prop, dict):
        return None
    v = prop.get("vector") or prop.get("value")
    if not isinstance(v, dict):
        return None
    return {
        "x": round(float(v.get("x", v.get("X", 0.0))), 3),
        "y": round(float(v.get("y", v.get("Y", 0.0))), 3),
        "z": round(float(v.get("z", v.get("Z", 0.0))), 3),
    }


def extract_int(prop: dict | None, default: int) -> int:
    if not isinstance(prop, dict):
        return default
    v = prop.get("value")
    if v is None:
        return default
    try:
        return int(float(v))
    except (TypeError, ValueError):
        return default


def extract_float(prop: dict | None, default: float) -> float:
    if not isinstance(prop, dict):
        return default
    v = prop.get("value")
    if v is None:
        return default
    try:
        return float(v)
    except (TypeError, ValueError):
        return default


def extract_bool(prop: dict | None, default: bool) -> bool:
    if not isinstance(prop, dict):
        return default
    v = prop.get("value")
    if isinstance(v, bool):
        return v
    return default


def main() -> None:
    shipped = sorted(
        (p.name, TILE_RE.match(p.name))
        for p in MAPS_DIR.iterdir()
        if p.is_dir() and TILE_RE.match(p.name)
    )

    lights = []
    tiles_with_lights = 0
    skipped_none = 0
    skipped_sun = 0
    skipped_other = 0

    for tile_name, m in shipped:
        dump_path = DUMP_DIR / f"{tile_name}.unr.json.gz"
        if not dump_path.exists():
            continue
        tile_x = int(m.group(1))
        tile_y = int(m.group(2))
        with gzip.open(dump_path, "rt", encoding="utf-8") as f:
            doc = json.load(f)

        tile_count = 0
        for e in doc.get("exports", []):
            if e.get("class") != "Light":
                continue
            pm = prop_map(e)
            if (
                extract_bool(pm.get("bHidden"), False)
                or extract_bool(pm.get("bDeleteMe"), False)
                or extract_bool(pm.get("bPendingDelete"), False)
            ):
                skipped_other += 1
                continue
            light_type = extract_int(pm.get("LightType"), LT_STEADY)
            if light_type == LT_NONE:
                skipped_none += 1
                continue
            light_effect = extract_int(pm.get("LightEffect"), LE_NONE)
            if light_effect == LE_SUNLIGHT:
                skipped_sun += 1
                continue
            loc = extract_vec3(pm.get("Location"))
            if loc is None:
                skipped_other += 1
                continue
            brightness = round(extract_float(pm.get("LightBrightness"), 64.0), 3)
            radius = round(extract_float(pm.get("LightRadius"), 64.0), 3)
            if brightness <= 0.0 or radius <= 0.0:
                skipped_other += 1
                continue
            hue = max(0, min(255, extract_int(pm.get("LightHue"), 0)))
            saturation = max(0, min(255, extract_int(pm.get("LightSaturation"), 255)))

            lights.append({
                "map": tile_name,
                "name": e.get("name", "Light"),
                "tileX": tile_x,
                "tileY": tile_y,
                "location": loc,
                "brightness": brightness,
                "hue": hue,
                "saturation": saturation,
                "radius": radius,
                "lightType": light_type,
                "lightEffect": light_effect,
            })
            tile_count += 1

        if tile_count > 0:
            tiles_with_lights += 1

    payload = {
        "lightCount": len(lights),
        "tileCount": tiles_with_lights,
        "lights": lights,
    }
    JSON_OUT.parent.mkdir(parents=True, exist_ok=True)
    raw = json.dumps(payload, separators=(",", ":")).encode("utf-8")
    with gzip.GzipFile(filename="", mode="wb", fileobj=open(JSON_OUT, "wb"), mtime=0) as f:
        f.write(raw)

    print(
        f"Wrote {JSON_OUT.relative_to(ROOT)}: "
        f"{len(lights)} lights across {tiles_with_lights} tiles "
        f"(skipped: LT_None={skipped_none}, LE_Sunlight={skipped_sun}, other={skipped_other}, "
        f"size={JSON_OUT.stat().st_size} bytes)"
    )


if __name__ == "__main__":
    main()
