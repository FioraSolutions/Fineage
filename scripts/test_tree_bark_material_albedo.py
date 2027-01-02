#!/usr/bin/env python3
import os
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
import sys

sys.path.insert(0, os.path.join(HERE, "lib"))
import tree_bark_material_albedo as tba  # noqa: E402


class TreeBarkMaterialAlbedo(unittest.TestCase):
    def test_gludio_tree6_bark1_guid_matches_png(self):
        mat = tba.TEX_ROOT / "gludio_tree_t" / "Materials" / "gludio_tree6_bark1.mat"
        png = tba.TEX_ROOT / "gludio_tree_t" / "gludio_tree6_bark1.png"
        self.assertTrue(mat.is_file() and png.is_file())
        self.assertEqual(tba.png_guid(png), tba.mat_base_map_guid(mat))

    def test_no_stale_sway_bark_albedo(self):
        mismatches = tba.find_mismatches()
        self.assertEqual([], mismatches)


if __name__ == "__main__":
    unittest.main()