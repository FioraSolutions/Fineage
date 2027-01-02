#!/usr/bin/env python3
"""import_ue2_props places an umodel props export byte-for-byte; it never invents a path."""
from __future__ import annotations

import contextlib
import io
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

sys.path.insert(0, str(Path(__file__).resolve().parent))
import import_ue2_props as imp  # noqa: E402

PROPS = "Diffuse = Texture'tree.msleaf1'\nTwoSided = true\n"


def write(root: Path, rel: str, text: str) -> None:
    p = root / rel
    p.parent.mkdir(parents=True, exist_ok=True)
    p.write_text(text, encoding="utf-8")


class ImporterTests(unittest.TestCase):
    def setUp(self) -> None:
        self._tmp = tempfile.TemporaryDirectory()
        top = Path(self._tmp.name)
        self.src = top / "src"
        self.res = top / "res"
        self.meta = top / "template.props.txt.meta"
        self.meta.write_text("fileFormatVersion: 2\nguid: 00000000000000000000000000000000\n",
                             encoding="utf-8")
        (self.res / "Data/Textures/a_pkg/Shader").mkdir(parents=True)
        (self.res / "Data/StaticMeshes/V_Obj_S").mkdir(parents=True)
        (self.res / "Data/SysTextures/LineageNpcsTexEV").mkdir(parents=True)
        for patch in (mock.patch.object(imp, "RES", self.res), mock.patch.object(imp, "META_TEMPLATE", self.meta)):
            patch.start()
            self.addCleanup(patch.stop)
        self.addCleanup(self._tmp.cleanup)

    def run_import(self, *extra: str) -> tuple[int, str, str]:
        err, out = io.StringIO(), io.StringIO()
        with contextlib.redirect_stderr(err), contextlib.redirect_stdout(out):
            rc = imp.main(["--src", str(self.src), *extra])
        return rc, err.getvalue(), out.getvalue()

    def test_material_props_are_copied_byte_for_byte_with_a_meta(self) -> None:
        write(self.src, "a_pkg/TexPanner/a_pan.props.txt", PROPS)
        rc, err, out = self.run_import("--roots", "Textures")
        self.assertEqual(rc, 0, err)
        dest = self.res / "Data/Textures/a_pkg/TexPanner/a_pan.props.txt"
        self.assertEqual(dest.read_bytes(), PROPS.encode())
        meta = Path(str(dest) + ".meta").read_text(encoding="utf-8")
        self.assertIn("fileFormatVersion: 2", meta)
        self.assertNotIn("00000000000000000000000000000000", meta)
        self.assertIn("placed 1", out)

    def test_a_different_committed_file_is_named_and_not_overwritten(self) -> None:
        write(self.src, "a_pkg/Shader/a_obj.props.txt", PROPS)
        write(self.res, "Data/Textures/a_pkg/Shader/a_obj.props.txt", "TwoSided = false\n")
        rc, err, _ = self.run_import("--roots", "Textures")
        self.assertEqual(rc, 1)
        self.assertIn("a_obj.props.txt: committed props differ from the export", err)
        self.assertIn("TwoSided = false", (self.res / "Data/Textures/a_pkg/Shader/a_obj.props.txt").read_text())
        rc, err, _ = self.run_import("--roots", "Textures", "--replace")
        self.assertEqual(rc, 0, err)

    def test_identical_bytes_count_as_identical_not_placed(self) -> None:
        write(self.src, "a_pkg/Shader/a_obj.props.txt", PROPS)
        write(self.res, "Data/Textures/a_pkg/Shader/a_obj.props.txt", PROPS)
        rc, err, out = self.run_import("--roots", "Textures")
        self.assertEqual(rc, 0, err)
        self.assertIn("already identical", out)

    def test_texture_pixels_are_not_placed_in_the_corpus(self) -> None:
        write(self.src, "a_pkg/Texture/a_tex.props.txt", PROPS)
        write(self.src, "a_pkg/Shader/a_obj.props.txt", PROPS)
        rc, err, _ = self.run_import("--roots", "Textures")
        self.assertEqual(rc, 0, err)
        self.assertIn("class Texture is not placed", err)
        self.assertFalse((self.res / "Data/Textures/a_pkg/Texture").exists())

    def test_mesh_export_without_a_mesh_package_names_the_package(self) -> None:
        write(self.src, "a_pkg/StaticMesh/a_mesh.props.txt", PROPS)
        rc, err, _ = self.run_import("--roots", "Textures,StaticMeshes")
        self.assertEqual(rc, 1)
        self.assertIn("package a_pkg: mesh export (a_mesh.props.txt) has no Data/StaticMeshes/a_pkg/", err)

    def test_mesh_export_lands_next_to_the_mesh_package(self) -> None:
        write(self.src, "a_pkg/StaticMesh/a_mesh.props.txt", PROPS)
        rc, err, _ = self.run_import("--roots", "Textures,StaticMeshes", "--packages", "a_pkg")
        self.assertEqual(rc, 1)
        (self.res / "Data/StaticMeshes/a_pkg").mkdir()
        rc, err, _ = self.run_import("--roots", "Textures,StaticMeshes", "--packages", "a_pkg")
        self.assertEqual(rc, 0, err)
        self.assertTrue((self.res / "Data/StaticMeshes/a_pkg/StaticMesh/a_mesh.props.txt").is_file())

    def test_package_without_a_tree_folder_is_not_placed(self) -> None:
        write(self.src, "unplaced/Shader/x.props.txt", PROPS)
        rc, err, out = self.run_import("--roots", "Textures", "--packages", "unplaced")
        self.assertEqual(rc, 0, err)
        self.assertIn("placed 0", out)
        self.assertFalse((self.res / "Data/Textures/unplaced").exists())

    def test_missing_package_is_an_error_not_a_silent_skip(self) -> None:
        write(self.src, "a_pkg/Shader/a_obj.props.txt", PROPS)
        rc, err, _ = self.run_import("--roots", "Textures", "--packages", "a_pkg,nope")
        self.assertEqual(rc, 1)
        self.assertIn("package nope: no export under", err)

    def test_check_reports_without_writing(self) -> None:
        write(self.src, "a_pkg/Shader/a_obj.props.txt", PROPS)
        rc, err, out = self.run_import("--roots", "Textures", "--check")
        self.assertEqual(rc, 0, err)
        self.assertIn("would place 1", out)
        self.assertFalse((self.res / "Data/Textures/a_pkg/Shader/a_obj.props.txt").exists())

    def test_systextures_land_flat_in_materials_next_to_the_mat(self) -> None:
        write(self.src, "LineageNpcsTexEV/Shader/npc_a.props.txt", PROPS)
        write(self.src, "LineageNpcsTexEV/Shader/Body/npc_b.props.txt", PROPS)
        rc, err, out = self.run_import("--roots", "SysTextures")
        self.assertEqual(rc, 0, err)
        base = self.res / "Data/SysTextures/LineageNpcsTexEV"
        self.assertTrue((base / "Materials/npc_a.props.txt").is_file())
        self.assertTrue((base / "Materials/npc_b.props.txt").is_file())
        self.assertFalse((base / "Shader").exists())

    def test_two_groups_with_one_name_clash_in_systextures(self) -> None:
        write(self.src, "LineageNpcsTexEV/Shader/A/npc_a.props.txt", PROPS)
        write(self.src, "LineageNpcsTexEV/Shader/B/npc_a.props.txt", "TwoSided = false\n")
        rc, err, _ = self.run_import("--roots", "SysTextures")
        self.assertEqual(rc, 1)
        self.assertIn("CLASH", err)
        self.assertIn("Materials/npc_a.props.txt", err)

    def test_flat_export_path_clashes_with_committed_group_layout(self) -> None:
        grouped = self.res / "Data/Textures/a_pkg/TexPanner/fallwater/a_pan.props.txt"
        write(self.res, grouped, PROPS)
        write(self.src, "a_pkg/TexPanner/a_pan.props.txt", PROPS)
        rc, err, _ = self.run_import("--roots", "Textures", "--packages", "a_pkg")
        self.assertEqual(rc, 0, err)
        self.assertTrue(grouped.is_file(), "group-qualified props must stay canonical")
        self.assertFalse(
            (self.res / "Data/Textures/a_pkg/TexPanner/a_pan.props.txt").is_file(),
            "flat export must not land when a grouped sibling exists",
        )

    def test_canonical_rel_is_the_one_layout_rule(self) -> None:
        self.assertEqual(imp.canonical_rel("Textures", Path("Shader/G/x.props.txt")), Path("Shader/G/x.props.txt"))
        self.assertEqual(imp.canonical_rel("SysTextures", Path("Shader/G/x.props.txt")), Path("Materials/x.props.txt"))
        self.assertEqual(imp.canonical_rel("StaticMeshes", Path("StaticMesh/x.props.txt")), Path("StaticMesh/x.props.txt"))

    def test_remove_props_file_deletes_paired_meta(self) -> None:
        dest = self.res / "Data/Textures/a_pkg/Shader/a_obj.props.txt"
        dest.parent.mkdir(parents=True, exist_ok=True)
        dest.write_text(PROPS, encoding="utf-8")
        imp.clone_meta(dest, self.meta)
        self.assertTrue(dest.with_suffix(dest.suffix + ".meta").is_file())
        imp.remove_props_file(dest)
        self.assertFalse(dest.exists())
        self.assertFalse(Path(str(dest) + ".meta").exists())


if __name__ == "__main__":
    unittest.main()
