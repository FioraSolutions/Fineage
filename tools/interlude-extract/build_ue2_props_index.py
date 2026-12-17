#!/usr/bin/env python3
"""Rewrite the UE2 material props index from the committed *.props.txt tree.

`StreamingAssets/Data/Meta/Materials/ue2-props-index.tsv` is the only list the runtime
and the editor importers read to find a material's props, and
`L2TwoSidedMaterialsEditModeTests` asserts it is exactly the set of files on disk. This
writes that set, so a package import (e.g. the group-qualified props for SysTextures)
cannot land without an index row:

    package  name  kind  group  root  resourcePath

`kind` is the UE2 class folder (Shader, TexEnvMap, Cubemap, …). `group` is the UE2
group package inside that class folder when present (e.g. Cubes under TexEnvMap), else
empty. `root` is the Resources folder (`Textures`, `SysTextures`, `StaticMeshes`).
`resourcePath` is the Resources path without the `.txt` suffix on the TextAsset.

Rows are ordered by package, then name, both case-insensitive.

  python3 tools/interlude-extract/build_ue2_props_index.py --check
"""
from __future__ import annotations

import argparse
import sys
from pathlib import Path

TOOLS = Path(__file__).resolve().parent
if str(TOOLS) not in sys.path:
    sys.path.insert(0, str(TOOLS))
from material_props import Dump, find_dump_file, material_exports

REPO = Path(__file__).resolve().parents[2]
_AMBIGUOUS_GROUP = object()
RES = REPO / "l2-unity/Assets/Resources"
INDEX = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/ue2-props-index.tsv"
ROOTS = (("Textures", "Data/Textures"), ("SysTextures", "Data/SysTextures"), ("StaticMeshes", "Data/StaticMeshes"))
SUFFIX = ".props.txt"


def _dump_group_by_export(*, seen_packages: set[str] | None = None) -> dict[tuple[str, str, str], str | object]:
    """(package, ue_class, export_name) -> UE2 group from property dump, when unique."""
    out: dict[tuple[str, str, str], str | object] = {}
    seen = seen_packages if seen_packages is not None else set()

    def note(key: tuple[str, str, str], group: str) -> None:
        if not group:
            return
        prior = out.get(key, "")
        if prior is _AMBIGUOUS_GROUP:
            return
        if prior and prior != group:
            out[key] = _AMBIGUOUS_GROUP
        else:
            out[key] = group

    for package in sorted(seen):
        path = find_dump_file(package)
        if path is None:
            continue
        dump = Dump.load(path)
        for exp in material_exports(dump):
            note(
                (dump.package.lower(), str(exp["class"]).lower(), str(exp["name"]).lower()),
                dump.group_of(exp),
            )
    return out


def _collect_packages(base: Path) -> set[str]:
    packages: set[str] = set()
    if not base.is_dir():
        return packages
    for path in base.rglob("*" + SUFFIX):
        if path.name.startswith("._"):
            continue
        rel = path.relative_to(base)
        if len(rel.parts) in (3, 4):
            packages.add(rel.parts[0])
    return packages


def rows() -> list[str]:
    out: list[str] = []
    by_row_key: dict[tuple[str, str, str, str], str] = {}
    packages: set[str] = set()
    for root, prefix in ROOTS:
        packages |= _collect_packages(RES / prefix)
    dump_groups = _dump_group_by_export(seen_packages=packages)
    for root, prefix in ROOTS:
        base = RES / prefix
        if not base.is_dir():
            continue
        for path in base.rglob("*" + SUFFIX):
            if path.name.startswith("._"):
                continue
            rel = path.relative_to(base)
            # <package>/<Class>/<Name>.props.txt  or  <package>/<Class>/<Group>/<Name>.props.txt
            if len(rel.parts) not in (3, 4):
                raise SystemExit(f"props path depth must be class or class/group/name: {path}")
            package = rel.parts[0]
            kind = rel.parts[1]
            group = rel.parts[2] if len(rel.parts) == 4 else ""
            name = path.name[: -len(SUFFIX)]
            resource = (Path(prefix) / rel.parent / rel.name[: -len(".txt")]).as_posix()
            if not group:
                gkey = (package.lower(), kind.lower(), name.lower())
                from_dump = dump_groups.get(gkey)
                if from_dump is _AMBIGUOUS_GROUP:
                    raise SystemExit(
                        f"props file {path} has no group folder but package dump has multiple "
                        f"exports named {name!r} class {kind}; use class/group/name path"
                    )
                if isinstance(from_dump, str) and from_dump:
                    group = from_dump
            row_key = (package.lower(), kind.lower(), group.lower(), name.lower())
            if row_key in by_row_key:
                raise SystemExit(
                    "duplicate props index row: "
                    f"{package}\t{name}\t{kind}\t{group}\n  {by_row_key[row_key]}\n  {resource}"
                )
            by_row_key[row_key] = resource
            out.append(f"{package}\t{name}\t{kind}\t{group}\t{root}\t{resource}")
    out.sort(key=lambda row: (row.split("\t")[0].lower(), row.split("\t")[1].lower()))
    return out


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--check", action="store_true", help="exit 1 when the index differs from the tree; write nothing")
    args = ap.parse_args(argv)
    text = "package\tname\tkind\tgroup\troot\tresourcePath\n" + "\n".join(rows()) + "\n"
    if args.check:
        current = INDEX.read_text(encoding="utf-8") if INDEX.is_file() else ""
        if current != text:
            have = set(current.splitlines()) - {"package\tname\tkind\tgroup\troot\tresourcePath"}
            want = set(text.splitlines()) - {"package\tname\tkind\tgroup\troot\tresourcePath"}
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