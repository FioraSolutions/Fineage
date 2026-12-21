#!/usr/bin/env python3
"""Unit tests for anim_clip_editor_sync (offline .anim YAML)."""
from __future__ import annotations

import importlib.util
import unittest
from pathlib import Path

_SCRIPTS = Path(__file__).resolve().parent
_spec = importlib.util.spec_from_file_location(
    "anim_clip_editor_sync", _SCRIPTS / "anim_clip_editor_sync.py"
)
_mod = importlib.util.module_from_spec(_spec)
assert _spec.loader is not None
_spec.loader.exec_module(_mod)
sync_editor_curves_from_native = _mod.sync_editor_curves_from_native
postprocess_reduced_player_clip_yaml = _mod.postprocess_reduced_player_clip_yaml
needs_loop_seam_close_yaml = _mod.needs_loop_seam_close_yaml
sync_animation_clip_stop_time = _mod.sync_animation_clip_stop_time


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
      - serializedVersion: 3
        time: 0.41666666
        value: {x: 0.7071068, y: 0, z: 0, w: 0.7071068}
        inSlope: {x: 0, y: 0, z: 0, w: 0}
        outSlope: {x: 0, y: 0, z: 0, w: 0}
        tangentMode: 0
        weightedMode: 0
        inWeight: {x: 0, y: 0, z: 0, w: 0}
        outWeight: {x: 0, y: 0, z: 0, w: 0}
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
        value: 0.5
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
  m_EulerEditorCurves: []
  m_HasGenericRootTransform: 0
"""


class AnimClipEditorSyncTests(unittest.TestCase):
    def test_sync_preserves_attribute_and_path(self) -> None:
        out, changed = sync_editor_curves_from_native(_SAMPLE)
        self.assertGreater(changed, 0)
        self.assertIn("attribute: m_LocalRotation.x\n    path: TestRig/bone", out)
        self.assertIn("classID: 4", out)
        self.assertNotRegex(out, r"m_RotationOrder: 4\n    classID:")

    def test_stop_time_includes_editor_loop_seam_frame(self) -> None:
        yaml = """%YAML 1.1
---
!u!74 &7400000
AnimationClip:
  m_RotationCurves: []
  m_PositionCurves: []
  m_ScaleCurves: []
  m_FloatCurves: []
  m_AnimationClipSettings:
    serializedVersion: 2
    m_StopTime: 0.41666666
    m_LoopTime: 1
  m_EditorCurves:
  - serializedVersion: 2
    curve:
      serializedVersion: 2
      m_Curve:
      - serializedVersion: 3
        time: 0
        value: 1
        inSlope: 0
        outSlope: 0
        tangentMode: 0
        weightedMode: 0
        inWeight: 0.33333334
        outWeight: 0.33333334
      - serializedVersion: 3
        time: 0.4583333266666667
        value: 1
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
    path: bone
    classID: 4
    script: {fileID: 0}
    flags: 0
  m_EulerEditorCurves: []
"""
        out, changed = sync_animation_clip_stop_time(yaml)
        self.assertEqual(changed, 1)
        self.assertIn("m_StopTime: 0.4583333266666667", out)


if __name__ == "__main__":
    unittest.main()