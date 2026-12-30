#!/usr/bin/env python3
"""CI guard: Interlude npcgrp coverage in Classic + pending import staging file.

Source of truth: l2-unity/docs/interlude-ref/dats/npcgrp.tsv (decrypted Interlude C6 npcgrp.dat).
Runtime: Npcgrp_Classic.txt (loaded by the client) and Npcgrp_Interlude_pending_import.txt (same row
format; not loaded until mesh packages are imported and rows are promoted into Classic).

--check exits 1 when:
  - any Interlude npc id is missing from Classic ∪ pending
  - any Classic row has a different mesh_name than Interlude
  - pending rows differ from the Interlude dat for any field this pipeline writes

Class_name mismatches on Classic rows are printed but do not fail --check.
"""
from __future__ import annotations

import argparse
import os
import re
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import append_interlude_npcgrp as append  # noqa: E402

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "l2-unity")
DATS = os.path.join(ROOT, "docs", "interlude-ref", "dats", "npcgrp.tsv")
GRP = append.GRP
PENDING = append.PENDING

NPC_ID = re.compile(r"\tnpc_id=(\d+)")
CLS = re.compile(r"\tclass_name=\[(.*?)\]")
MESH = re.compile(r"\tmesh_name=\[(.*?)\]")


def interlude_rows(path: str) -> dict[str, tuple[str, str]]:
    with open(path, encoding="utf-8") as f:
        lines = f.readlines()
    out: dict[str, tuple[str, str]] = {}
    for line in lines[1:]:
        if not line.strip():
            continue
        cols = line.rstrip("\n").split("\t")
        if len(cols) < 3:
            continue
        mesh = cols[2] if cols[2] else "None"
        out[cols[0]] = (cols[1], mesh)
    return out


def classic_rows(path: str) -> dict[str, tuple[str, str]]:
    if not os.path.isfile(path):
        return {}
    out: dict[str, tuple[str, str]] = {}
    with open(path, encoding="utf-8") as f:
        for line in f:
            m = NPC_ID.search(line)
            if not m:
                continue
            nid = m.group(1)
            cls_m = CLS.search(line)
            mesh_m = MESH.search(line)
            if not cls_m or not mesh_m:
                raise SystemExit(f"malformed row for npc_id={nid} in {path}")
            out[nid] = (cls_m.group(1), mesh_m.group(1))
    return out


def interlude_grp_lines() -> dict[str, str]:
    rows = {r[0]: append.grp_line(r) for r in append.tsv(DATS)}
    return rows


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--check", action="store_true", help="exit 1 when coverage or mesh parity fails")
    args = ap.parse_args()

    if not os.path.isfile(DATS):
        print(f"ERROR missing Interlude reference: {DATS}", file=sys.stderr)
        return 1
    if not os.path.isfile(GRP):
        print(f"ERROR missing runtime table: {GRP}", file=sys.stderr)
        return 1

    interlude = interlude_rows(DATS)
    classic = classic_rows(GRP)
    pending = classic_rows(PENDING)
    union = dict(pending)
    union.update(classic)

    missing = sorted(set(interlude) - set(union), key=int)
    mesh_diffs: list[tuple[str, str, str]] = []
    class_diffs: list[tuple[str, str, str]] = []
    pending_drift: list[str] = []

    expected_pending = interlude_grp_lines()
    for nid, line in pending.items():
        exp = expected_pending.get(nid)
        if exp is None:
            pending_drift.append(f"{nid}: not in Interlude npcgrp.tsv")
        elif exp != _read_line_for_id(PENDING, nid):
            pending_drift.append(f"{nid}: row differs from Interlude dat export")

    for nid in sorted(set(interlude) & set(classic), key=int):
        c_cls, c_mesh = classic[nid]
        i_cls, i_mesh = interlude[nid]
        if c_mesh != i_mesh:
            mesh_diffs.append((nid, c_mesh, i_mesh))
        if c_cls != i_cls:
            class_diffs.append((nid, c_cls, i_cls))

    if missing:
        print(f"missing Interlude npc ids in Classic ∪ pending: {len(missing)}", file=sys.stderr)
        for nid in missing[:20]:
            print(f"  {nid}", file=sys.stderr)

    if mesh_diffs:
        print(f"Npcgrp_Classic mesh_name differs from Interlude npcgrp: {len(mesh_diffs)}", file=sys.stderr)
        for nid, cur, exp in mesh_diffs[:20]:
            print(f"  {nid}: classic={cur!r} interlude={exp!r}", file=sys.stderr)

    if pending_drift:
        print(f"Npcgrp_Interlude_pending_import.txt drift: {len(pending_drift)}", file=sys.stderr)
        for msg in pending_drift[:20]:
            print(f"  {msg}", file=sys.stderr)

    if class_diffs:
        print(f"class_name differs on Classic rows (informational): {len(class_diffs)}")
        for nid, cur, exp in class_diffs:
            print(f"  {nid}: classic={cur!r} interlude={exp!r}")

    ok = not missing and not mesh_diffs and not pending_drift
    if args.check:
        if ok:
            print(
                f"ok: {len(interlude)} Interlude ids covered "
                f"(classic={len(classic)} pending={len(pending)}); "
                f"Classic mesh parity; {len(class_diffs)} known class_name deltas"
            )
        return 0 if ok else 1

    return 0 if ok else 1


def _read_line_for_id(path: str, npc_id: str) -> str | None:
    needle = "\tnpc_id=" + npc_id + "\t"
    with open(path, encoding="utf-8") as f:
        for line in f:
            if needle in line:
                return line.rstrip("\n")
    return None


if __name__ == "__main__":
    sys.exit(main())