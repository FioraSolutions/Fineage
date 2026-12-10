#!/usr/bin/env python3
"""Fail CI when a tracked Unity asset and its .meta drift apart.

Unity rewrites every asset without a tracked ``.meta`` with a fresh GUID on import,
and a stale ``.meta`` keeps resurrecting paths that no longer exist. Both silently
break references on a clean clone, so the invariant is checked against the files git
tracks (git ls-tree), not against whatever the working tree happens to contain.

Three checks:

1. every tracked file under ``l2-unity/Assets`` has a tracked ``<path>.meta``;
2. every tracked ``.meta`` describes a tracked file, a tracked folder, or a
   ``.meta``-only leaf that the runtime generates (``Plugins/**/Cache.meta``);
3. every ``m_Script`` GUID referenced from tracked prefabs / scenes / assets
   resolves to a script ``.meta``. This needs the resolved package cache, so it is
   reported as skipped (loudly) when ``Library/PackageCache`` is absent.

``scripts/unity-meta-integrity-baseline.txt`` lists the drift already tracked in
``dev``: one ``path`` per line for asset/.meta drift, one ``path<TAB>guid`` per line
for a dangling ``m_Script`` reference. The baseline may only shrink: a listed entry
that no longer drifts is reported so it gets deleted instead of silently allowing
new drift.
"""

from __future__ import annotations

import argparse
import re
import subprocess
import sys
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[1]
ASSETS = "l2-unity/Assets"
BASELINE = REPO_ROOT / "scripts/unity-meta-integrity-baseline.txt"
PACKAGE_CACHE = "l2-unity/Library/PackageCache"

GUID_LINE = re.compile(r"^guid:\s*([0-9a-f]{32})\s*$", re.MULTILINE)
SCRIPT_REF = re.compile(r"m_Script:\s*\{fileID:\s*11500000,\s*guid:\s*([0-9a-f]{32})")
SERIALIZED = (".prefab", ".unity", ".asset")
GENERATED_META_SUFFIXES = ("/Cache.meta", "/Cache/Editor.meta")
REPORT_LIMIT = 40


def git(*args: str) -> str:
    result = subprocess.run(
        ["git", "-C", str(REPO_ROOT), *args],
        check=True,
        capture_output=True,
        text=True,
    )
    return result.stdout


def tracked_files(rev: str, pathspec: str) -> list[str]:
    out = git("ls-tree", "-r", "--name-only", "-z", rev, "--", pathspec)
    return [p for p in out.split("\0") if p]


def load_baseline(path: Path) -> tuple[set[str], set[tuple[str, str]]]:
    """Split the baseline into asset drift paths and ``(path, guid)`` script refs."""
    paths: set[str] = set()
    refs: set[tuple[str, str]] = set()
    if not path.is_file():
        return paths, refs
    for line in path.read_text(encoding="utf-8").splitlines():
        line = line.strip()
        if not line or line.startswith("#"):
            continue
        if "\t" in line:
            ref_path, guid = line.split("\t", 1)
            refs.add((ref_path.strip(), guid.strip()))
        else:
            paths.add(line)
    return paths, refs


def meta_guid(text: str) -> str | None:
    match = GUID_LINE.search(text)
    return match.group(1) if match else None


def folder_set(assets: list[str]) -> set[str]:
    folders: set[str] = set()
    for path in assets:
        parts = path.split("/")
        for i in range(1, len(parts)):
            folders.add("/".join(parts[:i]))
    return folders


def missing_metas(assets: list[str], metas: set[str]) -> list[str]:
    return [a for a in assets if a + ".meta" not in metas]


def orphan_metas(metas: list[str], assets: set[str], folders: set[str]) -> list[str]:
    orphans: list[str] = []
    for meta in metas:
        target = meta[: -len(".meta")]
        if target in assets or target in folders:
            continue
        if any(meta.endswith(suffix) for suffix in GENERATED_META_SUFFIXES):
            continue
        orphans.append(meta)
    return orphans


def package_guids() -> dict[str, str] | None:
    cache = REPO_ROOT / PACKAGE_CACHE
    if not cache.is_dir():
        return None
    guids: dict[str, str] = {}
    for meta in cache.rglob("*.meta"):
        try:
            guid = meta_guid(meta.read_text(encoding="utf-8", errors="replace"))
        except OSError:
            continue
        if guid:
            guids[guid] = str(meta)
    return guids


def dangling_script_refs(
    serialized: list[str], asset_guids: dict[str, str]
) -> tuple[list[tuple[str, str]], bool]:
    resolved = package_guids()
    if resolved is None:
        return [], False
    problems: list[tuple[str, str]] = []
    for path in serialized:
        try:
            text = (REPO_ROOT / path).read_text(encoding="utf-8", errors="replace")
        except OSError as exc:
            problems.append((path, f"unreadable ({exc})"))
            continue
        for guid in sorted(set(SCRIPT_REF.findall(text))):
            if guid in asset_guids or guid in resolved:
                continue
            problems.append((path, guid))
    return problems, True


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--rev", default="HEAD", help="git revision to inspect (default: HEAD)")
    parser.add_argument(
        "--baseline",
        type=Path,
        default=BASELINE,
        help="known drift file (default: scripts/unity-meta-integrity-baseline.txt)",
    )
    parser.add_argument(
        "--no-script-refs",
        action="store_true",
        help="skip the m_Script GUID resolution (needs Library/PackageCache)",
    )
    args = parser.parse_args()

    paths = tracked_files(args.rev, ASSETS)
    if not paths:
        print(f"unity-meta-integrity: no tracked files under {ASSETS}", file=sys.stderr)
        return 1

    assets = [p for p in paths if not p.endswith(".meta")]
    metas = [p for p in paths if p.endswith(".meta")]
    meta_set = set(metas)
    folders = folder_set(assets)

    baseline, baseline_refs = load_baseline(args.baseline)
    errors: list[str] = []

    missing = missing_metas(assets, meta_set)
    orphans = orphan_metas(metas, set(assets), folders)
    for path in missing:
        if path not in baseline:
            errors.append(f"tracked asset without .meta: {path}")
    for path in orphans:
        if path not in baseline:
            errors.append(f".meta without asset or folder: {path}")

    current = set(missing) | set(orphans)
    for path in sorted(baseline - current):
        errors.append(f"baseline entry is no longer drifting, delete it: {path}")

    asset_guids: dict[str, str] = {}
    for meta in metas:
        try:
            guid = meta_guid((REPO_ROOT / meta).read_text(encoding="utf-8", errors="replace"))
        except OSError:
            continue
        if guid:
            asset_guids[guid] = meta

    script_drift: list[tuple[str, str]] = []
    if not args.no_script_refs:
        serialized = [p for p in assets if p.endswith(SERIALIZED)]
        script_drift, checked = dangling_script_refs(serialized, asset_guids)
        if checked:
            for path, guid in script_drift:
                if (path, guid) not in baseline_refs:
                    errors.append(f"{path}: m_Script guid {guid} has no .meta")
            for path, guid in sorted(baseline_refs - set(script_drift)):
                errors.append(
                    f"baseline script-ref entry no longer dangling, delete it: {path} {guid}"
                )
        else:
            print(
                "unity-meta-integrity: m_Script GUID resolution skipped — "
                f"{PACKAGE_CACHE} is absent, so package scripts cannot be resolved. "
                "Run this after a Unity import to check script references.",
                file=sys.stderr,
            )

    if errors:
        print("Unity .meta integrity check failed:", file=sys.stderr)
        for line in errors[:REPORT_LIMIT]:
            print(f"  {line}", file=sys.stderr)
        if len(errors) > REPORT_LIMIT:
            print(f"  ... and {len(errors) - REPORT_LIMIT} more", file=sys.stderr)
        print(
            f"documented backlog: {len(missing) + len(orphans)} asset entries, "
            f"{len(script_drift)} script refs "
            "(https://github.com/FioraSolutions/Fineage/issues/2005)",
            file=sys.stderr,
        )
        return 1

    print(
        "unity-meta-integrity: OK "
        f"({len(assets)} tracked assets, {len(metas)} metas, "
        f"{len(missing) + len(orphans)} asset + {len(script_drift)} script-ref backlog)"
    )
    return 0


if __name__ == "__main__":
    sys.exit(main())
