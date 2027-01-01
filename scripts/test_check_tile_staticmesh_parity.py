#!/usr/bin/env python3
"""Unit tests for tile StaticMeshActor mesh parity guard (Refs #2813 PR1)."""
from __future__ import annotations

import importlib.util
import sys
import tempfile
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
_SPEC = importlib.util.spec_from_file_location(
    "check_tile_staticmesh_parity",
    REPO / "scripts/check-tile-staticmesh-parity.py",
)
guard = importlib.util.module_from_spec(_SPEC)
assert _SPEC.loader is not None
sys.modules["check_tile_staticmesh_parity"] = guard
_SPEC.loader.exec_module(guard)

SmaMeshKey = guard.SmaMeshKey
check_against_baseline = guard.check_against_baseline
missing_sma_meshes = guard.missing_sma_meshes
sma_mesh_on_disk = guard.sma_mesh_on_disk
load_baseline = guard.load_baseline


class TileStaticMeshParityTests(unittest.TestCase):
    def test_case_sensitive_fbx_name(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            pkg = root / "Giran_Village_S"
            pkg.mkdir(parents=True)
            (pkg / "Giran_V_Plaza_Wall04.FBX").write_text("not unity fbx")
            self.assertFalse(sma_mesh_on_disk("Giran_Village_S", "Giran_V_Plaza_Wall04", root))
            (pkg / "Giran_V_Plaza_Wall04.FBX").unlink()
            (pkg / "Giran_V_Plaza_Wall04.fbx").write_text("ok")
            self.assertTrue(sma_mesh_on_disk("Giran_Village_S", "Giran_V_Plaza_Wall04", root))

    def test_new_missing_mesh_fails_ratchet(self) -> None:
        baseline = {
            SmaMeshKey("Giran_Village_S", "Giran_V_Plaza_Wall04", "Giran_Village_S.Giran_V_Plaza_Wall04"),
        }
        current = baseline | {
            SmaMeshKey("Giran_Village_S", "OtherMesh", "Giran_Village_S.OtherMesh"),
        }
        errors = check_against_baseline(baseline, current)
        self.assertTrue(any("new missing" in e for e in errors))

    def test_listed_mesh_on_disk_fails_ratchet(self) -> None:
        baseline = {
            SmaMeshKey("Giran_Village_S", "Giran_V_Plaza_Wall04", "Giran_Village_S.Giran_V_Plaza_Wall04"),
        }
        errors = check_against_baseline(baseline, set())
        self.assertTrue(any("remove its line" in e for e in errors))

    def test_committed_baseline_matches_shipped_scan(self) -> None:
        baseline_path = REPO / "scripts/tile-staticmesh-missing-meshes-baseline.txt"
        if not baseline_path.is_file():
            self.skipTest("baseline not generated yet")
        baseline = load_baseline(baseline_path)
        current = missing_sma_meshes()
        errors = check_against_baseline(baseline, current)
        self.assertEqual([], errors)


if __name__ == "__main__":
    unittest.main()