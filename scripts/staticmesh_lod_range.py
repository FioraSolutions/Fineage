#!/usr/bin/env python3
"""Validate committed per-mesh LodRange01/LodRange02 index (Refs #1692).

The table is sparse: only meshes with authored LodRange values from client .usx need rows.
Regenerate on a Mac with the client mounted:

  java ExportStaticMeshLodRange ...   # future extractor; until then edit rows by hand

  python3 scripts/staticmesh_lod_range.py          # check committed TSV
  python3 scripts/staticmesh_lod_range.py --write  # no-op rewrite of current file
"""
from __future__ import annotations

import argparse
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "l2-unity", "Assets", "StreamingAssets", "Data", "Meta", "World", "ue2-staticmesh-lod-range.tsv")
HEADER = "mesh\tlodRange01\tlodRange02"
_FLOAT = re.compile(r"^-?\d+(\.\d+)?([eE][+-]?\d+)?$")


def parse_body(path: str) -> list[str]:
    if not os.path.isfile(path):
        raise SystemExit("missing committed TSV: " + path)
    rows: list[str] = [HEADER]
    with open(path, encoding="utf-8") as handle:
        header = handle.readline().rstrip("\n")
        if header != HEADER:
            raise SystemExit(path + ": unexpected header: " + header)
        for n, raw in enumerate(handle, 2):
            line = raw.rstrip("\n")
            if not line or line.startswith("#"):
                continue
            cells = line.split("\t")
            if len(cells) != 3:
                raise SystemExit("%s:%d expected 3 columns: %s" % (path, n, line))
            mesh = cells[0].strip()
            if not mesh:
                raise SystemExit("%s:%d empty mesh ref" % (path, n))
            for idx, name in ((1, "lodRange01"), (2, "lodRange02")):
                cell = cells[idx]
                if cell and not _FLOAT.match(cell):
                    raise SystemExit("%s:%d invalid %s: %s" % (path, n, name, cell))
                if cell and float(cell) < 0:
                    raise SystemExit("%s:%d negative %s: %s" % (path, n, name, cell))
            if not cells[1] and not cells[2]:
                continue
            rows.append(line)
    return rows


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--write", action="store_true")
    args = parser.parse_args()
    rows = parse_body(OUT)
    body = "\n".join(rows) + "\n"
    if args.write:
        os.makedirs(os.path.dirname(OUT), exist_ok=True)
        with open(OUT, "w", encoding="utf-8", newline="\n") as handle:
            handle.write(body)
        print("wrote %d data rows to %s" % (len(rows) - 1, OUT))
        return 0
    committed = open(OUT, encoding="utf-8").read()
    if committed != body:
        raise SystemExit("ue2-staticmesh-lod-range.tsv is malformed; run staticmesh_lod_range.py --write after fix")
    print("ue2-staticmesh-lod-range.tsv OK (%d rows)" % (len(rows) - 1))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())