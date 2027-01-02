#!/usr/bin/env python3
"""Unit tests for check-town-tile-geometry.py (Refs #2713)."""
from __future__ import annotations

import importlib.util
import sys
import tempfile
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
GUARD = REPO / "scripts/check-town-tile-geometry.py"


def load_guard():
    spec = importlib.util.spec_from_file_location("check_town_tile_geometry", GUARD)
    assert spec and spec.loader
    mod = importlib.util.module_from_spec(spec)
    sys.modules[spec.name] = mod
    spec.loader.exec_module(mod)
    return mod


class TownTileGeometryGuardTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls) -> None:
        cls.guard = load_guard()

    def test_giran_static_mesh_count_on_dev(self) -> None:
        paths = self.guard.tile_paths("22_22")
        self.assertTrue(paths.static_meshes.is_file())
        n = self.guard.count_mesh_filters(paths.static_meshes)
        self.assertGreaterEqual(n, 1800)

    def test_empty_brushes_stub_detected(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            stub = Path(tmp) / "Brushes.prefab"
            stub.write_text(
                "--- !u!33 &1\nMeshFilter:\n  m_Mesh: {fileID: 0}\n" + (" " * 2000),
                encoding="utf-8",
            )
            self.assertFalse(self.guard.brushes_prefab_baked(stub))

    def test_brushes_with_filter_only_no_collider_mesh_is_not_baked(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            stub = Path(tmp) / "Brushes.prefab"
            stub.write_text(
                "--- !u!33 &1\nMeshFilter:\n  m_Mesh: {fileID: 100}\n"
                "--- !u!64 &2\nMeshCollider:\n  m_Mesh: {fileID: 0}\n" + (" " * 2000),
                encoding="utf-8",
            )
            self.assertFalse(self.guard.brushes_prefab_baked(stub))

    def test_baseline_pending_section(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "baseline.txt"
            path.write_text("# section:pending_bsp_brush_bake\n22_22\n", encoding="utf-8")
            pending = self.guard.load_baseline(path)
            self.assertEqual(pending, {"22_22"})


if __name__ == "__main__":
    unittest.main()