#!/usr/bin/env python3
from __future__ import annotations

import importlib.util
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
GUARD = ROOT / "scripts" / "check-finder-copy-asset-names.py"


def load_guard():
    spec = importlib.util.spec_from_file_location("check_finder_copy_asset_names", GUARD)
    mod = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    spec.loader.exec_module(mod)
    return mod


class FinderCopyAssetGuardTests(unittest.TestCase):
    def test_finder_name_pattern(self) -> None:
        guard = load_guard()
        self.assertIsNotNone(guard.FINDER_NAME.search("foo 1.png"))
        self.assertIsNotNone(guard.FINDER_NAME.search("foo 2.mat.meta"))
        self.assertIsNone(guard.FINDER_NAME.search("skill0049.png"))

    def test_icon_folder_rejects_finder_copy(self) -> None:
        guard = load_guard()
        with tempfile.TemporaryDirectory() as tmp:
            icon = Path(tmp) / "Icon"
            icon.mkdir()
            (icon / "etc_adena_i00 1.png").write_bytes(b"")
            hits = guard.iter_finder_named_files(icon)
            self.assertEqual(1, len(hits))

    def test_new_non_icon_copy_not_in_baseline_fails_check(self) -> None:
        guard = load_guard()
        with tempfile.TemporaryDirectory() as tmp:
            baseline = Path(tmp) / "baseline.txt"
            baseline.write_text("# empty shrink-only\n", encoding="utf-8")
            assets = Path(tmp) / "Assets"
            ui = assets / "Resources/Data/UI"
            ui.mkdir(parents=True)
            (ui / "Tab_DF_bg 1.png").write_bytes(b"")
            # Patch module roots for an isolated check
            old_assets, old_icon = guard.ASSETS, guard.ICON_DIR
            guard.ASSETS = assets
            guard.ICON_DIR = assets / "Resources/Data/SysTextures/Icon"
            guard.ICON_DIR.mkdir(parents=True, exist_ok=True)
            try:
                errors = guard.check(baseline)
            finally:
                guard.ASSETS, guard.ICON_DIR = old_assets, old_icon
            self.assertTrue(any("new Finder-copy" in e for e in errors))


if __name__ == "__main__":
    unittest.main()