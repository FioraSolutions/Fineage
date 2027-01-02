#!/usr/bin/env python3
from __future__ import annotations

import sys
import tempfile
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(REPO / "scripts" / "lib"))
from shader_world_diffuse import (  # noqa: E402
    _final_blend_leaf_texture,
    diffuse_short_name,
    diffuse_texture_reference,
    is_mask_or_side_shader_stem,
    is_ob_masked_shader_props,
    iter_world_ob_masked_static_mesh_shader_props,
)

_ADEN_NA_DETAIL_MASK = (
    "Diffuse = FinalBlend'aden.na_detail_ALPHA'\n"
    "OutputBlending = OB_Masked (1)\n"
)


class ShaderWorldDiffuseTests(unittest.TestCase):
    def test_diffuse_reference(self):
        text = "Diffuse = Texture'dion_punish_t.execution_tx.hope_gray09'\nOutputBlending = OB_Masked (1)\n"
        self.assertEqual(diffuse_texture_reference(text), "dion_punish_t.execution_tx.hope_gray09")
        self.assertEqual(diffuse_short_name("dion_punish_t.execution_tx.hope_gray09"), "hope_gray09")

    def test_final_blend_missing_props_returns_none(self):
        with tempfile.TemporaryDirectory() as td:
            root = Path(td)
            (root / "pkg_a" / "Shader").mkdir(parents=True)
            ref = _final_blend_leaf_texture("missing.blend", "pkg_a", root)
            self.assertIsNone(ref)

    def test_final_blend_honors_cross_package_prefix(self):
        with tempfile.TemporaryDirectory() as td:
            root = Path(td)
            cross = root / "other_pkg" / "FinalBlend"
            cross.mkdir(parents=True)
            (cross / "blend01.props.txt").write_text(
                "Material = Texture'other_pkg.leaf_tex'\n", encoding="utf-8"
            )
            (root / "shader_pkg" / "Shader").mkdir(parents=True)
            ref = _final_blend_leaf_texture("other_pkg.blend01", "shader_pkg", root)
            self.assertEqual(ref, "other_pkg.leaf_tex")

    def test_final_blend_diffuse_resolves_leaf_texture(self):
        repo = Path(__file__).resolve().parents[1]
        tex_root = repo / "l2-unity/Assets/Resources/Data/Textures"
        ref = diffuse_texture_reference(
            _ADEN_NA_DETAIL_MASK,
            shader_package="aden_memorial_t",
            textures_root=tex_root,
        )
        self.assertEqual(ref, "aden.nationalC_detail")
        self.assertEqual(diffuse_short_name(ref), "nationalC_detail")

    def test_mask_side_stem(self):
        self.assertTrue(is_mask_or_side_shader_stem("hope_gray09_mask"))
        self.assertTrue(is_mask_or_side_shader_stem("hope_gray08_side"))
        self.assertFalse(is_mask_or_side_shader_stem("tree_gray18"))

    def test_ob_masked_static_mesh_includes_dion_finial_shaders(self):
        repo = Path(__file__).resolve().parents[1]
        tex_root = repo / "l2-unity/Assets/Resources/Data/Textures"
        role_tsv = (
            repo
            / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/staticmesh-material-shader-role.tsv"
        )
        stems = {
            p.name[: -len(".props.txt")].lower()
            for p in iter_world_ob_masked_static_mesh_shader_props(tex_root, role_tsv)
        }
        self.assertIn("di_deco04_2sm", stems)
        self.assertIn("di_deco06_2sm", stems)
        props = (
            tex_root
            / "dion_northvillage_t"
            / "Shader"
            / "di_deco06_2sm.props.txt"
        ).read_text(encoding="utf-8")
        self.assertTrue(is_ob_masked_shader_props(props))


if __name__ == "__main__":
    unittest.main()