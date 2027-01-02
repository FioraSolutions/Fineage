#!/usr/bin/env python3
from __future__ import annotations

import importlib.util
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

REPO = Path(__file__).resolve().parents[2]


def _load():
    spec = importlib.util.spec_from_file_location(
        "export_audit_shader_gaps",
        REPO / "tools/interlude/export_audit_shader_gaps.py",
    )
    mod = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    sys.path.insert(0, str(REPO / "tools" / "interlude-extract"))
    spec.loader.exec_module(mod)
    return mod


class ExportAuditShaderGapsTests(unittest.TestCase):
    def test_repo_package_name_preserves_casing(self):
        mod = _load()
        with tempfile.TemporaryDirectory() as td:
            root = Path(td)
            (root / "interior_B_t").mkdir()
            name = mod.repo_package_name("interior_b_t")
            self.assertEqual(name, "interior_B_t")

    def test_argparse_accepts_java(self):
        mod = _load()
        with tempfile.TemporaryDirectory() as td:
            td_path = Path(td)
            client = td_path / "client"
            client.mkdir()
            jar = td_path / "tool.jar"
            jar.write_bytes(b"")
            dump_dir = td_path / "dump"
            dump_dir.mkdir()
            png_work = td_path / "png"
            png_work.mkdir()
            with mock.patch.object(mod, "shader_stems_from_baseline", return_value={}):
                rc = mod.main(
                    [
                        "--client",
                        str(client),
                        "--jar",
                        str(jar),
                        "--java",
                        "/opt/java/bin/java",
                        "--dump-dir",
                        str(dump_dir),
                        "--png-work",
                        str(png_work),
                    ]
                )
            self.assertEqual(rc, 0)

    def test_read_props_for_chain_loads_cross_package_dump(self):
        mod = _load()
        from brush_face_class import Face

        face = Face(
            package="Other_t",
            group="",
            name="z_ref",
            full="Other_t.z_ref",
            ue_class="Shader",
            kind="material",
        )
        other_dump = object()
        dump_dirs = [Path("/tmp/unused-dumps")]
        dumps: dict = {}

        with mock.patch.object(mod, "load_dump", return_value=other_dump) as load_dump:
            with mock.patch.object(mod, "render_face", return_value="Diffuse=Texture'Tex.x'") as render_face:
                with mock.patch.object(mod, "find_props", return_value=None):
                    text = mod.read_props_for_chain(
                        face,
                        props_roots=[Path("/empty")],
                        dump_dirs=dump_dirs,
                        dumps=dumps,
                    )
        load_dump.assert_called_once_with("Other_t", dump_dirs)
        render_face.assert_called_once_with(other_dump, face)
        self.assertEqual(text, "Diffuse=Texture'Tex.x'")
        self.assertIs(dumps["other_t"], other_dump)


if __name__ == "__main__":
    raise SystemExit(unittest.main())