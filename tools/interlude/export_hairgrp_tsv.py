#!/usr/bin/env python3
"""Decode retail Interlude hairgrp.dat (15 rows x 30 int32 = 15 (ah, bh) pairs/race)
into clean TSV tables without the legacy 4-byte DDF shift.
"""
from __future__ import annotations

import argparse
import struct
from pathlib import Path

RACES = [
    "MFighter",
    "FFighter",
    "MDarkElf",
    "FDarkElf",
    "MDwarf",
    "FDwarf",
    "MElf",
    "FElf",
    "MMagic",
    "FMagic",
    "MOrc",
    "FOrc",
    "MShaman",
    "FShaman",
    "Reserved14",
]

ROW_BYTES = 120
INTS_PER_ROW = 30
STYLES_PER_ROW = 15


def decode_hairgrp(raw: bytes) -> list[tuple[str, list[tuple[int, int]]]]:
    if len(raw) < len(RACES) * ROW_BYTES:
        raise ValueError(f"hairgrp.dat too short: {len(raw)} bytes")
    rows = []
    for r, race in enumerate(RACES):
        vals = struct.unpack_from(f"<{INTS_PER_ROW}i", raw, r * ROW_BYTES)
        pairs = [(vals[i * 2], vals[i * 2 + 1]) for i in range(STYLES_PER_ROW)]
        rows.append((race, pairs))
    return rows


def format_tsv(rows: list[tuple[str, list[tuple[int, int]]]]) -> str:
    header = ["race"]
    for s in range(STYLES_PER_ROW):
        header.append(f"s{s}_ah")
        header.append(f"s{s}_bh")
    lines = ["\t".join(header)]
    for race, pairs in rows:
        cols = [race]
        for a, b in pairs:
            cols.append(str(a))
            cols.append(str(b))
        lines.append("\t".join(cols))
    return "\n".join(lines) + "\n"


def main() -> None:
    repo = Path(__file__).resolve().parents[2]
    ap = argparse.ArgumentParser()
    ap.add_argument(
        "--dat",
        type=Path,
        default=Path.home() / "Projects/Fineage-ref-extracted/dat/decrypted/hairgrp.dat",
    )
    ap.add_argument(
        "--docs-out",
        type=Path,
        default=repo / "l2-unity/docs/interlude-ref/dats/hairgrp.tsv",
    )
    ap.add_argument(
        "--resources-out",
        type=Path,
        default=repo / "l2-unity/Assets/Resources/Data/Animations/hairgrp.txt",
    )
    args = ap.parse_args()

    raw = args.dat.read_bytes()
    rows = decode_hairgrp(raw)
    tsv = format_tsv(rows)

    args.docs_out.parent.mkdir(parents=True, exist_ok=True)
    args.docs_out.write_text(tsv, encoding="utf-8")
    args.resources_out.parent.mkdir(parents=True, exist_ok=True)
    args.resources_out.write_text(tsv, encoding="utf-8")
    print(f"Wrote {len(rows)} rows -> {args.docs_out} and {args.resources_out}")


if __name__ == "__main__":
    main()
