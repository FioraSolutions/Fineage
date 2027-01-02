#!/usr/bin/env python3
"""Maintain Skillgrp_Supplement.txt for Interlude-only skillgrp non-visual columns (#3140).

Authority: ``l2-unity/docs/interlude-ref/dats/skillgrp-supplement.txt`` (Classic row format).
Runtime: ``StreamingAssets/Data/Meta/Skillgrp_Supplement.txt`` (byte-identical).

``--from-classic`` rebuilds authority from ``Skillgrp_Classic.txt`` filtered to Interlude
``skillgrp.tsv`` keys (migration / recovery only). Day-to-day CI uses ``--check``.
"""
from __future__ import annotations

import argparse
import re
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
REF_GRP = REPO / "l2-unity/docs/interlude-ref/dats/skillgrp.tsv"
AUTHORITY = REPO / "l2-unity/docs/interlude-ref/dats/skillgrp-supplement.txt"
CLASSIC = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Skillgrp_Classic.txt"
RUNTIME = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Skillgrp_Supplement.txt"
SKILL_ID = re.compile(r"\tskill_id=(\d+)")
SKILL_LEVEL = re.compile(r"\tskill_level=(\d+)")


def interlude_keys() -> set[tuple[str, str]]:
    keys: set[tuple[str, str]] = set()
    with REF_GRP.open(encoding="utf-8") as f:
        next(f, None)
        for line in f:
            if not line.strip():
                continue
            cols = line.split("\t", 2)
            if len(cols) >= 2:
                keys.add((cols[0], cols[1]))
    return keys


def filter_classic_to_interlude() -> str:
    if not CLASSIC.is_file():
        raise SystemExit(f"missing Classic skillgrp for --from-classic: {CLASSIC}")
    keys = interlude_keys()
    kept: list[str] = []
    for line in CLASSIC.read_text(encoding="utf-8").splitlines():
        m_id, m_lv = SKILL_ID.search(line), SKILL_LEVEL.search(line)
        if not m_id or not m_lv:
            continue
        if (m_id.group(1), m_lv.group(1)) in keys:
            kept.append(line)
    return "\n".join(kept) + ("\n" if kept else "")


def keys_in_supplement(text: str) -> set[tuple[str, str]]:
    found: set[tuple[str, str]] = set()
    for line in text.splitlines():
        m_id, m_lv = SKILL_ID.search(line), SKILL_LEVEL.search(line)
        if m_id and m_lv:
            found.add((m_id.group(1), m_lv.group(1)))
    return found


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--check",
        action="store_true",
        help="exit 1 when runtime supplement drifts from authority or keys leave Interlude",
    )
    parser.add_argument(
        "--from-classic",
        action="store_true",
        help="rebuild authority (+ runtime) from Skillgrp_Classic filtered to Interlude keys",
    )
    parser.add_argument(
        "--write",
        action="store_true",
        help="copy authority supplement to StreamingAssets runtime path",
    )
    args = parser.parse_args()

    if args.from_classic:
        payload = filter_classic_to_interlude()
        AUTHORITY.parent.mkdir(parents=True, exist_ok=True)
        AUTHORITY.write_text(payload, encoding="utf-8", newline="\n")
        RUNTIME.parent.mkdir(parents=True, exist_ok=True)
        RUNTIME.write_text(payload, encoding="utf-8", newline="\n")
        print(f"wrote authority + runtime skillgrp supplement ({len(payload.splitlines())} rows)")
        return 0

    if args.check:
        failures = 0
        if not AUTHORITY.is_file():
            print(f"missing authority skillgrp supplement: {AUTHORITY}", file=sys.stderr)
            failures += 1
        if not RUNTIME.is_file():
            print(f"missing runtime skillgrp supplement: {RUNTIME}", file=sys.stderr)
            failures += 1
        if failures:
            return 1
        if AUTHORITY.read_bytes() != RUNTIME.read_bytes():
            print(
                "skillgrp-supplement drift: StreamingAssets must match "
                "docs/interlude-ref/dats/skillgrp-supplement.txt byte-for-byte",
                file=sys.stderr,
            )
            failures += 1
        allowed = interlude_keys()
        extra = keys_in_supplement(RUNTIME.read_text(encoding="utf-8")) - allowed
        if extra:
            sample = sorted(extra)[:5]
            print(
                f"skillgrp supplement contains {len(extra)} (skill_id, level) absent from "
                f"Interlude skillgrp.tsv; e.g. {sample}",
                file=sys.stderr,
            )
            failures += 1
        if failures:
            return 1
        print(
            "ok: skillgrp supplement parity; "
            f"{len(keys_in_supplement(RUNTIME.read_text(encoding='utf-8')))} rows within Interlude keys"
        )
        return 0

    if args.write or not args.check:
        if not AUTHORITY.is_file():
            print(f"missing authority to copy: {AUTHORITY}", file=sys.stderr)
            return 1
        RUNTIME.parent.mkdir(parents=True, exist_ok=True)
        RUNTIME.write_bytes(AUTHORITY.read_bytes())
        print(f"copied skillgrp supplement to {RUNTIME}")
        return 0

    return 0


if __name__ == "__main__":
    sys.exit(main())