#!/usr/bin/env python3
"""Unit tests for scripts/strip_anim_editor_curves.py"""
from __future__ import annotations

import importlib.util
import unittest
from pathlib import Path

_SCRIPTS = Path(__file__).resolve().parent
_spec = importlib.util.spec_from_file_location(
    "strip_anim_editor_curves", _SCRIPTS / "strip_anim_editor_curves.py"
)
_mod = importlib.util.module_from_spec(_spec)
assert _spec.loader is not None
_spec.loader.exec_module(_mod)
audit_clip_text = _mod.audit_clip_text
strip_editor_curves_yaml = _mod.strip_editor_curves_yaml
parse_editor_float_curves = _mod.parse_editor_float_curves


_SAMPLE = """%YAML 1.1
---
!u!74 &7400000
AnimationClip:
  m_RotationCurves:
  - curve:
      serializedVersion: 2
      m_Curve:
      - serializedVersion: 3
        time: 0
        value: {x: 0.7071068, y: 0, z: 0, w: 0.7071068}
        inSlope: {x: 0, y: 0, z: 0, w: 0}
        outSlope: {x: 0, y: 0, z: 0, w: 0}
        tangentMode: 0
        weightedMode: 0
        inWeight: {x: 0.33333334, y: 0.33333334, z: 0.33333334, w: 0.33333334}
        outWeight: {x: 0.33333334, y: 0.33333334, z: 0.33333334, w: 0.33333334}
      m_PreInfinity: 2
      m_PostInfinity: 2
      m_RotationOrder: 4
    path: TestRig/bone
  m_PositionCurves: []
  m_ScaleCurves: []
  m_FloatCurves: []
  m_SampleRate: 24
  m_EditorCurves:
  - serializedVersion: 2
    curve:
      serializedVersion: 2
      m_Curve:
      - serializedVersion: 3
        time: 0
        value: 0.7071068
        inSlope: 0
        outSlope: 0
        tangentMode: 0
        weightedMode: 0
        inWeight: 0.33333334
        outWeight: 0.33333334
      m_PreInfinity: 2
      m_PostInfinity: 2
      m_RotationOrder: 4
    attribute: m_LocalRotation.x
    path: TestRig/bone
    classID: 4
    script: {fileID: 0}
    flags: 0
  m_EulerEditorCurves:
  m_HasGenericRootTransform: 0
"""


class StripAnimEditorCurvesTests(unittest.TestCase):
    def test_audit_ok_when_editor_matches_native(self) -> None:
        result = audit_clip_text(_SAMPLE)
        self.assertEqual("ok", result.status)

    def test_strip_clears_editor_sections(self) -> None:
        out, changed = strip_editor_curves_yaml(_SAMPLE)
        self.assertTrue(changed)
        self.assertIn("\n  m_EditorCurves: []\n", out)
        self.assertIn("\n  m_EulerEditorCurves: []\n", out)
        self.assertIn("m_HasGenericRootTransform: 0", out)
        self.assertEqual(0, len(parse_editor_float_curves(out)))

if __name__ == "__main__":
    unittest.main()