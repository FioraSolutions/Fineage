#!/usr/bin/env python3
"""Unit tests for l2_alpha_test_reference_index."""

from __future__ import annotations

import sys
import unittest
from pathlib import Path

_REPO = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(_REPO / "scripts" / "lib"))

from l2_alpha_test_reference_index import (  # noqa: E402
    iter_cutout_texture_asset_paths,
    preserves_coverage,
    short_name,
    try_get,
)


class L2AlphaTestReferenceIndexTests(unittest.TestCase):
    def test_short_name(self) -> None:
        self.assertEqual(short_name("speaking_tree_t.msleaf1"), "msleaf1")
        self.assertEqual(short_name("leaf"), "leaf")

    def test_preserves_coverage(self) -> None:
        self.assertFalse(preserves_coverage(0.0))
        self.assertTrue(preserves_coverage(1 / 255))

    def test_speaking_tree_leaf_indexed(self) -> None:
        ref = try_get("Assets/Resources/Data/Textures/speaking_tree_t/msleaf1.png")
        self.assertIsNotNone(ref)
        assert ref is not None
        self.assertAlmostEqual(ref, 0.0, places=6)

    def test_cutout_list_non_empty(self) -> None:
        rows = iter_cutout_texture_asset_paths()
        self.assertGreater(len(rows), 100)
        paths = {p for p, _ in rows}
        self.assertIn("Assets/Resources/Data/Textures/speaking_tree_t/msleaf3.png", paths)


if __name__ == "__main__":
    unittest.main()