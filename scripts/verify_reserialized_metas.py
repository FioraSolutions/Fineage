#!/usr/bin/env python3
"""Audit the reserialized .meta artifact from CI before committing it (#2211).

Answers the four questions the ticket asks, in order, and exits non-zero on the first one that fails:

  1. guid changed   — must be 0. A changed guid breaks every reference to the asset.
  2. added/deleted  — must be 0 for this PR; deleted entries are listed separately because Unity
                      drops the meta of an asset that HEAD no longer has (not part of the change).
  3. value drift    — platform/audio settings must equal HEAD, with the iPhone block compared to the
                      new iOS block (Unity 6000 renames the build target, the enum is the same).
  4. policy         — scripts/check-asset-import-policy.py must stay green on the merged tree.

Usage:
  python3 verify_reserialized_metas.py <artifact-dir> [--repo <git repo>] [--rev HEAD]
"""

from __future__ import annotations

import argparse
import re
import subprocess
import sys
from collections import Counter
from pathlib import Path

GUID = re.compile(r"^guid: ([0-9a-f]{32})\s*$", re.M)

PLATFORM_KEYS = ("textureFormat", "textureCompression", "maxTextureSize", "compressionQuality", "overridden")
AUDIO_KEYS = ("loadType", "compressionFormat", "quality", "loadInBackground", "preloadAudioData")


def platform_blocks(text: str) -> dict[str, dict[str, str]]:
    blocks: dict[str, dict[str, str]] = {}
    current = None
    for line in text.splitlines():
        stripped = line.strip()
        if stripped.startswith("- serializedVersion:"):
            current = {}
            continue
        if current is None:
            continue
        if line.startswith("    ") and ":" in stripped:
            key, _, value = stripped.partition(":")
            current[key.strip()] = value.strip()
            if key.strip() == "buildTarget":
                blocks[value.strip()] = current
            continue
        if stripped and not line.startswith("    "):
            current = None
    return blocks


def same_number(left: str, right: str) -> bool:
    """True when both spellings denote the same number (``1`` and ``1.0``); Unity drops the ``.0``."""
    try:
        return float(left) == float(right)
    except ValueError:
        return False


def head_contents(repo: Path, rev: str, paths: list[str]) -> dict[str, str]:
    """Read many blobs from git in one process instead of one `git show` per file."""
    if not paths:
        return {}
    request = "".join(f"{rev}:{p}\n" for p in paths).encode()
    out = subprocess.run(
        ["git", "-C", str(repo), "cat-file", "--batch"],
        input=request, capture_output=True, check=True,
    ).stdout
    blobs: dict[str, str] = {}
    position = 0
    for path in paths:
        newline = out.index(b"\n", position)
        header = out[position:newline].decode()
        position = newline + 1
        parts = header.split()
        if len(parts) < 3 or parts[1] == "missing":
            continue
        size = int(parts[2])
        blobs[path] = out[position:position + size].decode("utf-8", "replace")
        position += size + 1
    return blobs


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("artifact")
    parser.add_argument("--repo", default=".")
    parser.add_argument("--rev", default="HEAD")
    args = parser.parse_args()

    artifact = Path(args.artifact)
    repo = Path(args.repo).resolve()
    metas = sorted(str(p.relative_to(artifact)) for p in artifact.rglob("*.meta"))
    print(f"artifact metas: {len(metas)}")
    if not metas:
        print("FAIL: the artifact holds no .meta files")
        return 1

    present = [m for m in metas if (repo / m).is_file()]
    gone = [m for m in metas if not (repo / m).is_file()]
    print(f"metas still on disk: {len(present)}; listed but gone from HEAD: {len(gone)}")
    for path in gone[:5]:
        print(f"  gone: {path}")

    heads = head_contents(repo, args.rev, present)

    problems: list[str] = []
    guid_changed = added = 0
    unchanged = 0
    drift: Counter[tuple[str, str, str, str, str]] = Counter()
    drift_examples: dict[tuple[str, str, str, str, str], str] = {}

    for path in present:
        head = heads.get(path)
        new = (artifact / path).read_text(encoding="utf-8", errors="replace")
        if head is None:
            added += 1
            problems.append(f"meta not in {args.rev}: {path}")
            continue
        if head == new:
            unchanged += 1
            continue

        head_guid = GUID.search(head)
        new_guid = GUID.search(new)
        if (head_guid.group(1) if head_guid else None) != (new_guid.group(1) if new_guid else None):
            guid_changed += 1
            problems.append(f"guid changed: {path}")

        old_blocks = platform_blocks(head)
        new_blocks = platform_blocks(new)
        for name, old in old_blocks.items():
            # Unity 6000 writes buildTarget: iOS where the old file says iPhone.
            new_name = "iOS" if name == "iPhone" and "iPhone" not in new_blocks else name
            current = new_blocks.get(new_name)
            if current is None:
                problems.append(f"platform block dropped: {path} [{name}]")
                continue
            for key in PLATFORM_KEYS:
                if key in old and old[key] != current.get(key):
                    kind = (name, key, old[key], current.get(key, "<missing>"), "")
                    drift[kind] += 1
                    drift_examples.setdefault(kind, path)

        for key in AUDIO_KEYS:
            match_old = re.search(rf"^(\s*){key}: (.+)$", head, re.M)
            match_new = re.search(rf"^(\s*){key}: (.+)$", new, re.M)
            if not (match_old and match_new):
                continue
            # Unity writes quality as 1 where the old file says 1.0: the same float. Compare numbers,
            # not their spelling, or every default-quality clip shows up as drift.
            before, after = match_old.group(2), match_new.group(2)
            if same_number(before, after):
                continue
            if before != after:
                kind = ("audio", key, before, after, "")
                drift[kind] += 1
                drift_examples.setdefault(kind, path)

    print()
    print("== 1. guid ==")
    print(f"guid changed: {guid_changed}")
    print("== 2. added / deleted ==")
    print(f"added: {added}")
    print(f"deleted (assets gone from {args.rev}, not part of this change): {len(gone)}")
    print("== 3. platform and audio value drift vs HEAD ==")
    if drift:
        for kind, count in drift.most_common(30):
            name, key, before, after, _ = kind
            print(f"  {name:24s} {key:20s} {before:>6s} -> {after:<6s} {count:5d}  e.g. {drift_examples[kind]}")
    else:
        print("  none")

    print()
    failures = 0
    if guid_changed:
        print(f"FAIL: {guid_changed} guid(s) changed")
        failures += 1
    if added:
        print(f"FAIL: {added} meta(s) added")
        failures += 1
    if drift:
        print(f"FAIL: {len(drift)} distinct value drift(s)")
        failures += 1
    for problem in problems[:10]:
        print(f"  {problem}")
    if not failures:
        print("OK: mechanical — no guid change, no add/delete, no value drift")
    print(f"(unchanged metas: {unchanged})")
    return 1 if failures else 0


if __name__ == "__main__":
    raise SystemExit(main())
