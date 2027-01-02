#!/usr/bin/env python3
from __future__ import annotations

import importlib.util
import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

REPO = Path(__file__).resolve().parents[2]


def _load():
    spec = importlib.util.spec_from_file_location(
        "import_audit_texture_gaps",
        REPO / "tools/interlude/import_audit_texture_gaps.py",
    )
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


class ImportAuditTextureGapsTests(unittest.TestCase):
    def test_main_requires_meta_template(self):
        mod = _load()
        with tempfile.TemporaryDirectory() as td:
            png_dir = Path(td) / "png"
            png_dir.mkdir()
            with self.assertRaises(SystemExit):
                mod.main(["--png-dir", str(png_dir)])

    def test_dry_run_creates_zero_package_directories(self):
        mod = _load()
        with tempfile.TemporaryDirectory() as td:
            work = Path(td)
            png_dir = work / "png" / "giran_village_t"
            png_dir.mkdir(parents=True)
            (png_dir / "w1.png").write_bytes(b"\x89PNG\r\n\x1a\n")
            meta_template = work / "template.png.meta"
            meta_template.write_text("guid: aaaabbbbccccddddeeeeffff00001111\nalphaUsage: 0\n", encoding="utf-8")
            before = {p.name for p in mod.TEX_ROOT.iterdir() if p.is_dir()}
            with patch.object(mod, "texture_stems_from_baseline", return_value={"giran_village_t": {"w1"}}):
                with patch.object(mod, "missing_texture_pngs", return_value={"giran_village_t": {"w1"}}):
                    with patch.object(mod, "resolve_pkg_dir", return_value=None):
                        code = mod.main(
                            [
                                "--png-dir",
                                str(work / "png"),
                                "--meta-template",
                                str(meta_template),
                                "--dry-run",
                            ]
                        )
            after = {p.name for p in mod.TEX_ROOT.iterdir() if p.is_dir()}
            self.assertEqual(before, after)
            self.assertEqual(code, 1)

    def test_grouped_stems_resolve_flat_png_name(self):
        from audit_material_texture_gaps import texture_stems_from_baseline

        text = (
            "material_texture\t22_22\tGiran_Village_S.Foo:slot0:Texture:Giran_Village_T.grp.w1\n"
        )
        stems = texture_stems_from_baseline(text, package="Giran_Village_T")
        self.assertEqual(stems["giran_village_t"], {"w1"})


if __name__ == "__main__":
    sys.path.insert(0, str(REPO / "scripts" / "lib"))
    unittest.main()