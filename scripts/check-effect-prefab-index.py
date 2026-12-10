#!/usr/bin/env python3
"""CI guard: StreamingAssets/Data/Meta/SkillVisual/effect-prefabs.txt matches the imported effect prefabs.

The EditMode test SkillVisualCatalogEditModeTests.Streaming_tables_match_the_interlude_sources_and_prefab_scan
already asserts this, but unity-editmode is not a merge gate for PRs into dev, so a PR that imports a new
effect prefab without re-running tools/interlude-extract/build_skill_visual_runtime.py used to land red on
dev and stay red. This guard runs in ci-client-guards.sh (pr-sanity + build-and-test), so the drift fails
on the PR that causes it.

Rules mirror the test and the generator exactly:
  * key   = prefab file name without .prefab, lowercased (duplicates collapse into one key)
  * value = shortest resources-relative path without .prefab; ties broken by ordinal compare
            (SkillVisualCatalog.ChoosePrefabResourcePath / generator `paths.sort(key=(len(p), p))`)
"""
from __future__ import annotations

import os
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
EFFECTS = ROOT / "l2-unity" / "Assets" / "Resources" / "Data" / "Effects"
RESOURCES = ROOT / "l2-unity" / "Assets" / "Resources"
INDEX = ROOT / "l2-unity" / "Assets" / "StreamingAssets" / "Data" / "Meta" / "SkillVisual" / "effect-prefabs.txt"
HEADER = "asset_key\tresources_path"


def scan_prefabs() -> dict[str, list[str]]:
    by_name: dict[str, list[str]] = {}
    for dirpath, _, files in os.walk(EFFECTS):
        for name in files:
            if not name.endswith(".prefab"):
                continue
            key = name[: -len(".prefab")].lower()
            rel = (Path(dirpath) / name).relative_to(RESOURCES).as_posix()[: -len(".prefab")]
            by_name.setdefault(key, []).append(rel)
    return by_name


def choose(paths: list[str]) -> str:
    best = None
    for path in paths:
        if best is None or len(path) < len(best) or (len(path) == len(best) and path < best):
            best = path
    return best


def read_index() -> dict[str, str]:
    rows: dict[str, str] = {}
    lines = INDEX.read_text(encoding="utf-8").splitlines()
    if not lines or lines[0] != HEADER:
        raise SystemExit(f"{INDEX.relative_to(ROOT)}: first line must be {HEADER!r}, got {lines[0] if lines else '<empty>'!r}")
    for i, line in enumerate(lines[1:], start=2):
        if not line.strip():
            continue
        fields = line.split("\t")
        if len(fields) != 2:
            raise SystemExit(f"{INDEX.relative_to(ROOT)}:{i}: expected 2 tab-separated fields, got {len(fields)}")
        key, path = fields
        if key in rows:
            raise SystemExit(f"{INDEX.relative_to(ROOT)}:{i}: duplicate asset_key {key!r}")
        rows[key] = path
    return rows


def main() -> int:
    if not INDEX.is_file():
        print(f"check-effect-prefab-index: missing {INDEX.relative_to(ROOT)}", file=sys.stderr)
        return 1

    prefabs = scan_prefabs()
    index = read_index()

    errors: list[str] = []
    if len(prefabs) != len(index):
        errors.append(
            f"index has {len(index)} keys, {len(prefabs)} distinct prefab names exist under "
            f"{EFFECTS.relative_to(ROOT)}"
        )

    for key in sorted(prefabs):
        expected = choose(prefabs[key])
        actual = index.get(key)
        if actual is None:
            errors.append(f"missing from index: {key} -> {expected}")
        elif actual != expected:
            errors.append(f"{key}: index has {actual!r}, prefab scan chooses {expected!r}")

    for key in sorted(set(index) - set(prefabs)):
        errors.append(f"index row without a prefab: {key} -> {index[key]}")

    if errors:
        print(
            "check-effect-prefab-index: effect-prefabs.txt drifted from the imported prefabs.\n"
            "Re-run: python3 tools/interlude-extract/build_skill_visual_runtime.py",
            file=sys.stderr,
        )
        for line in errors[:40]:
            print("  " + line, file=sys.stderr)
        if len(errors) > 40:
            print(f"  ... and {len(errors) - 40} more", file=sys.stderr)
        return 1

    print(f"check-effect-prefab-index: ok ({len(index)} prefab keys)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
