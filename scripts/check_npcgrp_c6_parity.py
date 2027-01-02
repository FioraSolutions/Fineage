#!/usr/bin/env python3
"""CI guard: Npcgrp.txt runtime authority sync; Npcgrp_Classic ban (#3140 PR 4)."""

from __future__ import annotations

import argparse
import subprocess
import sys
from pathlib import Path

from c6_parity_classic_audit_grep_excludes import CLASSIC_RUNTIME_AUDIT_3140_GREP_EXCLUDES

REPO = Path(__file__).resolve().parents[1]
FORBIDDEN = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Npcgrp_Classic.txt"
EXCLUDE_GREP = (
    ":(exclude)scripts/check_npcgrp_c6_parity.py",
    ":(exclude)scripts/sync_npcgrp_runtime.py",
    ":(exclude)l2-unity/Assets/Editor/EditModeTests/NpcgrpC6Parity3140EditModeTests.cs",
    ":(exclude)Docs/architecture/duplicate-paths.md",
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

    sync = subprocess.run(
        [sys.executable, str(REPO / "scripts/sync_npcgrp_runtime.py"), "--check"],
        cwd=REPO,
        capture_output=True,
        text=True,
    )
    if sync.returncode != 0:
        print(sync.stdout + sync.stderr, file=sys.stderr)
        failures += 1
    else:
        print(sync.stdout.strip())

    if FORBIDDEN.is_file():
        print(f"forbidden Classic npcgrp runtime table still present: {FORBIDDEN}", file=sys.stderr)
        failures += 1
    meta = FORBIDDEN.with_suffix(FORBIDDEN.suffix + ".meta")
    if meta.is_file():
        print(f"forbidden Classic npcgrp meta still present: {meta}", file=sys.stderr)
        failures += 1

    grep = subprocess.run(
        [
            "git",
            "grep",
            "-n",
            "Npcgrp_Classic",
            "--",
            "l2-unity/Assets",
            "scripts",
            "tools",
            *EXCLUDE_GREP,
        ],
        cwd=REPO,
        capture_output=True,
        text=True,
    )
    if grep.returncode == 0:
        print("Npcgrp_Classic must not be referenced:\n" + grep.stdout, file=sys.stderr)
        failures += 1
    elif grep.returncode not in (0, 1):
        print("git grep Npcgrp_Classic failed: " + (grep.stderr or grep.stdout), file=sys.stderr)
        failures += 1

    if failures:
        return 1
    print("ok: Npcgrp.txt authority parity; Npcgrp_Classic absent")
    return 0


if __name__ == "__main__":
    sys.exit(main())