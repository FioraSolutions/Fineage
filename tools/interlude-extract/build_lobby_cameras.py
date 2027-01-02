#!/usr/bin/env python3
"""Write LobbyCameras.json from the lossless Lobby.unr dump (#2793).

Account-lobby cameras (character select / create) use PlayerController.uc
FovAngle=50 horizontal and ZoneInfo distance fog from each warp IntPoint's
Region.Zone. Keys match LoginCameraManager SwitchCamera names.

Usage (repo root):
  python3 tools/interlude-extract/build_lobby_cameras.py
  python3 tools/interlude-extract/build_lobby_cameras.py --check
"""
from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
DUMP = ROOT / "l2-unity/docs/interlude-ref/world/env/Lobby.json"
ENGINE = ROOT / "l2-unity/docs/interlude-ref/scripts/Engine.u"
OUT = ROOT / "l2-unity/Assets/Resources/Data/Maps/l2_lobby/Meta/LobbyCameras.json"

# (SwitchCamera key, SceneManager name, expected Tag)
ACCOUNT_CAMERAS = [
    ("CharSelect", "SceneManager2", "Char_Select_Warp"),
    ("Human", "SceneManager3", "Human"),
    ("Elf", "SceneManager4", "Elf"),
    ("DarkElf", "SceneManager5", "DarkElf"),
    ("Orc", "SceneManager6", "orc"),
    ("Dwarf", "SceneManager7", "Dwarf"),
]


def die(msg: str) -> None:
    print("ERROR: " + msg, file=sys.stderr)
    sys.exit(1)


def props(export: dict) -> dict:
    out = {}
    for p in export.get("properties") or []:
        if p.get("array_index") not in (None, 0):
            continue
        out[p["name"]] = p
    return out


def vec(p):
    if not p:
        return None
    return p.get("vector")


def rot(p):
    if not p:
        return {"pitch": 0, "yaw": 0, "roll": 0}
    r = p.get("rotator") or {}
    return {"pitch": r.get("pitch", 0), "yaw": r.get("yaw", 0), "roll": r.get("roll", 0)}


def zone_name_from_point(point_e: dict) -> str:
    point_p = props(point_e)
    region = point_p.get("Region") or {}
    subs = (region.get("subproperties") or [[]])[0]
    for sp in subs:
        if sp.get("name") == "Zone":
            ref = sp.get("ref") or ""
            return ref.split(":")[-1]
    return ""


def fog_from_zone(by_name: dict, zone: str) -> dict:
    zone_e = by_name.get(zone)
    if zone_e is None:
        die(f"{zone} is not in the dump")
    zone_p = props(zone_e)
    fog_flag = (zone_p.get("bDistanceFog") or {}).get("value")
    if fog_flag is not True:
        die(f"{zone} bDistanceFog is {fog_flag!r}, expected true")
    color = (zone_p.get("DistanceFogColor") or {}).get("color") or {}
    start = float((zone_p.get("DistanceFogStart") or {}).get("value") or 0)
    end = float((zone_p.get("DistanceFogEnd") or {}).get("value") or 0)
    if end <= start:
        die(f"{zone} fog range {start}..{end} is empty")
    return {
        "r": int(color.get("r", 0)) & 255,
        "g": int(color.get("g", 0)) & 255,
        "b": int(color.get("b", 0)) & 255,
        "startUu": start,
        "endUu": end,
    }


def resolve_warp_intpoint(data: dict, by_name: dict, sm_name: str, tag: str) -> tuple[dict, dict, str]:
    dump_name = DUMP.name
    sm = by_name.get(sm_name)
    if sm is None:
        die(f"{sm_name} is not in the dump")
    smp = props(sm)
    if (smp.get("Tag") or {}).get("value") != tag:
        die(f"{sm_name} Tag is {(smp.get('Tag') or {}).get('value')!r}, expected {tag!r}")
    actions_prop = smp.get("Actions")
    if actions_prop is None:
        die(f"{dump_name}: {sm_name} is missing Actions property")
    object_array = actions_prop.get("object_array")
    if not object_array:
        die(
            f"{dump_name}: {sm_name}.Actions has no object_array "
            "(re-run repair_dump_arrays.py on the Lobby.unr lossless export)"
        )
    if len(object_array) != 1:
        die(f"{dump_name}: {sm_name} Actions has {len(object_array)} entries, expected 1")
    entry = object_array[0]
    if "index" not in entry:
        die(f"{dump_name}: {sm_name}.Actions[0] is missing index")
    warp_idx = int(entry["index"])
    warp_e = data["exports"][warp_idx - 1]
    if warp_e.get("class") not in ("ActionWarp", "ActionMoveCamera"):
        die(f"{dump_name}: {sm_name} Actions[0] is {warp_e.get('class')}, expected ActionWarp")
    warp_p = props(warp_e)
    int_point_prop = warp_p.get("IntPoint")
    if int_point_prop is None or "index" not in int_point_prop:
        die(f"{dump_name}: {warp_e['name']} is missing IntPoint index")
    ip_idx = int(int_point_prop["index"])
    point_e = data["exports"][ip_idx - 1]
    if point_e.get("class") != "InterpolationPoint":
        die(f"{dump_name}: IntPoint is {point_e.get('class')}, expected InterpolationPoint")
    ref_note = entry.get("ref") or str(warp_idx)
    reason = (
        f"{sm_name} Tag={tag} Actions[0]={warp_e['name']} "
        f"IntPoint={point_e['name']} (object_array ref {ref_note})."
    )
    return warp_e, point_e, reason


def assert_fov_source() -> str:
    player = ENGINE / "PlayerController.uc"
    if not player.is_file():
        die(f"missing {player}")
    text = player.read_text(encoding="utf-8", errors="replace")
    if "FovAngle=50.0000000" not in text:
        die("PlayerController.uc defaultproperties has no FovAngle=50.0000000")
    camera = ENGINE / "Camera.uc"
    if not camera.is_file():
        die(f"missing {camera}")
    cam_text = camera.read_text(encoding="utf-8", errors="replace")
    if "FovAngle" in cam_text:
        die("Camera.uc sets FovAngle; class default must come from PlayerController.uc")
    return (
        "13 Lobby.unr Camera actors store no FovAngle; Camera.uc does not override "
        "PlayerController.uc defaultproperties FovAngle=50.0000000 (horizontal). "
        "Unity Camera.fieldOfView is vertical at the view aspect."
    )


def build_payload(data: dict) -> dict:
    by_name = {e["name"]: e for e in data["exports"]}
    cameras = []
    for switch_key, sm_name, tag in ACCOUNT_CAMERAS:
        _warp, point_e, reason = resolve_warp_intpoint(data, by_name, sm_name, tag)
        point_p = props(point_e)
        loc = vec(point_p.get("Location"))
        if loc is None:
            die(f"{point_e['name']} is missing Location")
        rot_prop = point_p.get("Rotation")
        if rot_prop is None:
            die(f"{point_e['name']} is missing Rotation")
        zone = zone_name_from_point(point_e)
        if not zone.startswith("ZoneInfo"):
            die(f"{point_e['name']} Region.Zone is {zone!r}, expected ZoneInfo*")
        cameras.append(
            {
                "switchKey": switch_key,
                "cameraActor": point_e["name"],
                "cameraReason": reason,
                "zoneActor": zone,
                "location": loc,
                "rotationUu": rot(rot_prop),
                "fog": fog_from_zone(by_name, zone),
            }
        )
    return {
        "horizontalFov": 50.0,
        "fovSource": assert_fov_source(),
        "cameras": cameras,
    }


def write_payload(payload: dict) -> None:
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text(json.dumps(payload, indent=2) + "\n")
    print(f"wrote {OUT}")


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument(
        "--check",
        action="store_true",
        help="exit 1 if LobbyCameras.json differs from the dump",
    )
    args = parser.parse_args()
    if not DUMP.is_file():
        die(f"missing lossless dump {DUMP}")
    data = json.loads(DUMP.read_text())
    payload = build_payload(data)
    if args.check:
        if not OUT.is_file():
            die(f"missing committed {OUT}")
        on_disk = json.loads(OUT.read_text())
        if on_disk != payload:
            die(f"{OUT} is stale; run python3 tools/interlude-extract/build_lobby_cameras.py")
        print(f"ok {OUT}")
        return
    write_payload(payload)


if __name__ == "__main__":
    main()