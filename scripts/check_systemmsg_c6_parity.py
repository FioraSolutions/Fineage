#!/usr/bin/env python3
"""CI guard: runtime systemmsg-e.tsv matches interlude-ref; Classic table stays deleted (#3140 PR 1b)."""

from __future__ import annotations

import argparse
import subprocess
import sys
from pathlib import Path

from c6_parity_classic_audit_grep_excludes import CLASSIC_RUNTIME_AUDIT_3140_GREP_EXCLUDES

REPO = Path(__file__).resolve().parents[1]
REF_TSV = REPO / "l2-unity/docs/interlude-ref/dats/systemmsg-e.tsv"
RUNTIME_TSV = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/systemmsg-e.tsv"
FORBIDDEN = (REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/SystemMsg_Classic-eu.txt",)
EXCLUDE_GREP = (
    ":(exclude)scripts/check_systemmsg_c6_parity.py",
    ":(exclude)l2-unity/Assets/Editor/EditModeTests/SystemMsgC6Parity3140EditModeTests.cs",
    *CLASSIC_RUNTIME_AUDIT_3140_GREP_EXCLUDES,
)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--check",
        action="store_true",
        help="exit 1 when parity or absence checks fail (default when no other flag)",
    )
    args = parser.parse_args()
    if not args.check:
        args.check = True

    failures = 0
    if not REF_TSV.is_file():
        print(f"missing reference systemmsg table: {REF_TSV}", file=sys.stderr)
        failures += 1
    if not RUNTIME_TSV.is_file():
        print(f"missing runtime systemmsg table: {RUNTIME_TSV}", file=sys.stderr)
        failures += 1
    if failures:
        return 1

    if REF_TSV.read_bytes() != RUNTIME_TSV.read_bytes():
        print(
            "systemmsg-e.tsv drift: StreamingAssets copy must match "
            "l2-unity/docs/interlude-ref/dats/systemmsg-e.tsv byte-for-byte",
            file=sys.stderr,
        )
        failures += 1

    for path in FORBIDDEN:
        if path.is_file():
            print(f"forbidden Classic runtime table still present: {path}", file=sys.stderr)
            failures += 1
        meta = path.with_suffix(path.suffix + ".meta")
        if meta.is_file():
            print(f"forbidden Classic runtime table meta still present: {meta}", file=sys.stderr)
            failures += 1

    grep = subprocess.run(
        [
            "git",
            "grep",
            "-n",
            "SystemMsg_Classic",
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
        print(
            "SystemMsg_Classic must not be referenced in the repository:\n" + grep.stdout,
            file=sys.stderr,
        )
        failures += 1
    elif grep.returncode not in (0, 1):
        print("git grep SystemMsg_Classic failed: " + (grep.stderr or grep.stdout), file=sys.stderr)
        failures += 1

    if failures:
        return 1
    print("ok: systemmsg-e.tsv parity; SystemMsg_Classic-eu absent; no SystemMsg_Classic references")
    return 0


if __name__ == "__main__":
    sys.exit(main())