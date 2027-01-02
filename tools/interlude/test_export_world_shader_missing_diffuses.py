#!/usr/bin/env python3
from __future__ import annotations

import importlib.util
import sys
import tempfile
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]


def _load():
    spec = importlib.util.spec_from_file_location(
        "export_world_shader_missing_diffuses",
        REPO / "tools/interlude/export_world_shader_missing_diffuses.py",
    )
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


class ExportWorldShaderMissingDiffusesTests(unittest.TestCase):
    def test_group_by_package(self):
        mod = _load()
        rows = [
            ("azit_a_t", "z_flag003", "azit_A_flag003", Path("x")),
            ("azit_a_t", "z_azit_A_deco22", "azit_A_deco22", Path("y")),
            ("aden_village_t", "Aden_light_sh", "Aden_V_light01", Path("z")),
        ]
        g = mod.group_by_package(rows)
        self.assertEqual(g["azit_a_t"], {"azit_A_flag003", "azit_A_deco22"})
        self.assertEqual(g["aden_village_t"], {"Aden_V_light01"})

    def test_utx_path_case_insensitive(self):
        mod = _load()
        with tempfile.TemporaryDirectory() as td:
            root = Path(td)
            (root / "Textures").mkdir()
            (root / "Textures" / "Aden_Village_t.utx").write_bytes(b"x")
            p = mod.utx_path(root, "aden_village_t")
            self.assertTrue(p.is_file())
            self.assertEqual(p.name, "Aden_Village_t.utx")


if __name__ == "__main__":
    raise SystemExit(unittest.main())