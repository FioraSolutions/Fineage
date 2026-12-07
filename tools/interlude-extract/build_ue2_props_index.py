#!/usr/bin/env python3
"""Rewrite the UE2 material props index from the committed *.props.txt tree.

`StreamingAssets/Data/Meta/Materials/ue2-props-index.tsv` is the only list the runtime
and the editor importers read to find a material's props, and
`L2TwoSidedMaterialsEditModeTests` asserts it is exactly the set of files on disk. This
writes that set, so a package import (e.g. the group-qualified props for SysTextures)
cannot land without an index row:

    package  name  kind  root  resourcePath

`kind` is the class/group folder directly above the file (Shader, Materials, TexPanner,
...), `root` is the Resources folder it lives under, and `resourcePath` is the Resources
path without the .txt suffix. Rows are ordered by package, then name, both case-insensitive.

  python3 tools/interlude-extract/build_ue2_props_index.py --check
"""
from __future__ import annotations

import argparse
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
RES = REPO / "l2-unity/Assets/Resources"
INDEX = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/ue2-props-index.tsv"
ROOTS = (("Textures", "Data/Textures"), ("SysTextures", "Data/SysTextures"), ("StaticMeshes", "Data/StaticMeshes"))
SUFFIX = ".props.txt"


def rows() -> list[str]:
    out: list[str] = []
    for root, prefix in ROOTS:
        base = RES / prefix
        if not base.is_dir():
            continue
        for path in base.rglob("*" + SUFFIX):
            if path.name.startswith("._"):
                continue
            rel = path.relative_to(base)
            # <package>/<Class>[/<Group>]/<Name>.props.txt
            if len(rel.parts) < 3:
                raise SystemExit(f"props outside a class/group folder: {path}")
            package = rel.parts[0]
            kind = rel.parts[-2]
            # resourcePath is the Resources path without .txt: the TextAsset keeps the .props stem.
            resource = (Path(prefix) / rel.parent / rel.name[: -len(".txt")]).as_posix()
            name = path.name[: -len(SUFFIX)]
            out.append(f"{package}\t{name}\t{kind}\t{root}\t{resource}")
    out.sort(key=lambda row: (row.split("\t")[0].lower(), row.split("\t")[1].lower()))
    return out


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--check", action="store_true", help="exit 1 when the index differs from the tree; write nothing")
    args = ap.parse_args(argv)
    text = "package\tname\tkind\troot\tresourcePath\n" + "\n".join(rows()) + "\n"
    if args.check:
        current = INDEX.read_text(encoding="utf-8") if INDEX.is_file() else ""
        if current != text:
            have = set(current.splitlines()) - {"package\tname\tkind\troot\tresourcePath"}
            want = set(text.splitlines()) - {"package\tname\tkind\troot\tresourcePath"}
            for row in sorted(want - have)[:20]:
                print(f"missing row: {row}", file=sys.stderr)
            for row in sorted(have - want)[:20]:
                print(f"stale row: {row}", file=sys.stderr)
            print(f"ue2-props-index.tsv is stale: {len(want - have)} missing, {len(have - want)} stale",
                  file=sys.stderr)
            return 1
        print(f"ue2-props-index.tsv matches {len(rows())} props files")
        return 0
    INDEX.write_text(text, encoding="utf-8")
    print(f"wrote {len(rows())} rows to {INDEX.relative_to(REPO)}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
