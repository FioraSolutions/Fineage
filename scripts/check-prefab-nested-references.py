#!/usr/bin/env python3
"""CI guard: every prefab nested source / variant parent GUID must resolve to a project .meta.

Streams ``l2-unity/Assets/**/*.prefab`` YAML and collects:

* ``m_SourcePrefab: {fileID: …, guid: …}`` on ``PrefabInstance`` (class 1001)
* ``m_ParentPrefab: {fileID: …, guid: …}`` on prefab variant roots

A GUID with no matching ``*.meta`` under Assets fails the check. This catches committed
prefabs that still nest a deleted sample asset (e.g. removed ``de_fire.prefab``) or a
gitignored model whose ``.meta`` never landed in the repo.

Also scans for **dangling local** ``{fileID: <positive int>}`` references (no ``guid:`` on the
same token) that are not defined by a ``--- !u!… &<id>`` document in the same prefab — the
pattern Unity reports as ``Broken text PPtr`` on import.

Exit status: 1 when any dangling reference exists, else 0.
"""

from __future__ import annotations

import argparse
import re
import sys
from collections import defaultdict
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[1]
DEFAULT_ROOT = REPO_ROOT / "l2-unity" / "Assets"

GUID_LINE = re.compile(rb"^guid:\s*([0-9a-fA-F]{32})\s*$", re.MULTILINE)
SOURCE_PREFAB = re.compile(
    r"m_SourcePrefab:\s*\{fileID:\s*-?\d+,\s*guid:\s*([0-9a-fA-F]{32})"
)
PARENT_PREFAB = re.compile(
    r"m_ParentPrefab:\s*\{fileID:\s*-?\d+,\s*guid:\s*([0-9a-fA-F]{32})"
)
DOCUMENT_ID = re.compile(r"^--- !u!\d+ &(-?\d+)", re.MULTILINE)
LOCAL_FILE_ID = re.compile(r"\{fileID:\s*(\d+)\}(?!\s*,\s*guid:)")

HEAD_BYTES = 4096


def meta_index(assets_root: Path) -> dict[str, str]:
    """guid (lower) -> asset path without .meta suffix, relative to Assets/."""
    index: dict[str, str] = {}
    assets_prefix = assets_root.as_posix().rstrip("/") + "/"
    for meta in assets_root.rglob("*.meta"):
        try:
            with meta.open("rb") as stream:
                head = stream.read(HEAD_BYTES)
                match = GUID_LINE.search(head) or GUID_LINE.search(head + stream.read())
        except OSError as exc:
            print(f"check-prefab-nested-references: unreadable meta {meta}: {exc}", file=sys.stderr)
            continue
        if not match:
            continue
        guid = match.group(1).decode("ascii").lower()
        asset = meta.with_suffix("")
        rel = asset.as_posix()
        if rel.endswith(".meta"):
            rel = rel[: -len(".meta")]
        if rel.startswith(assets_prefix):
            rel = rel[len(assets_prefix) :]
        index[guid] = rel
    return index


def dangling_local_file_ids(text: str) -> set[int]:
    defined = {int(x) for x in DOCUMENT_ID.findall(text)}
    missing: set[int] = set()
    for raw in LOCAL_FILE_ID.findall(text):
        fid = int(raw)
        if fid == 0:
            continue
        if fid not in defined:
            missing.add(fid)
    return missing


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--assets",
        type=Path,
        default=DEFAULT_ROOT,
        help="Unity Assets folder (default: l2-unity/Assets)",
    )
    args = parser.parse_args()
    assets: Path = args.assets
    if not assets.is_dir():
        print(f"check-prefab-nested-references: Assets folder not found: {assets}", file=sys.stderr)
        return 1

    index = meta_index(assets)
    by_guid: dict[str, list[str]] = defaultdict(list)
    by_local: dict[str, set[int]] = {}

    for prefab in sorted(assets.rglob("*.prefab")):
        rel_prefab = prefab.relative_to(assets).as_posix()
        try:
            text = prefab.read_text(encoding="utf-8", errors="replace")
        except OSError as exc:
            print(f"check-prefab-nested-references: unreadable prefab {prefab}: {exc}", file=sys.stderr)
            return 1
        for kind, guid in scan_prefab_guid_refs_from_text(text):
            if guid not in index:
                by_guid[guid].append(f"{rel_prefab} ({kind})")
        local_missing = dangling_local_file_ids(text)
        if local_missing:
            by_local[rel_prefab] = local_missing

    errors = bool(by_guid or by_local)
    if not errors:
        print(f"check-prefab-nested-references: ok ({len(index)} meta guids)")
        return 0

    if by_guid:
        print("check-prefab-nested-references: dangling nested/variant prefab GUIDs:", file=sys.stderr)
        for guid in sorted(by_guid):
            print(f"  guid {guid} (no .meta):", file=sys.stderr)
            for site in by_guid[guid][:20]:
                print(f"    - {site}", file=sys.stderr)
            extra = len(by_guid[guid]) - 20
            if extra > 0:
                print(f"    … and {extra} more", file=sys.stderr)
    if by_local:
        print("check-prefab-nested-references: dangling local fileID references:", file=sys.stderr)
        for rel_prefab in sorted(by_local):
            ids = ", ".join(str(i) for i in sorted(by_local[rel_prefab]))
            print(f"  {rel_prefab}: {ids}", file=sys.stderr)
    return 1


def scan_prefab_guid_refs_from_text(text: str) -> list[tuple[str, str]]:
    refs: list[tuple[str, str]] = []
    for guid in SOURCE_PREFAB.findall(text):
        refs.append(("m_SourcePrefab", guid.lower()))
    for guid in PARENT_PREFAB.findall(text):
        refs.append(("m_ParentPrefab", guid.lower()))
    return refs


if __name__ == "__main__":
    sys.exit(main())