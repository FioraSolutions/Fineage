#!/usr/bin/env python3
"""Restore MOrc Weapon_*_Bone constant position curves stomped to body bind by L2WeaponSocketRepair.

Uses pre-meter-migration git (a6a9813f93~1) × 100 as Interlude Orc.ukx metre parity (#2621).
Idempotent: skips clips whose socket X already matches the expected ukx-metre value.
"""
from __future__ import annotations

import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
REV = "a6a9813f93~1"
METER = 100.0
SOCKETS = ("Weapon_R_Bone", "Weapon_L_Bone")
BIND_X = -0.103008084
TOL = 1e-5


def socket_positions(text: str) -> dict[str, dict[str, float]]:
    out: dict[str, dict[str, float]] = {}
    for block in text.split("  - serializedVersion: 2\n"):
        path_m = re.search(r"path: [^\n]*(Weapon_[LR]_Bone)", block)
        attr_m = re.search(r"attribute: (m_LocalPosition\.[xyz])", block)
        if not path_m or not attr_m:
            continue
        bone = path_m.group(1)
        vals = re.findall(r"\n        value: ([^\n]+)", block)
        if not vals:
            continue
        out.setdefault(bone, {})[attr_m.group(1)] = float(vals[0])
    return out


def is_constant_position_block(block: str) -> bool:
    if "m_LocalPosition." not in block:
        return False
    vals = [float(v) for v in re.findall(r"\n        value: ([^\n]+)", block)]
    if len(vals) < 2:
        return len(vals) == 1
    first = vals[0]
    return all(abs(v - first) <= TOL for v in vals)


def git_show(rel: str) -> str | None:
    p = subprocess.run(
        ["git", "show", f"{REV}:{rel}"],
        cwd=ROOT,
        capture_output=True,
        text=True,
    )
    return p.stdout if p.returncode == 0 else None


def repair_file(path: Path) -> bool:
    rel = path.relative_to(ROOT).as_posix()
    old_text = git_show(rel)
    if old_text is None:
        return False
    expected: dict[str, dict[str, float]] = {}
    for bone, channels in socket_positions(old_text).items():
        expected[bone] = {k: v * METER for k, v in channels.items()}

    text = path.read_text()
    cur = socket_positions(text)
    rx = cur.get("Weapon_R_Bone", {}).get("m_LocalPosition.x")
    if rx is not None and abs(rx - BIND_X) > 0.002:
        return False

    dirty = False
    blocks = text.split("  - serializedVersion: 2\n")
    new_blocks: list[str] = []
    for block in blocks:
        path_m = re.search(r"path: [^\n]*(Weapon_[LR]_Bone)", block)
        attr_m = re.search(r"attribute: (m_LocalPosition\.[xyz])", block)
        if (
            path_m
            and attr_m
            and path_m.group(1) in expected
            and attr_m.group(1) in expected[path_m.group(1)]
            and is_constant_position_block(block)
        ):
            target = expected[path_m.group(1)][attr_m.group(1)]

            def repl(m: re.Match[str]) -> str:
                return f"\n        value: {target}"

            new_block, n = re.subn(
                r"\n        value: [^\n]+",
                repl,
                block,
                count=1,
            )
            if n:
                dirty = True
                block = new_block
        new_blocks.append(block)

    if not dirty:
        return False
    path.write_text("  - serializedVersion: 2\n".join(new_blocks))
    return True


def main() -> int:
    clip_dir = ROOT / "l2-unity/Assets/Resources/Data/Animations/Orc/MOrc/Clips"
    fixed = 0
    for path in sorted(clip_dir.glob("*.anim")):
        if repair_file(path):
            fixed += 1
            print("restored", path.name)
    print(f"restored {fixed} MOrc clips")
    return 0


if __name__ == "__main__":
    sys.exit(main())