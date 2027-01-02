#!/usr/bin/env python3
"""The icon name index the runtime resolves through, and the list of icon refs the client cannot serve.

Interlude addresses a UE2 object as `Package.Name` and the client compares names without case.
The repo stores each icon under the one canonical file name it has in the original `Icon.utx`.
Resources.Load is case-sensitive on Linux and in CI, so string-matching the reference against
the file system cannot work: the runtime reads one committed manifest instead.

  python3 tools/interlude-extract/build_icon_index.py           # write the manifest + exceptions
  python3 tools/interlude-extract/build_icon_index.py --check   # exit 1 on drift or a collision

Manifest (`<Icon>\\_icon-index.txt`), one entry per line:

  <canonical-stem>\\t<lowercase-stem>     a resolvable icon
  !<canonical-stem>\\t!<lowercase-stem>   a second file that differs only by case (an error)

Exceptions (`docs/interlude-ref/.../icon-exceptions.tsv`, synced to
`StreamingAssets/Data/Meta/icon-exceptions.tsv`) enumerate every icon reference in the
client item tables that the shipped `Icon.utx` cannot serve. They are listed, with the reason,
instead of being skipped: a new name here is a data change that has to be seen in review.
"""
from __future__ import annotations

import argparse
import re
import sys
from collections import defaultdict
from pathlib import Path

# macOS Finder duplicate suffix before extension (issue #2034), not intentional spaces in UE2 names.
FINDER_COPY_STEM = re.compile(r" \d+$")

REPO = Path(__file__).resolve().parents[2]
ICONS = REPO / "l2-unity/Assets/Resources/Data/SysTextures/Icon"
MANIFEST = ICONS / "_icon-index.txt"
META = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta"
EXCEPTIONS = REPO / "l2-unity/docs/interlude-ref/world/icon-exceptions.tsv"
RUNTIME_EXCEPTIONS = META / "icon-exceptions.tsv"
ITEM_TABLES = (
    "Weapongrp_interlude.txt",
    "Armorgrp_interlude.txt",
    "EtcItemgrp_interlude.txt",
)
# The Classic tables are a *separate source*, not Interlude data: the loaders use them as the
# base dictionary that the Interlude tables then overwrite (armor_type, race meshes). Their
# icons come from later chronicles the Interlude client never shipped, so they are counted
# separately and must not be conflated with the Interlude exception set. Removing the Classic
# base is tracked in issue #2032; until then this is its own scope with its own count.
CLASSIC_TABLES = (
    "Weapongrp_Classic.txt",
    "Armorgrp_Classic.txt",
    "EtcItemgrp_Classic.txt",
    "Skillgrp_Supplement.txt",
)


def icon_columns(path: Path) -> list[int]:
    head = path.read_text(encoding="utf-8", errors="replace").splitlines()[0].split("\t")
    return [i for i, name in enumerate(head) if name.lower().startswith("icon")]


def references(tables: tuple[str, ...] = ITEM_TABLES) -> dict[str, set[str]]:
    """Icon reference (Package.Name as written) -> the tables that write it."""
    found: dict[str, set[str]] = defaultdict(set)
    for name in tables:
        path = META / name
        if not path.is_file():
            continue
        columns = icon_columns(path)
        for line in path.read_text(encoding="utf-8", errors="replace").splitlines()[1:]:
            cells = line.split("\t")
            for column in columns:
                if column >= len(cells):
                    continue
                value = cells[column].strip()
                if value:
                    found[value].add(name)
    return found


def object_name(reference: str) -> str:
    return reference.rsplit(".", 1)[-1]


def manifest_lines(stems: list[str]) -> list[str]:
    by_key: dict[str, list[str]] = defaultdict(list)
    for stem in stems:
        by_key[stem.lower()].append(stem)
    lines = ["# canonical icon stems from the original Icon.utx; <stem>\\t<lowercase>"]
    for key in sorted(by_key):
        files = sorted(by_key[key])
        if len(files) > 1:
            # Two files that differ only by case: a Linux build cannot pick one, so both are
            # written as collisions and the runtime refuses the name.
            lines.extend(f"!{stem}\t!{key}" for stem in files)
            continue
        lines.append(f"{files[0]}\t{key}")
    return lines


def collisions(stems: list[str]) -> list[tuple[str, list[str]]]:
    by_key: dict[str, list[str]] = defaultdict(list)
    for stem in stems:
        by_key[stem.lower()].append(stem)
    return [(key, sorted(files)) for key, files in sorted(by_key.items()) if len(files) > 1]


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--check", action="store_true", help="report drift; write nothing")
    args = ap.parse_args(argv)

    if not ICONS.is_dir():
        print(f"ERROR icon folder missing: {ICONS}", file=sys.stderr)
        return 2
    stems = sorted({p.stem for p in ICONS.glob("*.png")})
    if not stems:
        print(f"ERROR no icon PNGs under {ICONS}", file=sys.stderr)
        return 2

    clashes = collisions(stems)
    for key, files in clashes:
        print(f"ERROR icon names differ only by case ({key}): {', '.join(files)}", file=sys.stderr)

    finder_stems = [s for s in stems if FINDER_COPY_STEM.search(s)]
    if finder_stems:
        sample = ", ".join(finder_stems[:12])
        print(
            f"ERROR icon folder has Finder-copy stems (` <n>` suffix #2034): {sample}"
            + (" ..." if len(finder_stems) > 12 else ""),
            file=sys.stderr,
        )

    lines = manifest_lines(stems)
    text = "\n".join(lines) + "\n"
    on_disk = MANIFEST.read_text(encoding="utf-8") if MANIFEST.is_file() else ""
    drift = on_disk != text

    # The client item tables name icons the shipped Icon.utx cannot serve. Enumerate them with
    # the object name and the tables that reference it; never drop a reference silently.
    resolvable = {stem.lower() for stem in stems}
    rows: list[tuple[str, str, str]] = []
    for reference, tables in sorted(references().items()):
        name = object_name(reference)
        if name.lower() in resolvable:
            continue
        rows.append((reference, name, ", ".join(sorted(tables))))
    classic = {
        reference for reference, _tables in references(CLASSIC_TABLES).items()
        if object_name(reference).lower() not in resolvable
    }
    exception_text = "\n".join(
        ["# icon references the shipped Icon.utx cannot serve.",
         "# reference\\tobject\\titem_tables; <object> is the UE2 Name after the package prefix.",
         "# These are gaps in Interlude data, not later-chronicle names.",
         "reference\tobject\titem_tables"]
        + [f"{ref}\t{name}\t{tables}" for ref, name, tables in rows]
        + [f"# SEPARATE SCOPE: the Classic tables (base dictionary, see issue #2032) additionally",
           f"# name {len(classic)} unresolvable icons from later chronicles. They are not Interlude",
           f"# gaps and are not enumerated here."]
    ) + "\n"
    exceptions_disk = EXCEPTIONS.read_text(encoding="utf-8") if EXCEPTIONS.is_file() else ""
    exceptions_drift = exceptions_disk != exception_text
    runtime_exceptions_disk = (
        RUNTIME_EXCEPTIONS.read_text(encoding="utf-8") if RUNTIME_EXCEPTIONS.is_file() else ""
    )
    runtime_exceptions_drift = runtime_exceptions_disk != exception_text

    if args.check:
        if clashes or finder_stems:
            return 1
        if drift:
            print(f"ERROR {MANIFEST.relative_to(REPO)} is stale; rerun without --check", file=sys.stderr)
            return 1
        if exceptions_drift:
            print(f"ERROR {EXCEPTIONS.relative_to(REPO)} is stale; rerun without --check", file=sys.stderr)
            return 1
        if runtime_exceptions_drift:
            print(
                f"ERROR {RUNTIME_EXCEPTIONS.relative_to(REPO)} is stale; rerun without --check",
                file=sys.stderr,
            )
            return 1
        print(f"icon index matches {len(stems)} PNGs, {len(rows)} enumerated exceptions")
        return 0

    if drift:
        MANIFEST.write_text(text, encoding="utf-8")
    if exceptions_drift:
        EXCEPTIONS.parent.mkdir(parents=True, exist_ok=True)
        EXCEPTIONS.write_text(exception_text, encoding="utf-8")
    if runtime_exceptions_drift:
        RUNTIME_EXCEPTIONS.write_text(exception_text, encoding="utf-8")
    print(f"indexed {len(stems)} icons, {len(clashes)} case collisions, "
          f"{len(rows)} exceptions -> {MANIFEST.relative_to(REPO)}")
    return 1 if clashes or finder_stems else 0


if __name__ == "__main__":
    raise SystemExit(main())
