#!/usr/bin/env python3
from __future__ import annotations

import importlib.util
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]


def _load():
    spec = importlib.util.spec_from_file_location(
        "rebake_world_shader_material_albedo",
        REPO / "scripts/rebake-world-shader-material-albedo.py",
    )
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


_SAMPLE_MAT = """%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!114 &-1
MonoBehaviour:
  m_Name: 
  should_stay: true
--- !u!21 &2100000
Material:
  serializedVersion: 8
  m_Name: Universal Render Pipeline/Lit
  m_Shader: {fileID: 1}
  m_SavedProperties:
    m_TexEnvs:
    - _BaseMap:
        m_Texture: {fileID: 0}
"""


class RebakeWorldShaderMaterialAlbedoTests(unittest.TestCase):
    def test_patch_material_name_does_not_truncate_file(self):
        mod = _load()
        out = mod.patch_material_name(_SAMPLE_MAT, "my_shader_mask")
        self.assertIn("should_stay: true", out)
        self.assertIn("m_SavedProperties:", out)
        self.assertIn("m_Name: my_shader_mask", out)
        self.assertNotIn("Universal Render Pipeline/Lit", out.split("Material:")[1])


if __name__ == "__main__":
    raise SystemExit(unittest.main())