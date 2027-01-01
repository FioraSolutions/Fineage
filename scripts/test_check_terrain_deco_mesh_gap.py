#!/usr/bin/env python3
"""Unit tests for terrain deco mesh gap guard (#3094)."""
from __future__ import annotations

import sys
import tempfile
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(REPO / "tools/interlude-extract"))

from check_terrain_deco_mesh_gap import (  # noqa: E402
    DecoMeshKey,
    check_against_baseline,
    deco_mesh_on_disk,
    missing_deco_meshes,
)


class TerrainDecoMeshGapTests(unittest.TestCase):
    def test_case_sensitive_fbx_name(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            pkg = root / "field_deco_S"
            pkg.mkdir(parents=True)
            (pkg / "dion_grass012.FBX").write_text("not unity fbx")
            self.assertFalse(deco_mesh_on_disk("field_deco_S", "dion_grass012", root))
            (pkg / "dion_grass012.FBX").unlink()
            (pkg / "dion_grass012.fbx").write_text("ok")
            self.assertTrue(deco_mesh_on_disk("field_deco_S", "dion_grass012", root))

    def test_case_sensitive_prefab_path(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            prefab_dir = root / "field_deco_S" / "Prefab"
            prefab_dir.mkdir(parents=True)
            (prefab_dir / "Grass009.Prefab").write_text("x")
            self.assertFalse(deco_mesh_on_disk("field_deco_S", "Grass009", root))
            (prefab_dir / "Grass009.Prefab").unlink()
            (prefab_dir / "Grass009.prefab").write_text("x")
            self.assertTrue(deco_mesh_on_disk("field_deco_S", "Grass009", root))

    def test_new_missing_mesh_fails_ratchet(self) -> None:
        baseline = {
            DecoMeshKey("field_deco_S", "dion_grass012", "field_deco_S.dion_giran_grass.dion_grass012"),
        }
        current = baseline | {
            DecoMeshKey("field_deco_S", "dion_grass009", "field_deco_S.dion_giran_grass.dion_grass009"),
        }
        errors = check_against_baseline(baseline, current)
        self.assertTrue(any("new missing" in e for e in errors))

    def test_listed_mesh_on_disk_fails_ratchet(self) -> None:
        baseline = {
            DecoMeshKey("field_deco_S", "dion_grass012", "field_deco_S.dion_giran_grass.dion_grass012"),
        }
        errors = check_against_baseline(baseline, set())
        self.assertTrue(any("remove its line" in e for e in errors))

    def test_committed_baseline_matches_shipped_scan(self) -> None:
        baseline_path = REPO / "scripts/terrain-deco-missing-meshes-baseline.txt"
        from check_terrain_deco_mesh_gap import load_baseline

        baseline = load_baseline(baseline_path)
        current = missing_deco_meshes()
        self.assertEqual(baseline, current)


if __name__ == "__main__":
    unittest.main()