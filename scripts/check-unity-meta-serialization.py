#!/usr/bin/env python3
"""Fail CI when a ``.meta`` is written in a serialization Unity 6000 has to rewrite.

Issue #2211: every ``unity-editmode`` run restored a ~3.3 GB ``Library`` from the
actions cache, then reimported the whole asset tree anyway
(``Imports: total=24649 (actual=24649, local cache=0)``, 1014–1589 s). The metas
in git were serialized by an older importer, and Unity 6000 rewrites them *before*
importing: ``buildTarget: iPhone`` → ``iOS``, ``TextureImporter.serializedVersion``
12 → 13, ``platformSettings`` 3 → 4, and the Unity-6 sprite fields. A rewritten meta
no longer matches the artifact the restored ``Library/Artifacts`` holds, so nothing
hits the local cache.

Measured on commit 88042aae: of the 23473 TextureImporter metas still carrying
``buildTarget: iPhone``, 23327 (99.4 %) were reimported; of the 351 already on
``iOS``, 10 (2.8 %).

This guard keeps the tree in the serialization Unity writes, so the rewrite — and
with it the full reimport — stays gone. It only reads ``.meta`` text: no Unity, no
asset import, no network.

Usage:
    python3 scripts/check-unity-meta-serialization.py
    python3 scripts/check-unity-meta-serialization.py --list   # every offending file
"""

from __future__ import annotations

import argparse
import re
import subprocess
import sys
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[1]
ASSETS = "l2-unity/Assets"
REPORT_LIMIT = 40

# Unity 6000.3 (the version pinned by l2-unity/ProjectSettings/ProjectVersion.txt) writes these.
MIN_TEXTURE_IMPORTER_VERSION = 13
MIN_PLATFORM_SETTINGS_VERSION = 4
LEGACY_IOS_TARGET = "buildTarget: iPhone"
CURRENT_IOS_TARGET = "buildTarget: iOS"

TEXTURE_IMPORTER = re.compile(r"^TextureImporter:\s*$", re.MULTILINE)
IMPORTER_VERSION = re.compile(r"^  serializedVersion: (\d+)\s*$", re.MULTILINE)
PLATFORM_BLOCK = re.compile(r"^  - serializedVersion: (\d+)\s*$", re.MULTILINE)


def tracked_metas() -> list[str]:
    """Tracked metas only: a stray local meta is the meta-integrity guard's problem."""
    result = subprocess.run(
        ["git", "-C", str(REPO_ROOT), "ls-tree", "-r", "--name-only", "HEAD", "--", ASSETS],
        check=True,
        capture_output=True,
        text=True,
    )
    return [line for line in result.stdout.splitlines() if line.endswith(".meta")]


def read_meta(rel: str) -> str:
    return (REPO_ROOT / rel).read_text(encoding="utf-8", errors="replace")


def inspect(rel: str, text: str) -> list[str]:
    """Return one message per way this meta is still in the old serialization."""
    problems: list[str] = []

    if LEGACY_IOS_TARGET in text:
        problems.append("buildTarget: iPhone (Unity 6000 writes buildTarget: iOS)")

    # Only TextureImporter carries the version that moved 12 -> 13; an AudioImporter or a
    # MonoBehaviour meta has its own numbering and must not be flagged.
    if TEXTURE_IMPORTER.search(text):
        version = IMPORTER_VERSION.search(text)
        if version and int(version.group(1)) < MIN_TEXTURE_IMPORTER_VERSION:
            problems.append(
                f"TextureImporter serializedVersion: {version.group(1)} "
                f"(Unity 6000 writes {MIN_TEXTURE_IMPORTER_VERSION})"
            )
        for block in PLATFORM_BLOCK.finditer(text):
            value = int(block.group(1))
            if value < MIN_PLATFORM_SETTINGS_VERSION:
                problems.append(
                    f"platformSettings serializedVersion: {value} "
                    f"(Unity 6000 writes {MIN_PLATFORM_SETTINGS_VERSION})"
                )
                break

    return problems


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--list", action="store_true", help="print every offending meta, not just the first ones")
    args = parser.parse_args()

    metas = tracked_metas()
    offenders: list[tuple[str, list[str]]] = []
    for rel in metas:
        problems = inspect(rel, read_meta(rel))
        if problems:
            offenders.append((rel, problems))

    if not offenders:
        print(f"check-unity-meta-serialization: {len(metas)} tracked metas are in Unity 6000 serialization.")
        return 0

    print(
        f"check-unity-meta-serialization: {len(offenders)} of {len(metas)} tracked metas are in the old "
        f"serialization, so Unity rewrites them before importing and the restored Library never hits "
        f"(#2211). Re-serialize them with the editor that writes the tree and commit the result.",
        file=sys.stderr,
    )
    limit = len(offenders) if args.list else REPORT_LIMIT
    for rel, problems in offenders[:limit]:
        print(f"  {rel}: {'; '.join(problems)}", file=sys.stderr)
    if len(offenders) > limit:
        print(f"  ... and {len(offenders) - limit} more (--list for all)", file=sys.stderr)
    return 1


if __name__ == "__main__":
    sys.exit(main())
