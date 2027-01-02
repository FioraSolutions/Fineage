#!/usr/bin/env python3
"""Duplicate a versioned skill VFX folder under Resources/Data/Effects with fresh Unity .meta GUIDs."""

from __future__ import annotations

import argparse
import re
import shutil
import uuid
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
EFFECTS = REPO / "l2-unity" / "Assets" / "Resources" / "Data" / "Effects"

GUID_RE = re.compile(r"guid: ([0-9a-f]{32})", re.I)
GUID_REF_RE = re.compile(r"guid: ([0-9a-f]{32})")


def new_guid() -> str:
    return uuid.uuid4().hex


def remap_tree(src: Path, dst: Path, src_tag: str, dst_tag: str) -> dict[str, str]:
    if dst.exists():
        raise SystemExit(f"destination already exists: {dst}")
    shutil.copytree(src, dst)

    mapping: dict[str, str] = {}
    for meta in sorted(dst.rglob("*.meta")):
        text = meta.read_text(encoding="utf-8")
        m = GUID_RE.search(text)
        if not m:
            continue
        old = m.group(1).lower()
        fresh = new_guid()
        mapping[old] = fresh
        meta.write_text(GUID_RE.sub(f"guid: {fresh}", text, count=1), encoding="utf-8")

    for path in sorted(dst.rglob("*")):
        if path.is_dir() or path.suffix == ".meta":
            continue
        try:
            data = path.read_text(encoding="utf-8")
        except UnicodeDecodeError:
            continue
        if src_tag and src_tag != dst_tag:
            data = data.replace(src_tag, dst_tag)
        for old, fresh in mapping.items():
            data = data.replace(old, fresh)
        path.write_text(data, encoding="utf-8")

    # Rename composite prefab if the folder stem changed.
    for prefab in list(dst.glob("*_composite.prefab")):
        if dst_tag in prefab.name:
            continue
        target = prefab.with_name(prefab.name.replace(src_tag, dst_tag))
        prefab.rename(target)
        meta = prefab.with_suffix(prefab.suffix + ".meta")
        if meta.is_file():
            meta.rename(target.with_suffix(target.suffix + ".meta"))

    parent_meta = EFFECTS / f"{dst.name}.meta"
    if not parent_meta.is_file():
        parent_meta.write_text(
            "fileFormatVersion: 2\n"
            f"guid: {new_guid()}\n"
            "folderAsset: yes\n"
            "DefaultImporter:\n"
            "  externalObjects: {}\n"
            "  userData: \n"
            "  assetBundleName: \n"
            "  assetBundleVariant: \n",
            encoding="utf-8",
        )

    return mapping


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source_folder", help="e.g. s_u003_d_v56")
    parser.add_argument("dest_folder", help="e.g. s_u003_d_v4766")
    args = parser.parse_args()

    src = EFFECTS / args.source_folder
    dst = EFFECTS / args.dest_folder
    if not src.is_dir():
        raise SystemExit(f"missing source folder {src}")

    src_id = args.source_folder.rsplit("_v", 1)[-1]
    dst_id = args.dest_folder.rsplit("_v", 1)[-1]
    remap_tree(src, dst, f"v{src_id}", f"v{dst_id}")
    print(f"duplicated {src.name} -> {dst.name}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())