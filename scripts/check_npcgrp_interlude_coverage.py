#!/usr/bin/env python3
"""CI guard: every Interlude npcgrp id is in Npcgrp_Classic.txt and mesh/class_name match retail.

Source of truth: l2-unity/docs/interlude-ref/dats/npcgrp.tsv (decrypted Interlude C6 npcgrp.dat).
Runtime table: Npcgrp_Classic.txt (Classic export + Interlude gaps filled by append_interlude_npcgrp.py).

--check exits 1 when:
  - any Interlude npc id is missing from Npcgrp_Classic.txt
  - any shared id has a different mesh_name than Interlude

Class_name mismatches on shared ids are printed but do not fail --check (Classic/Interlude id collisions
with the same mesh; see Ue2NpcDrawScale and NpcgrpInterludeCoverage3027EditModeTests).
"""
from __future__ import annotations

import argparse
import os
import re
import sys

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "l2-unity")
DATS = os.path.join(ROOT, "docs", "interlude-ref", "dats", "npcgrp.tsv")
GRP = os.path.join(ROOT, "Assets", "StreamingAssets", "Data", "Meta", "Npcgrp_Classic.txt")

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
                raise SystemExit(f"malformed Npcgrp_Classic row for npc_id={nid}")
            out[nid] = (cls_m.group(1), mesh_m.group(1))
    return out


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

    missing = sorted(set(interlude) - set(classic), key=int)
    mesh_diffs: list[tuple[str, str, str]] = []
    class_diffs: list[tuple[str, str, str]] = []

    for nid in sorted(set(interlude) & set(classic), key=int):
        c_cls, c_mesh = classic[nid]
        i_cls, i_mesh = interlude[nid]
        if c_mesh != i_mesh:
            mesh_diffs.append((nid, c_mesh, i_mesh))
        if c_cls != i_cls:
            class_diffs.append((nid, c_cls, i_cls))

    if missing:
        print(f"missing Interlude npc ids in Npcgrp_Classic.txt: {len(missing)}", file=sys.stderr)
        for nid in missing[:20]:
            print(f"  {nid}", file=sys.stderr)
        if len(missing) > 20:
            print(f"  ... and {len(missing) - 20} more", file=sys.stderr)

    if mesh_diffs:
        print(f"mesh_name differs from Interlude npcgrp: {len(mesh_diffs)}", file=sys.stderr)
        for nid, cur, exp in mesh_diffs[:20]:
            print(f"  {nid}: classic={cur!r} interlude={exp!r}", file=sys.stderr)

    if class_diffs:
        print(f"class_name differs from Interlude npcgrp (informational): {len(class_diffs)}")
        for nid, cur, exp in class_diffs:
            print(f"  {nid}: classic={cur!r} interlude={exp!r}")

    ok = not missing and not mesh_diffs
    if args.check:
        if ok:
            print(
                f"ok: {len(interlude)} Interlude npcgrp ids in Npcgrp_Classic.txt; "
                f"mesh parity on all shared ids; {len(class_diffs)} known class_name deltas"
            )
        return 0 if ok else 1

    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())