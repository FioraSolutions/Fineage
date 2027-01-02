#!/usr/bin/env python3
"""Unit tests for prepare_interlude_tile QuadVisibilityBitmap resolution (Refs #2713)."""
from __future__ import annotations

import sys
import tempfile
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(REPO / "tools" / "interlude"))

import prepare_interlude_tile as pit  # noqa: E402


class PrepareQuadVisibilityTests(unittest.TestCase):
    def test_giran_22_22_catalog_matches_retail_hidden_count(self) -> None:
        catalog = pit.QUAD_VIS_CATALOG / "22_22.quadvisibility.txt"
        self.assertTrue(catalog.is_file(), catalog)
        words = pit.load_quad_visibility(catalog)
        assert words is not None
        self.assertEqual(2048, len(words))
        self.assertEqual(3814, pit._hidden_quad_count(words))

    def test_resolve_uses_catalog_when_extract_sidecar_missing(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            extract = Path(tmp)
            words = pit.resolve_quad_visibility_words("22_22", extract)
            self.assertEqual(3814, pit._hidden_quad_count(words))
            self.assertTrue((extract / "quadvisibility.txt").is_file())


if __name__ == "__main__":
    unittest.main()
