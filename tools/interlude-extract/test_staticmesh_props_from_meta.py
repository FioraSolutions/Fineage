#!/usr/bin/env python3
import importlib.util
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]


def load_module():
    spec = importlib.util.spec_from_file_location(
        "staticmesh_props_from_meta",
        REPO / "tools/interlude-extract/staticmesh_props_from_meta.py",
    )
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


class StaticMeshPropsFromMetaTests(unittest.TestCase):
    def setUp(self):
        self.mod = load_module()

    def test_gl_c_bs_slot_21_chim_deco(self):
        slots = self.mod.parse_slots(self.mod.SLOTS_TSV)
        coll = self.mod.parse_collision(self.mod.COLLISION_TSV)
        ref = "gl_cv_s.gl_c_bs"
        body = self.mod.render_props(slots[ref], coll[ref])
        self.assertIn("Materials[21] =", body)
        self.assertIn("Material = Texture'Gl_CV_T.Gl_CV_chim_deco'", body)

    def test_find_fbx_path_is_case_insensitive(self):
        pkg = self.mod.find_pkg_dir("gl_cv_s")
        self.assertIsNotNone(pkg)
        fbx = self.mod.find_fbx_path(pkg, "gl_c_bs")
        self.assertIsNotNone(fbx)
        self.assertEqual(fbx.stem, "GL_C_BS")


if __name__ == "__main__":
    unittest.main()