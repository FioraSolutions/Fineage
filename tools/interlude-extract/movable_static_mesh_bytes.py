"""Write <tile>_MovableStaticMesh.bytes (magic L2MS v1) from a lossless world dump."""
from __future__ import annotations

import argparse
import struct
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

from rebuild_deco_layers import full_name, import_index, load_json  # noqa: E402

MAGIC = b"L2MS"
VERSION = 1


def prop(export: dict, name: str) -> dict | None:
    return next((p for p in export.get("properties") or [] if p.get("name") == name), None)


def read_rotator(prop_blob: dict | None) -> tuple[int, int, int]:
    rot = (prop_blob or {}).get("rotator") or {}
    return (
        int(rot.get("pitch") or 0),
        int(rot.get("yaw") or 0),
        int(rot.get("roll") or 0),
    )


def read_l2_rotator_time(prop_blob: dict | None) -> tuple[float, float, float]:
    default = (1.0, 1.0, 1.0)
    if not prop_blob or prop_blob.get("struct") != "L2RotatorTime":
        return default
    sub = prop_blob.get("subproperties")
    if not sub or not sub[0]:
        return default
    pitch = yaw = roll = 1.0
    for field in sub[0]:
        if not isinstance(field, dict):
            continue
        name = field.get("name")
        val = float(field.get("value") or 0.0)
        if name == "PitchTime":
            pitch = val
        elif name == "YawTime":
            yaw = val
        elif name == "RollTime":
            roll = val
    return pitch, yaw, roll


def phase_offset_seconds(name: str) -> float:
    # Mirrors L2MovableStaticMeshCatalog.DeterministicPhaseOffsetSeconds (class default random start).
    h = 23
    for ch in name or "":
        h = (h * 31 + ord(ch)) & 0xFFFFFFFF
    if h >= 0x80000000:
        h -= 0x100000000
    h &= 0x7FFFFFFF
    return (h % 1000) / 1000.0


def parse_records(doc: dict, imps: dict) -> list[dict]:
    records: list[dict] = []
    for export in doc.get("exports") or []:
        if export.get("class") != "MovableStaticMeshActor":
            continue
        mesh_ref = full_name(imps, (prop(export, "StaticMesh") or {}).get("ref"), "StaticMesh")
        loc = (prop(export, "Location") or {}).get("vector")
        if not mesh_ref or not loc:
            continue
        rot_prop = prop(export, "Rotation")
        has_rot = rot_prop is not None
        pitch, yaw, roll = read_rotator(rot_prop) if has_rot else (0, 0, 0)
        draw = float((prop(export, "DrawScale") or {}).get("value") or 1.0)
        ds3 = (prop(export, "DrawScale3D") or {}).get("vector")
        has_ds3 = bool(ds3)
        rate = read_rotator(prop(export, "L2RotatorRate"))
        mx = read_rotator(prop(export, "L2RotatorMax"))
        accel = read_l2_rotator_time(prop(export, "L2AccelRatio"))
        use_random = (prop(export, "bUseL2RotatorRandomStart") or {}).get("value")
        phase = phase_offset_seconds(export.get("name") or "") if use_random is not False else 0.0
        records.append(
            {
                "actor": export.get("name") or "MovableStaticMeshActor",
                "mesh_ref": mesh_ref,
                "location": (float(loc["x"]), float(loc["y"]), float(loc["z"])),
                "has_rot": has_rot,
                "rot": (pitch, yaw, roll),
                "draw_scale": draw,
                "has_ds3": has_ds3,
                "ds3": (
                    float(ds3.get("x") or 1.0),
                    float(ds3.get("y") or 1.0),
                    float(ds3.get("z") or 1.0),
                )
                if has_ds3
                else (1.0, 1.0, 1.0),
                "rate": rate,
                "max": mx,
                "accel": accel,
                "phase": phase,
            }
        )
    return records


def write_utf8(writer: list[bytes], text: str) -> None:
    data = (text or "").encode("utf-8")
    writer.append(struct.pack("<i", len(data)))
    writer.append(data)


def build_archive(records: list[dict]) -> bytes:
    chunks: list[bytes] = [MAGIC, struct.pack("<i", VERSION), struct.pack("<i", len(records))]
    body: list[bytes] = []
    for rec in records:
        write_utf8(body, rec["actor"])
        write_utf8(body, rec["mesh_ref"])
        body.append(struct.pack("<3f", *rec["location"]))
        body.append(struct.pack("<b", 1 if rec["has_rot"] else 0))
        body.append(struct.pack("<3i", *rec["rot"]))
        body.append(struct.pack("<f", rec["draw_scale"]))
        body.append(struct.pack("<b", 1 if rec["has_ds3"] else 0))
        body.append(struct.pack("<3f", *rec["ds3"]))
        body.append(struct.pack("<3i", *rec["rate"]))
        body.append(struct.pack("<3i", *rec["max"]))
        body.append(struct.pack("<3f", *rec["accel"]))
        body.append(struct.pack("<f", rec["phase"]))
    chunks.extend(body)
    return b"".join(chunks)


def movable_static_mesh_t3d_block(export: dict, imps: dict) -> str | None:
    mesh = full_name(imps, (prop(export, "StaticMesh") or {}).get("ref"), "StaticMesh")
    name = export.get("name") or "MovableStaticMeshActor"
    if not mesh:
        return None
    lines = [f"Begin Actor Class=MovableStaticMeshActor Name={name}"]
    lines.append(f"    StaticMesh=StaticMesh'{mesh}'")
    loc = (prop(export, "Location") or {}).get("vector")
    if loc:
        lines.append(
            "    Location=(X={x},Y={y},Z={z})".format(
                x=loc.get("x"), y=loc.get("y"), z=loc.get("z")
            )
        )
    rot = prop(export, "Rotation")
    if rot:
        p, y, r = read_rotator(rot)
        lines.append(f"    Rotation=(Pitch={p},Yaw={y},Roll={r})")
    draw = (prop(export, "DrawScale") or {}).get("value")
    if draw is not None:
        lines.append(f"    DrawScale={draw}")
    ds3 = (prop(export, "DrawScale3D") or {}).get("vector")
    if ds3:
        lines.append(
            "    DrawScale3D=(X={x},Y={y},Z={z})".format(
                x=ds3.get("x"), y=ds3.get("y"), z=ds3.get("z")
            )
        )
    rate = prop(export, "L2RotatorRate")
    if rate:
        p, y, r = read_rotator(rate)
        lines.append(f"    L2RotatorRate=(Pitch={p},Yaw={y},Roll={r})")
    mx = prop(export, "L2RotatorMax")
    if mx:
        p, y, r = read_rotator(mx)
        lines.append(f"    L2RotatorMax=(Pitch={p},Yaw={y},Roll={r})")
    accel = prop(export, "L2AccelRatio")
    if accel:
        pt, yt, rt = read_l2_rotator_time(accel)
        lines.append(f"    L2AccelRatio=(PitchTime={pt},YawTime={yt},RollTime={rt})")
    lines.append("End Actor")
    return "\n".join(lines)


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--dump", type=Path, required=True)
    ap.add_argument("--out", type=Path, required=True, help="e.g. Maps/l2_lobby/l2_lobby_MovableStaticMesh.bytes")
    args = ap.parse_args()

    doc = load_json(args.dump)
    imps = import_index(doc)
    records = parse_records(doc, imps)
    if not records:
        print(f"ERROR no MovableStaticMeshActor rows in {args.dump}", file=sys.stderr)
        return 1
    args.out.parent.mkdir(parents=True, exist_ok=True)
    args.out.write_bytes(build_archive(records))
    print(f"Wrote {args.out} ({len(records)} actors)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())