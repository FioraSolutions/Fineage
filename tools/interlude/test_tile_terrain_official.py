#!/usr/bin/env python3
from __future__ import annotations

import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import tile_terrain_official as off  # noqa: E402


class PlacementTests(unittest.TestCase):
    def test_15_21_shifts_location_to_streaming_grid(self) -> None:
        official = off.load_official("15_21")
        dumped = official.location
        placed = off.resolve_placement("15_21", dumped, official)
        gx, gy = off.grid_location_xy("15_21")
        self.assertAlmostEqual(placed[0], gx)
        self.assertAlmostEqual(placed[1], gy)
        self.assertEqual(placed[2], dumped[2])

    def test_21_19_leaves_location_unchanged(self) -> None:
        official = off.load_official("21_19")
        placed = off.resolve_placement("21_19", official.location, official)
        self.assertEqual(placed, official.location)


if __name__ == "__main__":
    unittest.main()