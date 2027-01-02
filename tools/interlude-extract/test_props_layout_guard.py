#!/usr/bin/env python3
from __future__ import annotations

import shutil
import sys
import tempfile
import unittest
from pathlib import Path

TOOLS = Path(__file__).resolve().parent
REPO = TOOLS.parents[1]
if str(TOOLS) not in sys.path:
    sys.path.insert(0, str(TOOLS))

import props_layout_guard as guard  # noqa: E402


class PropsLayoutGuardTests(unittest.TestCase):
    def test_prune_only_when_flat_matches_grouped_byte_identical(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            pkg = Path(tmp) / "FX_E_T"
            grouped_dir = pkg / "Shader" / "Flameset"
            grouped_dir.mkdir(parents=True)
            flat = pkg / "Shader" / "de_fire_glow_shader.props.txt"
            grouped = grouped_dir / "de_fire_glow_shader.props.txt"
            body = b"Diffuse = Texture'foo'\n"
            flat.write_bytes(body)
            grouped.write_bytes(body)
            rel = Path("Shader") / flat.name
            self.assertTrue(guard.prune_flat_duplicate_if_grouped(pkg, rel))
            self.assertFalse(flat.exists())

    def test_prune_when_qualified_refs_match(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            pkg_name = "FX_E_T"
            pkg = Path(tmp) / pkg_name
            grouped_dir = pkg / "Shader" / "Flameset"
            grouped_dir.mkdir(parents=True)
            flat = pkg / "Shader" / "de_fire_glow_shader.props.txt"
            grouped = grouped_dir / "de_fire_glow_shader.props.txt"
            tail = (
                "NormalMap = None\nOpacity = None\nSpecular = None\n"
                "SpecularityMask = None\nSelfIllumination = None\n"
            )
            flat.write_text("Diffuse = Combiner'Flameset.de_fire_glow_s'\n" + tail, encoding="utf-8")
            grouped.write_text(
                "Diffuse = Combiner'FX_E_T.Flameset.de_fire_glow_s'\n" + tail, encoding="utf-8"
            )
            self._seed_index_for_qualify(pkg_name, "de_fire_glow_s", "Flameset")
            rel = Path("Shader") / flat.name
            self.assertTrue(guard.prune_flat_duplicate_if_grouped(pkg, rel))
            self.assertFalse(flat.exists())

    def test_prune_refuses_different_material_data(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            pkg = Path(tmp) / "FX_E_T"
            grouped_dir = pkg / "Shader" / "Flameset"
            grouped_dir.mkdir(parents=True)
            flat = pkg / "Shader" / "de_fire_glow_shader.props.txt"
            grouped = grouped_dir / "de_fire_glow_shader.props.txt"
            flat.write_text("A=1\n", encoding="utf-8")
            grouped.write_text("B=2\n", encoding="utf-8")
            rel = Path("Shader") / flat.name
            with self.assertRaises(SystemExit):
                guard.prune_flat_duplicate_if_grouped(pkg, rel)
            self.assertTrue(flat.is_file())

    def test_check_is_read_only_and_flags_stale_flat(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            textures = Path(tmp) / "Textures"
            textures.mkdir()
            pkg_name = "FX_E_T"
            pkg = textures / pkg_name
            grouped_dir = pkg / "Shader" / "Flameset"
            grouped_dir.mkdir(parents=True)
            flat = pkg / "Shader" / "de_fire_glow_shader.props.txt"
            grouped = grouped_dir / "de_fire_glow_shader.props.txt"
            body = b"Diffuse = Texture'foo'\n"
            flat.write_bytes(body)
            grouped.write_bytes(body)
            data_root = Path(tmp)
            self.assertEqual(1, len(guard.check_flat_duplicates_under(data_root)))
            flat = pkg / "Shader" / "de_fire_glow_shader.props.txt"
            self.assertTrue(flat.is_file())
            guard.prune_all_flat_duplicates_under(data_root)
            self.assertFalse(flat.is_file())

    def test_incoming_flat_must_match_grouped(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            pkg_name = "FX_E_T"
            pkg = Path(tmp) / pkg_name
            grouped_dir = pkg / "Shader" / "Flameset"
            grouped_dir.mkdir(parents=True)
            grouped = grouped_dir / "de_fire_glow_shader.props.txt"
            grouped.write_text("Diffuse = Combiner'FX_E_T.Flameset.de_fire_glow_s'\n", encoding="utf-8")
            self._seed_index_for_qualify(pkg_name, "de_fire_glow_s", "Flameset")
            rel = Path("Shader") / grouped.name
            export_root = Path(tmp) / "export"
            export_pkg = export_root / pkg_name / rel.parent
            export_pkg.mkdir(parents=True)
            bad_incoming = export_pkg / grouped.name
            bad_incoming.write_text("Diffuse = Combiner'OTHER'\n", encoding="utf-8")
            with self.assertRaises(SystemExit):
                guard.skip_incoming_flat_export(pkg, rel, bad_incoming)

    def test_rebake_style_pairs_from_night_worktree(self) -> None:
        night = Path("/tmp/fineage-wt-3065-night/l2-unity/Assets/Resources/Data")
        if not night.is_dir():
            self.skipTest("rebake worktree not present")
        tmp = Path(tempfile.mkdtemp())
        try:
            shutil.copytree(night / "Textures/FX_E_T/Shader", tmp / "Textures/FX_E_T/Shader")
            shutil.copytree(night / "Textures/speaking2f_t/Shader", tmp / "Textures/speaking2f_t/Shader")
            errors = guard.check_flat_duplicates_under(tmp)
            stale = [e for e in errors if "stale flat" in e]
            if not stale:
                self.skipTest("night worktree has no stale flat Shader duplicates to prune")
            for pkg_name, flat_rel, grouped_rel in (
                ("FX_E_T", "Shader/de_fire_glow_shader.props.txt", "Shader/Flameset/de_fire_glow_shader.props.txt"),
                ("FX_E_T", "Shader/darkfallwater01_sh.props.txt", "Shader/fallwater/darkfallwater01_sh.props.txt"),
                ("FX_E_T", "Shader/waterfall001_shader.props.txt", "Shader/WaterSurfaceShaderSet/waterfall001_shader.props.txt"),
            ):
                flat = tmp / "Textures" / pkg_name / flat_rel
                grouped = tmp / "Textures" / pkg_name / grouped_rel
                if not flat.is_file() or not grouped.is_file():
                    continue
                ok, err = guard.props_texts_materially_equal(
                    pkg_name,
                    flat.read_text(encoding="utf-8"),
                    grouped.read_text(encoding="utf-8"),
                )
                self.assertTrue(ok, err)
        finally:
            shutil.rmtree(tmp)

    def _seed_index_for_qualify(self, package: str, combiner_name: str, group: str) -> None:
        """Minimal props index rows so PropsRefCatalog can qualify Flameset.* refs."""
        index = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/ue2-props-index.tsv"
        if not index.is_file():
            raise unittest.SkipTest("committed ue2-props-index.tsv missing")
        guard._ref_catalog.cache_clear()


if __name__ == "__main__":
    unittest.main()