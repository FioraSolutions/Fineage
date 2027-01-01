#!/usr/bin/env python3
"""CI guard: runtime skillname-e.tsv matches interlude-ref; Classic tables stay deleted (#3140 PR 3)."""

from __future__ import annotations

import argparse
import subprocess
import sys
from pathlib import Path

from c6_parity_classic_audit_grep_excludes import CLASSIC_RUNTIME_AUDIT_3140_GREP_EXCLUDES

REPO = Path(__file__).resolve().parents[1]
REF_TSV = REPO / "l2-unity/docs/interlude-ref/dats/skillname-e.tsv"
RUNTIME_TSV = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/skillname-e.tsv"
FORBIDDEN = (
    REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/SkillName_Classic-eu.txt",
    REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Skillname_interlude-e.txt",
)
EXCLUDE_GREP = (
    ":(exclude)scripts/check_skillname_c6_parity.py",
    ":(exclude)l2-unity/Assets/Editor/EditModeTests/SkillNameSkillgrpC6Parity3140EditModeTests.cs",
    *CLASSIC_RUNTIME_AUDIT_3140_GREP_EXCLUDES,
)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    if not args.check:
        args.check = True

    failures = 0
    if not REF_TSV.is_file():
        print(f"missing reference skillname table: {REF_TSV}", file=sys.stderr)
        failures += 1
    if not RUNTIME_TSV.is_file():
        print(f"missing runtime skillname table: {RUNTIME_TSV}", file=sys.stderr)
        failures += 1
    if failures:
        return 1

    if REF_TSV.read_bytes() != RUNTIME_TSV.read_bytes():
        print(
            "skillname-e.tsv drift: StreamingAssets copy must match "
            "l2-unity/docs/interlude-ref/dats/skillname-e.tsv byte-for-byte",
            file=sys.stderr,
        )
        failures += 1

    for path in FORBIDDEN:
        if path.is_file():
            print(f"forbidden Classic runtime skillname still present: {path}", file=sys.stderr)
            failures += 1
        meta = path.with_suffix(path.suffix + ".meta")
        if meta.is_file():
            print(f"forbidden Classic runtime skillname meta still present: {meta}", file=sys.stderr)
            failures += 1

    for needle in ("SkillName_Classic", "Skillname_interlude"):
        grep = subprocess.run(
            [
                "git",
                "grep",
                "-n",
                needle,
                "--",
                "l2-unity/Assets",
                "scripts",
                *EXCLUDE_GREP,
            ],
            cwd=REPO,
            capture_output=True,
            text=True,
        )
        if grep.returncode == 0:
            print(f"{needle} must not be referenced:\n" + grep.stdout, file=sys.stderr)
            failures += 1
        elif grep.returncode not in (0, 1):
            print(f"git grep {needle} failed: " + (grep.stderr or grep.stdout), file=sys.stderr)
            failures += 1

    if failures:
        return 1
    print("ok: skillname-e.tsv parity; Classic skillname assets absent")
    return 0


if __name__ == "__main__":
    sys.exit(main())