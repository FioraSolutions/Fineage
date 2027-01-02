#!/usr/bin/env python3
"""Cross-check FBX bind attach offsets vs PSK-derived _bh rows in part_rig_metadata.json."""
from __future__ import annotations

import json
import math
import subprocess
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
META = REPO / "l2-unity/Assets/Resources/Data/Animations/part_rig_metadata.json"
ANIM = REPO / "l2-unity/Assets/Resources/Data/Animations"
BLENDER_SCRIPT = REPO / "tools/interlude/blender_fbx_independent_attach.py"
POS_TOL_M = 0.002
QUAT_TOL_DEG = 0.5


def quat_angle_deg(a: list[float], b: list[float]) -> float:
    ax, ay, az, aw = a
    bx, by, bz, bw = b
    dot = abs(ax * bx + ay * by + az * bz + aw * bw)
    dot = min(1.0, dot)
    return math.degrees(2.0 * math.acos(dot))


def pos_dist(a: list[float], b: list[float]) -> float:
    return math.sqrt(sum((x - y) ** 2 for x, y in zip(a, b)))


def find_fbx(mesh: str) -> Path | None:
    hits = sorted(ANIM.glob(f"**/{mesh}.fbx"))
    return hits[0] if hits else None


def probe(mesh: str, fbx: Path) -> dict:
    cmd = [
        "blender",
        "-b",
        "-P",
        str(BLENDER_SCRIPT),
        "--",
        str(REPO),
        "--probe",
        mesh,
        str(fbx),
    ]
    proc = subprocess.run(cmd, capture_output=True, text=True)
    if proc.returncode != 0:
        raise RuntimeError(f"probe failed for {mesh}:\n{proc.stdout}\n{proc.stderr}")
    for line in reversed(proc.stdout.splitlines()):
        line = line.strip()
        if line.startswith("{"):
            return json.loads(line)
    raise RuntimeError(f"no JSON in probe output for {mesh}:\n{proc.stdout}\n{proc.stderr}")


def main() -> int:
    payload = json.loads(META.read_text(encoding="utf-8"))
    bh_rows = [
        p
        for p in payload.get("parts", [])
        if p.get("mesh", "").lower().endswith("_bh")
        and p.get("rigClass") == "IndependentAttachedSkeleton"
    ]
    if not bh_rows:
        print("no _bh IndependentAttachedSkeleton rows in metadata", file=sys.stderr)
        return 1

    worst_pos = 0.0
    worst_ang = 0.0
    failures: list[str] = []

    print(f"Comparing {len(bh_rows)} PSK-derived _bh entries against FBX bind attach...")
    for row in sorted(bh_rows, key=lambda r: r["mesh"]):
        mesh = row["mesh"]
        fbx = find_fbx(mesh)
        if fbx is None:
            failures.append(f"{mesh}: missing FBX")
            continue
        fbx_row = probe(mesh, fbx)
        psk_pos = row["attachPos"]
        psk_rot = row["attachRot"]
        fbx_pos = fbx_row["attachPos"]
        fbx_rot = fbx_row["attachRot"]
        pd = pos_dist(psk_pos, fbx_pos)
        ad = quat_angle_deg(psk_rot, fbx_rot)
        worst_pos = max(worst_pos, pd)
        worst_ang = max(worst_ang, ad)
        flag = "OK" if pd <= POS_TOL_M and ad <= QUAT_TOL_DEG else "DIFF"
        print(
            f"  {flag} {mesh}: pos_delta_m={pd:.6f} quat_delta_deg={ad:.4f} "
            f"psk_pos={psk_pos} fbx_pos={fbx_pos}"
        )
        if flag == "DIFF":
            failures.append(f"{mesh}: pos_delta={pd:.6f} quat_delta={ad:.4f}deg")

    print(f"worst_pos_delta_m={worst_pos:.6f} worst_quat_delta_deg={worst_ang:.4f}")
    if failures:
        print("FAIL: FBX attach diverges from PSK metadata beyond tolerance:", file=sys.stderr)
        for f in failures:
            print(f"  {f}", file=sys.stderr)
        return 1
    print("ok: all _bh FBX probes match PSK metadata within tolerance")
    return 0


if __name__ == "__main__":
    sys.exit(main())