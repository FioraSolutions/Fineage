#!/usr/bin/env python3
import os
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
import sys

sys.path.insert(0, os.path.join(HERE, "lib"))
import committed_mat_albedo_guids as cma  # noqa: E402


class DionCommittedMatAlbedo(unittest.TestCase):
    def test_di_tent02_guid_matches_png(self):
        mat = cma.TEX_ROOT / "dion_v_tx" / "Materials" / "di_tent02.mat"
        png = cma.TEX_ROOT / "dion_v_tx" / "di_tent02.png"
        self.assertTrue(mat.is_file() and png.is_file())
        self.assertEqual(cma.png_guid(png), cma.mat_base_map_guid(mat))

    def test_di_s_roof_t_shader_diffuse_guid_matches_png(self):
        mat = cma.TEX_ROOT / "dion_sv_t" / "Materials" / "di_s_roof_t.mat"
        roof = cma.TEX_ROOT / "dion_sv_t" / "di_s_roof.png"
        self.assertTrue(mat.is_file() and roof.is_file())
        self.assertEqual(cma.png_guid(roof), cma.mat_base_map_guid(mat))

    def test_no_stale_dion_town_albedo(self):
        self.assertEqual([], cma.find_mismatches())


class WorldCommittedMatAlbedo(unittest.TestCase):
    def test_iter_all_world_material_mats_covers_committed_tsv(self):
        rows = cma.iter_committed_mat_rows()
        indexed = {(p, n) for p, n, _ in cma.iter_all_world_material_mats()}
        missing = 0
        for pkg, name, mat in rows:
            if mat.is_file() and (pkg, name) not in indexed:
                missing += 1
        self.assertEqual(0, missing, f"{missing} committed rows not in world iterator")

    def test_mat_base_map_treats_fileid_zero_as_unbound(self):
        mat = cma.SM_ROOT / "Giran_Village_S" / "Materials" / "Giran_wall13.mat"
        if not mat.is_file():
            self.skipTest("giran fork mat absent")
        self.assertIsNone(cma.mat_base_map_guid(mat))

    def test_no_stale_world_albedo_bindings(self):
        repairable = [m for m in cma.find_world_albedo_mismatches() if not m.skip_repair]
        self.assertEqual([], repairable)


if __name__ == "__main__":
    unittest.main()