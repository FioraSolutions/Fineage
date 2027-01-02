#!/usr/bin/env python3
from __future__ import annotations

import sys
import tempfile
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(REPO / "scripts" / "lib"))
import audit_material_texture_gaps as amtg  # noqa: E402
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

    def test_missing_shader_props_when_textures_root_absent(self):
        absent = missing_shader_props(
            {"pkg_t": {"stem"}},
            textures_root=Path("/path/that/does/not/exist"),
        )
        self.assertEqual(absent, {"pkg_t": {"stem"}})

    def test_shader_resolved_props_path_without_double_txt_suffix(self):
        rel_no_ext = "Data/Textures/pkg_t/Shader/foo.props"
        rel_with_txt = f"{rel_no_ext}.txt"
        tracked = {f"l2-unity/Assets/Resources/{rel_with_txt}"}
        kwargs = dict(committed={}, props_paths={("pkg_t", "foo"): rel_with_txt}, tracked=tracked)
        self.assertTrue(amtg._shader_resolved("pkg_t", "foo", **kwargs))
        kwargs["props_paths"] = {("pkg_t", "foo"): rel_no_ext}
        self.assertTrue(amtg._shader_resolved("pkg_t", "foo", **kwargs))
        self.assertFalse(
            amtg._shader_resolved(
                "pkg_t",
                "foo",
                committed={},
                props_paths={("pkg_t", "foo"): rel_with_txt},
                tracked=set(),
            )
        )

    def test_load_committed_mats_skips_short_and_comment_lines(self):
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "committed.tsv"
            path.write_text(
                "package\tname\tasset_path\n"
                "# comment\n"
                "pkg\tonly_two_cols\n"
                "good_pkg\tgood_name\tAssets/Foo.mat\n",
                encoding="utf-8",
            )
            with unittest.mock.patch.object(amtg, "COMMITTED_TSV", path):
                loaded = amtg._load_committed_mats()
            self.assertEqual(loaded, {("good_pkg", "good_name"): "Assets/Foo.mat"})

    def test_load_texture_paths_skips_malformed_rows(self):
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "tex.tsv"
            path.write_text(
                "name\tpackage\tresource_path\n"
                "n1\tp1\n"
                "texA\tpkgA\tData/Textures/pkgA/texA\n",
                encoding="utf-8",
            )
            with unittest.mock.patch.object(amtg, "TEXTURE_INDEX", path):
                loaded = amtg._load_texture_paths()
            self.assertEqual(loaded, {("pkga", "texa"): "Data/Textures/pkgA/texA"})

    def test_git_tracked_resources_on_failure_returns_empty(self):
        with unittest.mock.patch.object(
            amtg.subprocess,
            "run",
            return_value=unittest.mock.Mock(returncode=1, stdout="", stderr="fail"),
        ):
            self.assertEqual(amtg._git_tracked_resources(), set())


if __name__ == "__main__":
    unittest.main()