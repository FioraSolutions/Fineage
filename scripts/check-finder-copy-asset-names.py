#!/usr/bin/env python3
"""Reject macOS Finder duplicate filenames (`foo 1.png`) under client Assets (Refs #2034).

Icon folder: zero tolerance — no ` <n>` stems (canonical Interlude icon names have no spaces).
Elsewhere under ``l2-unity/Assets``: shrink-only baseline of known legacy copies; any new match fails CI.

  python3 scripts/check-finder-copy-asset-names.py --self-test
  python3 -m unittest -q scripts/test_check_finder_copy_asset_names.py
  python3 scripts/check-finder-copy-asset-names.py --check
"""
from __future__ import annotations

import argparse
import re
import sys
import tempfile
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
ASSETS = REPO / "l2-unity" / "Assets"
ICON_DIR = ASSETS / "Resources" / "Data" / "SysTextures" / "Icon"
DEFAULT_BASELINE = REPO / "scripts" / "finder-copy-asset-baseline.txt"

# Issue #2034: Finder appends " 1", " 2", … before the extension.
FINDER_NAME = re.compile(
    r" \d+\.(png|txt|dds|mat|prefab|asset|fbx)(\.meta)?$",
    re.IGNORECASE,
)


def rel_under_assets(path: Path) -> str:
    return "l2-unity/Assets/" + path.relative_to(ASSETS).as_posix()


def iter_finder_named_files(root: Path) -> list[Path]:
    if not root.is_dir():
        return []
    out: list[Path] = []
    for path in root.rglob("*"):
        if not path.is_file():
            continue
        if FINDER_NAME.search(path.name):
            out.append(path)
    return sorted(out)


def load_baseline(path: Path) -> set[str]:
    if not path.is_file():
        raise FileNotFoundError(f"baseline missing: {path}")
    allowed: set[str] = set()
    for raw in path.read_text(encoding="utf-8").splitlines():
        line = raw.strip()
        if line and not line.startswith("#"):
            allowed.add(line.replace("\\", "/"))
    return allowed


def write_baseline_from_disk(path: Path) -> int:
    lines = [
        "# macOS Finder copy artifacts (`<name> 1.png`, …) still on disk outside SysTextures/Icon.",
        "# Shrink-only: delete the asset and remove its line when cleaning up; never add lines.",
    ]
    for file_path in iter_finder_named_files(ASSETS):
        rel = rel_under_assets(file_path)
        if rel.startswith("l2-unity/Assets/Resources/Data/SysTextures/Icon/"):
            continue
        lines.append(rel)
    path.write_text("\n".join(lines) + "\n", encoding="utf-8")
    print(f"wrote {len(lines) - 2} baseline entries to {path.relative_to(REPO)}")
    return 0


def check(baseline_path: Path) -> list[str]:
    errors: list[str] = []
    icon_hits = iter_finder_named_files(ICON_DIR)
    if icon_hits:
        sample = ", ".join(rel_under_assets(p) for p in icon_hits[:8])
        errors.append(
            f"SysTextures/Icon must have zero Finder-copy names (#2034); found {len(icon_hits)}: {sample}"
            + (" ..." if len(icon_hits) > 8 else "")
        )

    allowed = load_baseline(baseline_path)
    current_non_icon = {
        rel_under_assets(p)
        for p in iter_finder_named_files(ASSETS)
        if not rel_under_assets(p).startswith("l2-unity/Assets/Resources/Data/SysTextures/Icon/")
    }
    orphans = sorted(current_non_icon - allowed)
    if orphans:
        errors.append(
            "new Finder-copy asset name under l2-unity/Assets (not in shrink-only baseline): "
            + ", ".join(orphans[:12])
            + (" ..." if len(orphans) > 12 else "")
        )
    stale = sorted(allowed - current_non_icon)
    for rel in stale:
        errors.append(
            f"baseline lists {rel} but file is gone — delete its line from "
            f"{baseline_path.relative_to(REPO)} (list only shrinks)"
        )
    return errors


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--baseline", type=Path, default=DEFAULT_BASELINE)
    parser.add_argument("--check", action="store_true")
    parser.add_argument("--write-baseline", action="store_true", help="refresh shrink-only backlog (maintainers)")
    parser.add_argument("--self-test", action="store_true")
    args = parser.parse_args()

    if args.self_test:
        allowed = load_baseline(args.baseline)
        assert allowed
        assert FINDER_NAME.search("Frame_DF_Hor_Small_Center 1.png")
        with tempfile.TemporaryDirectory() as tmp:
            icon = Path(tmp) / "Icon"
            icon.mkdir()
            (icon / "x 1.png").write_bytes(b"")
            hits = iter_finder_named_files(icon)
            assert len(hits) == 1
        # Inject a fake new copy: check() must fail on icon hits
        fake_icon = ICON_DIR
        if fake_icon.is_dir():
            probe = fake_icon / ".finder-copy-guard-probe 1.png"
            try:
                probe.write_bytes(b"")
                errs = check(args.baseline)
                assert any("SysTextures/Icon" in e for e in errs), errs
            finally:
                probe.unlink(missing_ok=True)
        print("check-finder-copy-asset-names: self-test ok")
        return 0

    if args.write_baseline:
        return write_baseline_from_disk(args.baseline)

    if not args.check:
        parser.print_help()
        return 2

    errors = check(args.baseline)
    if errors:
        for err in errors:
            print(err, file=sys.stderr)
        return 1
    allowed = load_baseline(args.baseline)
    print(
        f"check-finder-copy-asset-names: OK "
        f"(icon folder clean; baseline legacy={len(allowed)} non-icon Finder copies)"
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())