#!/usr/bin/env python3
"""CI guard: Skillgrp_Supplement vs authority; Skillgrp_Classic stays deleted (#3140 PR 3)."""

from __future__ import annotations

import argparse
import subprocess
import sys
from pathlib import Path

from c6_parity_classic_audit_grep_excludes import CLASSIC_RUNTIME_AUDIT_3140_GREP_EXCLUDES

REPO = Path(__file__).resolve().parents[1]
FORBIDDEN = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Skillgrp_Classic.txt"
EXCLUDE_GREP = (
    ":(exclude)scripts/check_skillgrp_c6_parity.py",
    ":(exclude)scripts/gen_skillgrp_supplement.py",
    ":(exclude)l2-unity/Assets/Editor/EditModeTests/SkillNameSkillgrpC6Parity3140EditModeTests.cs",
    ":(exclude)Docs/interlude-whitelist/removed.tsv",
    *CLASSIC_RUNTIME_AUDIT_3140_GREP_EXCLUDES,
)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    if not args.check:
        args.check = True

    failures = 0

    supplement_check = subprocess.run(
        [sys.executable, str(REPO / "scripts/gen_skillgrp_supplement.py"), "--check"],
        cwd=REPO,
        capture_output=True,
        text=True,
    )
    if supplement_check.returncode != 0:
        print(supplement_check.stdout + supplement_check.stderr, file=sys.stderr)
        failures += 1
    else:
        print(supplement_check.stdout.strip())

    if FORBIDDEN.is_file():
        print(f"forbidden Skillgrp_Classic runtime table still present: {FORBIDDEN}", file=sys.stderr)
        failures += 1
    meta = FORBIDDEN.with_suffix(FORBIDDEN.suffix + ".meta")
    if meta.is_file():
        print(f"forbidden Skillgrp_Classic meta still present: {meta}", file=sys.stderr)
        failures += 1

    grep = subprocess.run(
        [
            "git",
            "grep",
            "-n",
            "Skillgrp_Classic",
            "--",
            "l2-unity/Assets",
            "scripts",
            "tools/interlude-extract/build_icon_index.py",
            *EXCLUDE_GREP,
        ],
        cwd=REPO,
        capture_output=True,
        text=True,
    )
    if grep.returncode == 0:
        print("Skillgrp_Classic must not be referenced:\n" + grep.stdout, file=sys.stderr)
        failures += 1
    elif grep.returncode not in (0, 1):
        print("git grep Skillgrp_Classic failed: " + (grep.stderr or grep.stdout), file=sys.stderr)
        failures += 1

    if failures:
        return 1
    print("ok: skillgrp supplement parity; Skillgrp_Classic absent")
    return 0


if __name__ == "__main__":
    sys.exit(main())