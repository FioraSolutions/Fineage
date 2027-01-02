#!/usr/bin/env python3
import os
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
import sys

sys.path.insert(0, os.path.join(HERE, "lib"))
import tree_sway_materials as tsm  # noqa: E402


class TreeSwayMaterials(unittest.TestCase):
    def test_speaking_tree_leaf_frequency(self):
        exp = tsm.load_slot_expectations()
        hit = exp.get(("speaking_tree_t", "msleaf1_1"))
        self.assertIsNotNone(hit, "msleaf1_1 on sway mesh")
        self.assertEqual("tree_leaf", hit.family)
        self.assertAlmostEqual(15.0, hit.sway_speed)

    def test_field_deco_grass_shader_leaf(self):
        exp = tsm.load_slot_expectations()
        hit = exp.get(("field_deco_t", "dion_grass011_1"))
        if hit is None:
            self.skipTest("slot row not in bake")
        self.assertEqual("tree_leaf", hit.family)
        self.assertAlmostEqual(5.0, hit.sway_speed)

    def test_bark_speed_is_one(self):
        exp = tsm.load_slot_expectations()
        bark = [e for e in exp.values() if e.family == "tree_bark"]
        self.assertGreater(len(bark), 0)
        for e in bark[:20]:
            self.assertAlmostEqual(tsm.BARK_SWAY_SPEED, e.sway_speed, msg=e.material_name)


if __name__ == "__main__":
    unittest.main()