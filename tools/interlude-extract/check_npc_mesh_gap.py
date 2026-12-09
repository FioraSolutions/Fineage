#!/usr/bin/env python3
"""NPC/monster mesh gap per animation package, against the Interlude originals.

`Npcgrp_Classic.txt` is the base table the client loads (see issue #2032), so it names meshes
that only later chronicles shipped. Those must never be counted as "missing Interlude mesh":
the original animation package is the authority for what exists. A mesh the table names but
the original package does not export is reported as `not-in-original` with the package it
claims and every npc id referencing it — never silently dropped and never substituted.

  python3 tools/interlude-extract/check_npc_mesh_gap.py                 # every package
  python3 tools/interlude-extract/check_npc_mesh_gap.py -p LineageNpcsEV
  python3 tools/interlude-extract/check_npc_mesh_gap.py --tsv

Columns: package, mesh, state, npc_ids
  state = ok | missing | not-in-original
"""
from __future__ import annotations

import argparse
import csv
import re
import sys
from collections import defaultdict
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
META = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta"
ANIM = REPO / "l2-unity/Assets/Resources/Data/Animations"
CLIENT = REPO / "ref/l2-interlude-client/Lineage II/animations"
EXPORTS = REPO / "l2-unity/Docs/interlude-ref/packages"
TABLE = META / "Npcgrp_Classic.txt"


def original_objects() -> dict[str, set[str]]:
    """package stem (lower) -> every object name the original package exports."""
    out: dict[str, set[str]] = defaultdict(set)
    for part in sorted(EXPORTS.glob("exports.part*.tsv")):
        with part.open(encoding="utf-8", errors="replace") as handle:
            for row in csv.DictReader(handle, delimiter="\t"):
                name = row.get("file") or ""
                if name.lower().endswith((".ukx", ".usk")):
                    out[Path(name).stem.lower()].add((row.get("object") or "").lower())
    return out


def mesh_on_disk() -> set[tuple[str, str]]:
    have: set[tuple[str, str]] = set()
    for package in ANIM.iterdir() if ANIM.is_dir() else []:
        if not package.is_dir():
            continue
        for mesh in package.iterdir():
            if not mesh.is_dir():
                continue
            # Two layouts exist: <pkg>/<mesh>/<mesh>.fbx and <pkg>/<mesh>/Model/<mesh>.fbx.
            if (mesh / f"{mesh.name}.fbx").is_file() or (mesh / "Model" / f"{mesh.name}.fbx").is_file():
                have.add((package.name.lower(), mesh.name.lower()))
    return have


def table_refs() -> dict[tuple[str, str], set[int]]:
    refs: dict[tuple[str, str], set[int]] = defaultdict(set)
    if not TABLE.is_file():
        print(f"ERROR node table missing: {TABLE}", file=sys.stderr)
        return refs
    mesh_re = re.compile(r"mesh_name=\{\[\s*([^\]]+?)\s*\]\}|mesh_name=\[([^\]]+)\]")
    id_re = re.compile(r"npc_id=(\d+)")
    for line in TABLE.read_text(encoding="utf-8", errors="replace").splitlines():
        match = mesh_re.search(line)
        if not match:
            continue
        full = (match.group(1) or match.group(2)).strip()
        if "." not in full:
            continue
        package, mesh = full.split(".")[0], full.split(".")[-1]
        npc = id_re.search(line)
        refs[(package.lower(), mesh.lower())].add(int(npc.group(1)) if npc else 0)
    return refs


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("-p", "--package", action="append", default=None, help="limit to an animation package")
    ap.add_argument("--tsv", action="store_true", help="emit TSV instead of a summary")
    args = ap.parse_args(argv)

    originals = original_objects()
    if not originals:
        print(f"ERROR no original package catalog under {EXPORTS}", file=sys.stderr)
        return 2
    have = mesh_on_disk()
    wanted = {p.lower() for p in args.package} if args.package else None

    summary: dict[str, dict[str, int]] = defaultdict(lambda: defaultdict(int))
    rows: list[tuple[str, str, str, str]] = []
    for (package, mesh), npc_ids in sorted(table_refs().items()):
        if wanted and package not in wanted:
            continue
        ids = ",".join(str(i) for i in sorted(npc_ids) if i)
        if package not in originals:
            state = "not-in-original"
        elif mesh not in originals[package]:
            state = "not-in-original"
        elif (package, mesh) in have:
            state = "ok"
        else:
            state = "missing"
        summary[package][state] += 1
        rows.append((package, mesh, state, ids))

    if args.tsv:
        for row in rows:
            print("\t".join(row))
        return 0

    print(f"{'package':26s} {'ok':>5s} {'missing':>8s} {'not-in-orig':>12s}")
    for package in sorted(summary):
        s = summary[package]
        print(f"{package:26s} {s['ok']:5d} {s['missing']:8d} {s['not-in-original']:12d}")
    gaps = [r for r in rows if r[2] == "missing"]
    if gaps:
        print(f"\nmissing in the original package, referenced by npcgrp ({len(gaps)}):")
        for package, mesh, _state, ids in gaps:
            print(f"  {package}.{mesh}\tnpc ids {ids or '(none)'}")
    absent = [r for r in rows if r[2] == "not-in-original"]
    if absent:
        print(f"\nnot in the original package (Classic base, issue #2032) — {len(absent)}:")
        for package, mesh, _state, ids in absent:
            print(f"  {package}.{mesh}\tnpc ids {ids or '(none)'}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
