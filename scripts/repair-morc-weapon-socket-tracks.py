#!/usr/bin/env python3
"""Restore MOrc Weapon_*_Bone constant position curves stomped to body bind by L2WeaponSocketRepair.

Uses pre-meter-migration git (a6a9813f93~1) x 100 as Interlude Orc.ukx metre parity (#2621).
Updates BOTH runtime m_PositionCurves ({x, y, z}) and ALL keyframes in m_EditorCurves
(m_LocalPosition.{x,y,z}) so runtime playback and editor curves stay identical and constant.
Idempotent: skips clips whose runtime and editor socket curves already match Orc.ukx.
"""
from __future__ import annotations

from decimal import Decimal
import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
REV = "a6a9813f93~1"
METER = Decimal("100")
SOCKETS = ("Weapon_R_Bone", "Weapon_L_Bone")
TOL = 1e-5


def format_decimal(d: Decimal) -> str:
    s = format(d.normalize(), "f")
    if "." in s:
        s = s.rstrip("0").rstrip(".")
    return "0" if s in ("", "-0") else s


def parse_position_curves(text: str) -> dict[str, list[tuple[str, str, str]]]:
    """Return raw (x, y, z) strings for every keyframe of Weapon_{R,L}_Bone in m_PositionCurves."""
    out: dict[str, list[tuple[str, str, str]]] = {}
    i0 = text.find("m_PositionCurves:")
    if i0 < 0:
        return out
    m_next = re.search(r"\n  m_[A-Za-z]+:", text[i0 + len("m_PositionCurves:") :])
    chunk = text[i0 : i0 + len("m_PositionCurves:") + m_next.start()] if m_next else text[i0:]
    for item in chunk.split("  - curve:\n")[1:]:
        pm = re.search(r"path: [^\n]*(Weapon_[LR]_Bone)\b", item)
        if not pm:
            continue
        vals = re.findall(r"value: \{x: ([^,]+), y: ([^,]+), z: ([^}]+)\}", item)
        if vals:
            out[pm.group(1)] = vals
    return out


def is_constant_vec3(vals: list[tuple[str, str, str]], tol: float = 1e-6) -> bool:
    if not vals:
        return False
    v0 = tuple(float(c) for c in vals[0])
    return all(
        max(abs(float(a) - b) for a, b in zip(v, v0)) <= tol
        for v in vals
    )


def git_show(rel: str) -> str | None:
    p = subprocess.run(
        ["git", "show", f"{REV}:{rel}"],
        cwd=ROOT,
        capture_output=True,
        text=True,
    )
    return p.stdout if p.returncode == 0 else None


def expected_metres(old_text: str) -> dict[str, tuple[str, str, str]]:
    """Compute exact Orc.ukx metre (x, y, z) strings for constant Weapon_{R,L}_Bone tracks."""
    expected: dict[str, tuple[str, str, str]] = {}
    for bone, vals in parse_position_curves(old_text).items():
        if not is_constant_vec3(vals, tol=1e-6):
            continue
        x, y, z = vals[0]
        expected[bone] = (
            format_decimal(Decimal(x) * METER),
            format_decimal(Decimal(y) * METER),
            format_decimal(Decimal(z) * METER),
        )
    return expected


def vec3_matches(vals: list[tuple[str, str, str]], target: tuple[str, str, str]) -> bool:
    if not vals:
        return False
    t = tuple(float(c) for c in target)
    return all(
        max(abs(float(a) - b) for a, b in zip(v, t)) <= TOL
        for v in vals
    )


def rewrite_position_curves(text: str, expected: dict[str, tuple[str, str, str]]) -> tuple[str, bool]:
    i0 = text.find("m_PositionCurves:")
    if i0 < 0:
        return text, False
    m_next = re.search(r"\n  m_[A-Za-z]+:", text[i0 + len("m_PositionCurves:") :])
    end = i0 + len("m_PositionCurves:") + m_next.start() if m_next else len(text)
    chunk = text[i0:end]

    parts = chunk.split("  - curve:\n")
    dirty = False
    new_parts = [parts[0]]
    for item in parts[1:]:
        pm = re.search(r"path: [^\n]*(Weapon_[LR]_Bone)\b", item)
        if pm and pm.group(1) in expected:
            bone = pm.group(1)
            vals = re.findall(r"value: \{x: ([^,]+), y: ([^,]+), z: ([^}]+)\}", item)
            if vals and is_constant_vec3(vals, tol=1e-4) and not vec3_matches(vals, expected[bone]):
                tx, ty, tz = expected[bone]
                replacement = f"value: {{x: {tx}, y: {ty}, z: {tz}}}"
                item, n = re.subn(
                    r"value: \{x: [^,]+, y: [^,]+, z: [^}]+\}",
                    lambda _m, r=replacement: r,
                    item,
                )
                if n:
                    dirty = True
        new_parts.append(item)

    if not dirty:
        return text, False
    return text[:i0] + "  - curve:\n".join(new_parts) + text[end:], True


def rewrite_editor_curves(text: str, expected: dict[str, tuple[str, str, str]]) -> tuple[str, bool]:
    i0 = text.find("m_EditorCurves:")
    if i0 < 0:
        return text, False
    m_next = re.search(r"\n  m_[A-Za-z]+:", text[i0 + len("m_EditorCurves:") :])
    end = i0 + len("m_EditorCurves:") + m_next.start() if m_next else len(text)
    chunk = text[i0:end]

    axis_idx = {"m_LocalPosition.x": 0, "m_LocalPosition.y": 1, "m_LocalPosition.z": 2}
    blocks = chunk.split("  - serializedVersion: 2\n")
    dirty = False
    new_blocks = [blocks[0]]
    for block in blocks[1:]:
        pm = re.search(r"path: [^\n]*(Weapon_[LR]_Bone)\b", block)
        am = re.search(r"attribute: (m_LocalPosition\.[xyz])\b", block)
        if pm and am and pm.group(1) in expected:
            target = expected[pm.group(1)][axis_idx[am.group(1)]]
            target_f = float(target)
            cur_vals = [float(v) for v in re.findall(r"\n        value: ([^\n]+)", block)]
            if cur_vals and any(abs(v - target_f) > TOL for v in cur_vals):
                block, n = re.subn(
                    r"\n        value: [^\n]+",
                    lambda _m, t=target: f"\n        value: {t}",
                    block,
                )
                if n:
                    dirty = True
        new_blocks.append(block)

    if not dirty:
        return text, False
    return text[:i0] + "  - serializedVersion: 2\n".join(new_blocks) + text[end:], True


def repair_file(path: Path, check_only: bool = False) -> bool:
    rel = path.relative_to(ROOT).as_posix()
    old_text = git_show(rel)
    if old_text is None:
        return False
    expected = expected_metres(old_text)
    if not expected:
        return False

    text = path.read_text()
    text, dirty_pos = rewrite_position_curves(text, expected)
    text, dirty_ed = rewrite_editor_curves(text, expected)
    if not (dirty_pos or dirty_ed):
        return False
    if not check_only:
        path.write_text(text)
    return True


def main() -> int:
    check_only = "--check" in sys.argv[1:]
    clip_dir = ROOT / "l2-unity/Assets/Resources/Data/Animations/Orc/MOrc/Clips"
    fixed = 0
    for path in sorted(clip_dir.glob("*.anim")):
        if repair_file(path, check_only=check_only):
            fixed += 1
            if check_only:
                print("MISMATCH:", path.name)
    if check_only:
        print(f"checked MOrc clips: {fixed} mismatches")
        return 1 if fixed else 0
    print(f"restored {fixed} MOrc clips")
    return 0


if __name__ == "__main__":
    sys.exit(main())
