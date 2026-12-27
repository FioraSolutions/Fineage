#!/usr/bin/env python3
"""CI guard: StreamingAssets/Data/Meta/SkillVisual/effect-prefabs.txt matches the imported effect prefabs.

The EditMode test SkillVisualCatalogEditModeTests.Streaming_tables_match_the_interlude_sources_and_prefab_scan
already asserts this, but unity-editmode is not a merge gate for PRs into dev, so a PR that imports a new
effect prefab without re-running tools/interlude-extract/build_skill_visual_runtime.py used to land red on
dev and stay red. This guard runs in ci-client-guards.sh (pr-sanity + build-and-test), so the drift fails
on the PR that causes it.

Rules mirror the test and tools/interlude-extract/effect_prefab_resolver.py:
  * key   = prefab file name without .prefab, lowercased (duplicates collapse into one key)
  * value = Interlude-backed Resources path from choose_prefab_resource_path (manifest + placement + .uc)
"""
from __future__ import annotations

import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
INDEX = ROOT / "l2-unity" / "Assets" / "StreamingAssets" / "Data" / "Meta" / "SkillVisual" / "effect-prefabs.txt"
HEADER = "asset_key\tresources_path"

sys.path.insert(0, str(ROOT / "tools" / "interlude-extract"))
from effect_prefab_resolver import build_effect_prefab_index, scan_prefab_paths  # noqa: E402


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

    prefabs = scan_prefab_paths()
    expected = build_effect_prefab_index()
    index = read_index()

    errors: list[str] = []
    if len(prefabs) != len(index):
        errors.append(
            f"index has {len(index)} keys, {len(prefabs)} distinct prefab names exist under "
            f"{(ROOT / 'l2-unity' / 'Assets' / 'Resources' / 'Data' / 'Effects').relative_to(ROOT)}"
        )

    for key in sorted(prefabs):
        actual = index.get(key)
        want = expected[key]
        if actual is None:
            errors.append(f"missing from index: {key} -> {want}")
        elif actual != want:
            errors.append(f"{key}: index has {actual!r}, resolver chooses {want!r}")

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