#!/usr/bin/env python3
"""Unit tests for check-dion-20-22-city-wall-material-slots.py (#3541)."""
from __future__ import annotations

import importlib.util
import sys
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
GUARD = REPO / "scripts" / "check-dion-20-22-city-wall-material-slots.py"


def load_guard():
    spec = importlib.util.spec_from_file_location("check_dion_20_22_city_wall", GUARD)
    assert spec and spec.loader
    mod = importlib.util.module_from_spec(spec)
    sys.modules[spec.name] = mod
    spec.loader.exec_module(mod)
    return mod


class Dion2022CityWallMaterialSlotsTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls) -> None:
        cls.guard = load_guard()

    def test_committed_prefab_passes_after_fix(self) -> None:
        text = self.guard.PREFAB.read_text(encoding="utf-8")
        actors = self.guard.parse_wall_obj_actors(text)
        self.assertGreaterEqual(len(actors), 12)
        errors = self.guard.collect_errors(actors)
        self.assertEqual(errors, [], "\n".join(errors))


if __name__ == "__main__":
    unittest.main()