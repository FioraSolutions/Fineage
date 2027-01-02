#!/usr/bin/env python3
"""Unit tests for scripts/check-effect-start-location-shape.py helpers."""
from __future__ import annotations

import importlib.util
import tempfile
import unittest
from pathlib import Path

_spec = importlib.util.spec_from_file_location(
    "effect_shape",
    Path(__file__).with_name("check-effect-start-location-shape.py"),
)
shape = importlib.util.module_from_spec(_spec)
assert _spec.loader is not None
_spec.loader.exec_module(shape)


class TestStartLocationShape(unittest.TestCase):
    def test_normalize_and_legacy_polar(self) -> None:
        self.assertEqual(shape.normalize_start_location_shape("2"), "PTLS_Polar")
        self.assertEqual(shape.legacy_polar_tls_flag(shape.POLAR), 1.0)
        self.assertEqual(shape.legacy_polar_tls_flag(shape.BOX), 0.0)

    def test_implicit_polar_from_start_location_polar_range(self) -> None:
        em = {
            "StartLocationPolarRange": (
                "StartLocationPolarRange=(X=(Min=0.0,Max=360.0),"
                "Y=(Min=80.0,Max=100.0),Z=(Min=5.0,Max=5.0))"
            )
        }
        ordinal, norm = shape.resolve_emitter_shape(em)
        self.assertEqual(shape.POLAR, ordinal)
        self.assertEqual("PTLS_Polar", norm)

    def test_rebake_polar_sprite_mat(self) -> None:
        sample = """%YAML 1.1
--- !u!21 &2100000
Material:
  m_Floats:
    - _FullTlsShape: 0
    - _HeLocationShape: 0
    - _Opacity: 0.2
"""
        with tempfile.TemporaryDirectory() as tmp:
            mat_dir = Path(tmp) / "fx"
            mat_dir.mkdir()
            mat_path = mat_dir / "SpriteEmitter5.mat"
            mat_path.write_text(sample, encoding="utf-8")
            changed = shape.rebake_mat_shape(mat_path, shape.POLAR, 1.0, None)
            self.assertTrue(changed)
            text = mat_path.read_text(encoding="utf-8")
            self.assertIn("_HeLocationShape: 2", text)
            self.assertIn("_FullTlsShape: 1", text)
            self.assertIn("_Opacity: 0.2", text)


if __name__ == "__main__":
    unittest.main()