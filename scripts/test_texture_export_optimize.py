#!/usr/bin/env python3
"""Unit tests for texture_export_optimize (#2418)."""
from __future__ import annotations

import sys
import tempfile
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(REPO / "scripts" / "lib"))

from texture_export_optimize import fit_max_edge, optimize_image_file  # noqa: E402


class FitMaxEdgeTests(unittest.TestCase):
    def test_no_upscale(self):
        self.assertEqual(fit_max_edge(512, 256, 2048), (512, 256))

    def test_downscale_wide(self):
        self.assertEqual(fit_max_edge(4096, 512, 2048), (2048, 256))


class OptimizeFileTests(unittest.TestCase):
    def test_valakas_sized_export_shrinks(self):
        from PIL import Image  # noqa: PLC0415

        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "valakas_t00_sp.png"
            Image.new("RGBA", (4096, 4096), (40, 20, 10, 255)).save(path)
            before = path.stat().st_size
            res = optimize_image_file(path, max_edge=2048)
            self.assertEqual(res.after_size, (2048, 2048))
            self.assertLess(res.after_bytes, before)


if __name__ == "__main__":
    unittest.main()