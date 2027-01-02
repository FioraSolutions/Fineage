#!/usr/bin/env python3
from __future__ import annotations

import sys
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(REPO / "scripts" / "lib"))
from shader_world_diffuse import (  # noqa: E402
    diffuse_short_name,
    diffuse_texture_reference,
    is_mask_or_side_shader_stem,
)


class ShaderWorldDiffuseTests(unittest.TestCase):
    def test_diffuse_reference(self):
        text = "Diffuse = Texture'dion_punish_t.execution_tx.hope_gray09'\nOutputBlending = OB_Masked (1)\n"
        self.assertEqual(diffuse_texture_reference(text), "dion_punish_t.execution_tx.hope_gray09")
        self.assertEqual(diffuse_short_name("dion_punish_t.execution_tx.hope_gray09"), "hope_gray09")

    def test_mask_side_stem(self):
        self.assertTrue(is_mask_or_side_shader_stem("hope_gray09_mask"))
        self.assertTrue(is_mask_or_side_shader_stem("hope_gray08_side"))
        self.assertFalse(is_mask_or_side_shader_stem("tree_gray18"))


if __name__ == "__main__":
    unittest.main()