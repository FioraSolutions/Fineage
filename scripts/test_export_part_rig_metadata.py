#!/usr/bin/env python3
import importlib.util
import sys
import unittest
from pathlib import Path

_REPO = Path(__file__).resolve().parents[1]
_SPEC = importlib.util.spec_from_file_location(
    "export_part_rig_metadata",
    _REPO / "tools/interlude/export_part_rig_metadata.py",
)
gen = importlib.util.module_from_spec(_SPEC)
assert _SPEC.loader is not None
sys.modules[_SPEC.name] = gen
_SPEC.loader.exec_module(gen)


class ResolveIndependentAttachmentTests(unittest.TestCase):
    def setUp(self):
        self.canon = {"bip01_head": ((0, 0, 0), (0, 0, 0, 1)), "bip01_pelvis": ((0, 0, 0), (0, 0, 0, 1))}

    def test_bh_suffix_maps_to_head(self):
        target, bone, _ = gen.resolve_independent_attachment("FElf_m000_m00_bh", self.canon)
        self.assertEqual(target, "Head")
        self.assertEqual(bone, "Bip01_head")

    def test_accessory_a_suffix_maps_to_head_only_for_lineage_accessory(self):
        target, bone, _ = gen.resolve_independent_attachment(
            "MFighter_pledge_cap2_m001_a", self.canon, lineage_accessory=True
        )
        self.assertEqual(target, "Head")
        self.assertEqual(bone, "Bip01_head")
        with self.assertRaises(ValueError):
            gen.resolve_independent_attachment("MFighter_pledge_cap2_m001_a", self.canon, lineage_accessory=False)

    def test_l_ad_maps_to_pelvis(self):
        target, bone, _ = gen.resolve_independent_attachment("FElf_m011_l_ad00", self.canon)
        self.assertEqual(target, "Pelvis")
        self.assertEqual(bone, "Bip01_Pelvis")


if __name__ == "__main__":
    unittest.main()