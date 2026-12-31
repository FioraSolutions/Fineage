#!/usr/bin/env python3
"""Maintain runtime Npcgrp.txt: Interlude C6 npcgrp + Classic row format, no later-chronicle-only NPCs (#3140).

Authority: ``l2-unity/docs/interlude-ref/dats/npcgrp-runtime.txt``
Runtime: ``StreamingAssets/Data/Meta/Npcgrp.txt``

Rows whose npc_id is absent from ``npcgrp.tsv`` are dropped (later-chronicle extras).
Interlude ids must still be covered via ``append_interlude_npcgrp`` / ``reconcile_npcgrp_interlude``
before pruning; CI ``check_npcgrp_interlude_coverage.py`` enforces mesh parity.

``--prune-write`` rebuilds runtime + authority from ``Npcgrp_Classic.txt`` (migration only).
``--check`` byte-parity runtime vs authority.
``--write`` copies authority → runtime.
"""
from __future__ import annotations

import argparse
import re
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
REF_TSV = REPO / "l2-unity/docs/interlude-ref/dats/npcgrp.tsv"
AUTHORITY = REPO / "l2-unity/docs/interlude-ref/dats/npcgrp-runtime.txt"
CLASSIC_LEGACY = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Npcgrp_Classic.txt"
RUNTIME = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Npcgrp.txt"
NPC_ID = re.compile(r"\tnpc_id=(\d+)")


def interlude_ids() -> set[str]:
    ids: set[str] = set()
    with REF_TSV.open(encoding="utf-8") as f:
        next(f, None)
        for line in f:
            if line.strip():
                ids.add(line.split("\t", 1)[0])
    return ids


def prune_source_text(text: str) -> str:
    allowed = interlude_ids()
    kept: list[str] = []
    for line in text.splitlines():
        if not line.strip():
            continue
        m = NPC_ID.search(line)
        if m and m.group(1) not in allowed:
            continue
        kept.append(line)
    return "\n".join(kept) + ("\n" if kept else "")


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--prune-write",
        action="store_true",
        help="prune legacy Npcgrp_Classic.txt to authority + runtime (migration)",
    )
    parser.add_argument("--check", action="store_true")
    parser.add_argument("--write", action="store_true", help="copy authority to runtime")
    args = parser.parse_args()

    if args.prune_write:
        src = CLASSIC_LEGACY if CLASSIC_LEGACY.is_file() else RUNTIME
        if not src.is_file():
            print(f"missing npcgrp source for prune: {src}", file=sys.stderr)
            return 1
        payload = prune_source_text(src.read_text(encoding="utf-8"))
        AUTHORITY.parent.mkdir(parents=True, exist_ok=True)
        AUTHORITY.write_text(payload, encoding="utf-8", newline="\n")
        RUNTIME.parent.mkdir(parents=True, exist_ok=True)
        RUNTIME.write_text(payload, encoding="utf-8", newline="\n")
        print(f"pruned npcgrp runtime ({len(payload.splitlines())} rows) from {src.name}")
        return 0

    if args.check:
        if not AUTHORITY.is_file():
            print(f"missing authority npcgrp runtime: {AUTHORITY}", file=sys.stderr)
            return 1
        if not RUNTIME.is_file():
            print(f"missing runtime npcgrp table: {RUNTIME}", file=sys.stderr)
            return 1
        if AUTHORITY.read_bytes() != RUNTIME.read_bytes():
            print(
                "npcgrp-runtime drift: StreamingAssets Npcgrp.txt must match "
                "docs/interlude-ref/dats/npcgrp-runtime.txt byte-for-byte",
                file=sys.stderr,
            )
            return 1
        print(f"ok: npcgrp runtime parity ({len(RUNTIME.read_text().splitlines())} rows)")
        return 0

    if args.write or not args.check:
        if not AUTHORITY.is_file():
            print(f"missing authority to copy: {AUTHORITY}", file=sys.stderr)
            return 1
        RUNTIME.parent.mkdir(parents=True, exist_ok=True)
        RUNTIME.write_bytes(AUTHORITY.read_bytes())
        print(f"copied npcgrp authority to {RUNTIME}")
        return 0

    return 0


if __name__ == "__main__":
    sys.exit(main())