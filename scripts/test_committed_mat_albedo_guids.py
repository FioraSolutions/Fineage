#!/usr/bin/env python3
import os
import tempfile
import textwrap
import unittest
from pathlib import Path

HERE = os.path.dirname(os.path.abspath(__file__))
import sys

sys.path.insert(0, os.path.join(HERE, "lib"))
import committed_mat_albedo_guids as cma  # noqa: E402

def _write_mat(path: Path, *, shader: str, base_binding: str, main_binding: str) -> None:
    path.write_text(
        textwrap.dedent(
            f"""
            %YAML 1.1
            --- !u!21 &2100000
            Material:
              m_Name: sample
              m_Shader: {{fileID: 4800000, guid: {shader}, type: 3}}
              m_SavedProperties:
                m_TexEnvs:
                - _BaseMap:
                    m_Texture: {base_binding}
                - _MainTex:
                    m_Texture: {main_binding}
            """
        ).strip()
        + "\n",
        encoding="utf-8",
    )


class DionCommittedMatAlbedo(unittest.TestCase):
    def setUp(self) -> None:
        cma.clear_runtime_caches()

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
    def setUp(self) -> None:
        cma.clear_runtime_caches()

    def test_iter_all_world_material_mats_covers_committed_tsv_paths(self):
        rows = cma.iter_committed_mat_rows()
        committed_paths = {mat.resolve() for _pkg, _name, mat in rows if mat.is_file()}
        indexed_paths = {p.resolve() for _pkg, _name, p in cma.iter_all_world_material_mats()}
        missing = committed_paths - indexed_paths
        self.assertEqual(set(), missing, f"{len(missing)} committed mat paths not indexed")

    def test_mat_base_map_treats_fileid_zero_as_unbound(self):
        with tempfile.TemporaryDirectory() as tmp:
            mat = Path(tmp) / "unbound.mat"
            _write_mat(
                mat,
                shader="933532a4fcc9baf4fa0491de14d08ed7",
                base_binding="{fileID: 0}",
                main_binding="{fileID: 0}",
            )
            slots = cma.mat_albedo_slot_guids(mat)
            self.assertIsNone(slots["_BaseMap"])
            self.assertIsNone(slots["_MainTex"])

    def test_no_stale_world_albedo_bindings(self):
        repairable = [m for m in cma.find_world_albedo_mismatches() if not m.skip_repair]
        self.assertEqual([], repairable)


class CommittedMatAlbedoMechanics(unittest.TestCase):
    def setUp(self) -> None:
        cma.clear_runtime_caches()

    def test_diffuse_lookup_case_insensitive_direct(self):
        with tempfile.TemporaryDirectory() as tmp:
            tex_root = Path(tmp) / "Textures"
            pkg = tex_root / "DemoPkg_t"
            (pkg / "Materials").mkdir(parents=True)
            png = pkg / "Giran_Wall01.png"
            png.write_bytes(b"\x89PNG\r\n\x1a\n")
            (png.with_suffix(png.suffix + ".meta")).write_text(
                "guid: aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa\n",
                encoding="utf-8",
            )
            old_tex, old_pkg = cma.TEX_ROOT, cma._package_png_index
            cma.TEX_ROOT = tex_root
            cma._package_png_index.cache_clear()
            try:
                hit = cma.diffuse_png_for_material("DemoPkg_t", "Giran_Wall01")
                self.assertEqual(hit, png)
            finally:
                cma.TEX_ROOT = old_tex
                cma._package_png_index.cache_clear()

    def test_props_diffuse_before_direct_filename(self):
        with tempfile.TemporaryDirectory() as tmp:
            tex_root = Path(tmp) / "Textures"
            pkg = tex_root / "DemoPkg_t"
            shader = pkg / "Shader"
            shader.mkdir(parents=True)
            (pkg / "from_props.png").write_bytes(b"x")
            (pkg / "from_props.png.meta").write_text(
                "guid: bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb\n",
                encoding="utf-8",
            )
            (pkg / "mat_stem.png").write_bytes(b"y")
            (pkg / "mat_stem.png.meta").write_text(
                "guid: cccccccccccccccccccccccccccccccc\n",
                encoding="utf-8",
            )
            (shader / "mat_stem.props.txt").write_text(
                "Diffuse = Texture'DemoPkg_t.from_props'\n",
                encoding="utf-8",
            )
            old_tex = cma.TEX_ROOT
            cma.TEX_ROOT = tex_root
            cma._package_png_index.cache_clear()
            try:
                chosen = cma.diffuse_png_for_material("DemoPkg_t", "mat_stem", record_conflicts=True)
                self.assertEqual(chosen.name, "from_props.png")
                conflicts = cma.pop_props_direct_conflicts()
                self.assertEqual(1, len(conflicts))
            finally:
                cma.TEX_ROOT = old_tex
                cma._package_png_index.cache_clear()

    def test_empty_base_map_with_valid_main_tex_is_mismatch(self):
        with tempfile.TemporaryDirectory() as tmp:
            mat = Path(tmp) / "split.mat"
            _write_mat(
                mat,
                shader="933532a4fcc9baf4fa0491de14d08ed7",
                base_binding="{fileID: 0}",
                main_binding="{fileID: 2800000, guid: dddddddddddddddddddddddddddddddd, type: 3}",
            )
            slots = cma.mat_albedo_slot_guids(mat)
            self.assertIsNone(slots["_BaseMap"])
            self.assertEqual("dddddddddddddddddddddddddddddddd", slots["_MainTex"])

    def test_iter_dedupes_by_mat_path_not_slot(self):
        paths = [p for _pkg, _name, p in cma.iter_all_world_material_mats()]
        self.assertEqual(len(paths), len(set(paths)))

    def test_skip_repair_for_live_guid_outside_tex_root(self):
        index = cma.assets_texture_guid_index()
        self.assertTrue(len(index) > 1000)
        outside = next(iter(index))
        with tempfile.TemporaryDirectory() as tmp:
            mat = Path(tmp) / "external.mat"
            bind = f"{{fileID: 2800000, guid: {outside}, type: 3}}"
            _write_mat(
                mat,
                shader="933532a4fcc9baf4fa0491de14d08ed7",
                base_binding=bind,
                main_binding=bind,
            )
            want = "eeeeeeeeeeeeeeeeeeeeeeeeeeeeeeee"
            slots = cma.mat_albedo_slot_guids(mat)
            self.assertTrue(cma.should_skip_repair(slots, want))


if __name__ == "__main__":
    unittest.main()