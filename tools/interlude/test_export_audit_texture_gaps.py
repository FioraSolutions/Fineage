#!/usr/bin/env python3
from __future__ import annotations

import importlib.util
import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

REPO = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(REPO / "scripts" / "lib"))


def _load_export():
    spec = importlib.util.spec_from_file_location(
        "export_audit_texture_gaps",
        REPO / "tools/interlude/export_audit_texture_gaps.py",
    )
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


class ExportAuditTextureGapsTests(unittest.TestCase):
    def test_texture_stems_from_baseline_sample(self):
        from audit_material_texture_gaps import texture_stems_from_baseline

        sample = (
            "material_texture\t22_22\tGiran_Village_S.Foo:slot0:Texture:Giran_Village_T.Giran_wall13\n"
        )
        stems = texture_stems_from_baseline(sample, package="Giran_Village_T")
        self.assertEqual(stems, {"giran_village_t": {"Giran_wall13"}})

    def test_main_returns_nonzero_when_export_incomplete(self):
        mod = _load_export()
        with tempfile.TemporaryDirectory() as td:
            out = Path(td) / "out"
            client = Path(td) / "client"
            (client / "Textures").mkdir(parents=True)
            (client / "Textures" / "Giran_Village_t.utx").write_bytes(b"x")
            jar = Path(td) / "fake.jar"
            jar.write_bytes(b"x")
            with patch.object(mod, "texture_stems_from_baseline", return_value={"giran_village_t": {"a", "b"}}):
                with patch.object(mod, "missing_texture_pngs", return_value={"giran_village_t": {"a", "b"}}):
                    with patch.object(mod, "utx_path", return_value=client / "Textures" / "Giran_Village_t.utx"):
                        with patch.object(mod, "repo_package_name", return_value="Giran_Village_t"):
                            with patch("subprocess.run") as run:
                                run.return_value.returncode = 0
                                run.return_value.stdout = "WROTE a.png\n"
                                code = mod.main(
                                    [
                                        "--client",
                                        str(client),
                                        "--jar",
                                        str(jar),
                                        "--out",
                                        str(out),
                                    ]
                                )
            self.assertEqual(code, 1)

    def test_dry_run_does_not_create_output_dirs(self):
        mod = _load_export()
        with tempfile.TemporaryDirectory() as td:
            out = Path(td) / "out"
            client = Path(td) / "client"
            (client / "Textures").mkdir(parents=True)
            (client / "Textures" / "Giran_Village_t.utx").write_bytes(b"x")
            jar = Path(td) / "fake.jar"
            jar.write_bytes(b"x")
            with patch.object(mod, "texture_stems_from_baseline", return_value={"giran_village_t": {"w1"}}):
                with patch.object(mod, "missing_texture_pngs", return_value={"giran_village_t": {"w1"}}):
                    with patch.object(mod, "utx_path", return_value=client / "Textures" / "Giran_Village_t.utx"):
                        with patch.object(mod, "repo_package_name", return_value="Giran_Village_t"):
                            code = mod.main(
                                [
                                    "--client",
                                    str(client),
                                    "--jar",
                                    str(jar),
                                    "--out",
                                    str(out),
                                    "--dry-run",
                                ]
                            )
            self.assertEqual(code, 0)
            self.assertFalse(out.exists())


if __name__ == "__main__":
    unittest.main()