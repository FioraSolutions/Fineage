#!/usr/bin/env python3
from __future__ import annotations

import importlib.util
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
_MODULE = REPO / "tools/interlude-extract/build_staticmesh_material_shader_roles.py"


def _load():
    spec = importlib.util.spec_from_file_location("build_staticmesh_material_shader_roles", _MODULE)
    mod = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    spec.loader.exec_module(mod)
    return mod


class BuilderMatAssetPathTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls) -> None:
        cls.mod = _load()
        cls.prefs = cls.mod.build_shader_slot_mesh_preferences(cls.mod.load_slots())

    def test_fork_ambiguity_resolves_for_checker_regressions(self) -> None:
        cases = [
            (
                "aden_village_t",
                "Aden_V_main_gate01_m",
                "Assets/Resources/Data/StaticMeshes/Aden_Village_S/Materials/Aden_V_main_gate01_m.mat",
            ),
            (
                "interior_a_ch_t",
                "z_ch13",
                "Assets/Resources/Data/StaticMeshes/Giran_Village_S/Materials/z_ch13.mat",
            ),
            (
                "azit_a_t",
                "z_azit_A_shang02",
                "Assets/Resources/Data/StaticMeshes/azit_A_s/Materials/z_azit_A_shang02.mat",
            ),
            (
                "interior_aa_t",
                "z_ch13",
                "Assets/Resources/Data/StaticMeshes/Godard_Village_S/Materials/z_ch13.mat",
            ),
            (
                "interior_aa_t",
                "z_chair02",
                "Assets/Resources/Data/StaticMeshes/interior_Aa_s/Materials/z_chair02.mat",
            ),
            (
                "interior_aa_t",
                "z_fire01-1",
                "Assets/Resources/Data/StaticMeshes/interior_Aa_s/Materials/z_fire01-1.mat",
            ),
            (
                "Statues_t",
                "Giran_CH_statue_deco01_a_spm",
                "Assets/Resources/Data/Textures/Statues_t/Materials/Giran_CH_statue_deco01_a_spm.mat",
            ),
        ]
        for pkg_l, stem, want in cases:
            with self.subTest(shader=f"{pkg_l}.{stem}"):
                got = self.mod.builder_mat_asset_path(
                    pkg_l.lower(),
                    stem,
                    "Textures",
                    slot_mesh_preferences=self.prefs,
                )
                self.assertEqual(want, got)


if __name__ == "__main__":
    unittest.main()