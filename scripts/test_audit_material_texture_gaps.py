#!/usr/bin/env python3
from __future__ import annotations

import sys
import tempfile
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(REPO / "scripts" / "lib"))
from audit_material_texture_gaps import (  # noqa: E402
    missing_shader_props,
    missing_texture_pngs,
    parse_ue_texture_reference,
    texture_stems_from_baseline,
)


class AuditMaterialTextureGapsTests(unittest.TestCase):
    def test_grouped_texture_reference_uses_first_and_last_segment(self):
        self.assertEqual(parse_ue_texture_reference("Giran_Village_T.grp.w1"), ("Giran_Village_T", "w1"))
        text = (
            "material_texture\t22_22\tGiran_Village_S.Foo:slot0:Texture:Giran_Village_T.grp.w1\n"
        )
        stems = texture_stems_from_baseline(text, package="Giran_Village_T")
        self.assertEqual(stems, {"giran_village_t": {"w1"}})

    def test_texture_stems_from_baseline_filters_package(self):
        text = (
            "material_texture\t22_22\tGiran_Village_S.Foo:slot0:Texture:Giran_Village_T.Giran_wall13\n"
            "material_texture\t22_22\tGiran_Village_S.Foo:slot1:Shader:interior_B_t.z_carpet01\n"
            "material_texture\t22_22\tGiran_Village_S.Foo:slot2:Texture:Hunter_Village_T.Ht_Vi_11\n"
        )
        giran = texture_stems_from_baseline(text, package="Giran_Village_T")
        self.assertEqual(giran, {"giran_village_t": {"Giran_wall13"}})
        all_pkgs = texture_stems_from_baseline(text)
        self.assertIn("giran_village_t", all_pkgs)
        self.assertIn("hunter_village_t", all_pkgs)

    def test_missing_texture_pngs(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            giran = root / "Giran_Village_t"
            giran.mkdir()
            (giran / "Giran_wall01.png").write_bytes(b"x")
            absent = missing_texture_pngs(
                {"giran_village_t": {"Giran_wall01", "Giran_wall13"}},
                textures_root=root,
            )
            self.assertEqual(absent, {"giran_village_t": {"Giran_wall13"}})

    def test_missing_shader_props(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            pkg = root / "pkg_t" / "Shader"
            pkg.mkdir(parents=True)
            (pkg / "have.props.txt").write_bytes(b"x")
            absent = missing_shader_props(
                {"pkg_t": {"have", "need"}},
                textures_root=root,
            )
            self.assertEqual(absent, {"pkg_t": {"need"}})


if __name__ == "__main__":
    unittest.main()