#!/usr/bin/env python3
"""Apply meter-contract position scale to committed MFighter Social_* clips (Refs #3527).

These clips were committed with bone localPosition in UE centimetre units while the
race wait_* reference is in metres (skeleton-root scale was normalised to 1 without
scaling positions). Runtime social playback uses the Animator directly (no
MotionBoneScale), so the pawn balloons ~100x.

Multiplies every m_PositionCurves key value/slope by the measured factor vs wait_Hand.
Idempotent when the clip already matches the reference rig.
"""
from __future__ import annotations

import re
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
CLIP_DIR = REPO / "l2-unity/Assets/Resources/Data/Animations/Fighter/MFighter/Clips"
ROOT = "MFighter_m000_b.ao"
METER_PROBE = "Bip01_L_Calf"
TOLERANCE = 0.02


def calf_mag_position_section(section: str, root: str) -> float | None:
    pat = (
        "path: "
        + re.escape(root)
        + r"/[^\n]*"
        + re.escape(METER_PROBE)
        + r"\s*\n(?:.*?\n)*?\s*value: \{x: ([^,]+), y: ([^,]+), z: ([^}]+)\}"
    )
    m = re.search(pat, section)
    if not m:
        return None
    x, y, z = (float(m.group(i)) for i in (1, 2, 3))
    return (x * x + y * y + z * z) ** 0.5


def position_section(text: str) -> str | None:
    parts = re.split(r"  m_PositionCurves:\n", text, maxsplit=1)
    if len(parts) < 2:
        return None
    return parts[1].split("m_ScaleCurves:")[0]


def measure_factor(text: str, ref_mag: float) -> float:
    section = position_section(text)
    if section is None or ref_mag <= 0:
        return float("nan")
    mag = calf_mag_position_section(section, ROOT)
    if mag is None or mag < 1e-8:
        return float("nan")
    return ref_mag / mag


_VEC3_RE = re.compile(
    r"(value|inSlope|outSlope): \{x: ([^,]+), y: ([^,]+), z: ([^}]+)\}"
)


def scale_position_section(section: str, factor: float) -> str:
    if abs(factor - 1.0) <= 1e-6:
        return section

    def repl(m: re.Match[str]) -> str:
        label = m.group(1)
        vals = [float(m.group(i)) * factor for i in (2, 3, 4)]
        return f"{label}: {{x: {vals[0]}, y: {vals[1]}, z: {vals[2]}}}"

    return _VEC3_RE.sub(repl, section)


def scale_clip_file(path: Path, factor: float) -> bool:
    text = path.read_text(encoding="utf-8")
    parts = text.split("  m_PositionCurves:\n", 1)
    if len(parts) < 2:
        return False
    head, rest = parts
    pos_section, tail = rest.split("m_ScaleCurves:", 1)
    new_pos = scale_position_section(pos_section, factor)
    if new_pos == pos_section:
        return False
    path.write_text(head + "  m_PositionCurves:\n" + new_pos + "m_ScaleCurves:" + tail, encoding="utf-8")
    return True


def main() -> int:
    ref_path = None
    for p in CLIP_DIR.glob("*.anim"):
        if "wait_Hand" in p.name:
            ref_path = p
            break
    if ref_path is None:
        print("missing wait_Hand reference clip", file=sys.stderr)
        return 1

    ref_text = ref_path.read_text(encoding="utf-8")
    ref_section = position_section(ref_text)
    if ref_section is None:
        print("reference has no m_PositionCurves", file=sys.stderr)
        return 1
    ref_mag = calf_mag_position_section(ref_section, ROOT)
    if ref_mag is None:
        print("reference missing probe bone", file=sys.stderr)
        return 1

    changed = 0
    for path in sorted(CLIP_DIR.glob("*Social_*.anim")):
        text = path.read_text(encoding="utf-8")
        factor = measure_factor(text, ref_mag)
        if factor != factor or abs(factor - 1.0) <= TOLERANCE:
            continue
        if scale_clip_file(path, factor):
            changed += 1
            print(f"scaled {path.name} factor={factor:.4f}")

    print(f"done: {changed} clip(s) updated")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())