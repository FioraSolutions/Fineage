#!/usr/bin/env python3
"""Unit tests for check-major-town-tile-integrity.py (FIN-1040)."""
from __future__ import annotations

import importlib.util
import sys
import tempfile
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
GUARD = REPO / "scripts" / "check-major-town-tile-integrity.py"


def load_guard():
    spec = importlib.util.spec_from_file_location("check_major_town_tile_integrity", GUARD)
    assert spec and spec.loader
    mod = importlib.util.module_from_spec(spec)
    sys.modules[spec.name] = mod
    spec.loader.exec_module(mod)
    return mod


class MajorTownTileIntegrityTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls) -> None:
        cls.guard = load_guard()

    def test_catalog_and_baseline_load(self) -> None:
        towns = self.guard.load_towns(REPO / "l2-unity/docs/interlude-ref/world/major-town-center-tiles.tsv")
        self.assertEqual(len(towns), 17)
        unbaked, missing_deco = self.guard.load_baseline(REPO / "scripts/major-town-tile-integrity-baseline.txt")
        self.assertEqual(len(unbaked), 6)
        self.assertEqual(len(missing_deco), 0)

    def test_baseline_sections_parse(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            baseline_path = Path(tmp) / "baseline.txt"
            baseline_path.write_text(
                "# section:unbaked_tile\n21_16\n# section:missing_deco\n20_23\n",
                encoding="utf-8",
            )
            unbaked, missing_deco = self.guard.load_baseline(baseline_path)
            self.assertEqual(unbaked, {"21_16"})
            self.assertEqual(missing_deco, {"20_23"})


if __name__ == "__main__":
    unittest.main()