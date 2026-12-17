#!/usr/bin/env python3
import json
import tempfile
import unittest
from pathlib import Path

from qualify_staticmesh_props_materials import (
    material_tokens_for_mesh,
    patch_props_text,
    qualify_props_file,
)


class QualifyStaticMeshPropsTest(unittest.TestCase):
    def test_gl_p_gate_o_metal_token(self):
        dump = Path(__file__).resolve().parents[2] / "l2-unity/docs/interlude-ref/world/gludio_port_s.json"
        if not dump.is_file():
            self.skipTest("gludio_port_s.json not on disk")
        doc = json.loads(dump.read_text(encoding="utf-8"))
        tokens = material_tokens_for_mesh(doc, "gl_p_gate")
        self.assertEqual(tokens[9], "Texture'V_Obj_T.Etc.O_metal'")

    def test_same_package_texture_is_qualified(self):
        dump = Path(__file__).resolve().parents[2] / "l2-unity/docs/interlude-ref/world/gludio_port_s.json"
        sp = Path.home() / "Projects/l2-ref/interlude/StaticMeshes/sp_lighthouse.json"
        path = sp if sp.is_file() else None
        if path is None:
            self.skipTest("sp_lighthouse.json not on disk")
        doc = json.loads(path.read_text(encoding="utf-8"))
        tokens = material_tokens_for_mesh(doc, "sp_lighthouse001")
        self.assertTrue(tokens[0].startswith("Texture'sp_lighthouse."))

    def test_patch_replaces_group_only_path(self):
        text = "Materials[1] = { Material=Texture'Etc.O_metal', EnableCollision=true }\n"
        new, n, diffs = patch_props_text(text, ["Texture'V_Obj_T.Etc.O_metal'"])
        self.assertEqual(n, 1)
        self.assertIn("V_Obj_T.Etc.O_metal", new)
        self.assertEqual(diffs[0], ("Etc.O_metal", "V_Obj_T.Etc.O_metal"))


if __name__ == "__main__":
    unittest.main()