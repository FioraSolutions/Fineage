#!/usr/bin/env python3
"""Unit tests for cross-tile import audit aggregator (Refs #1830)."""
from __future__ import annotations

import importlib.util
import sys
import tempfile
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
_SPEC = importlib.util.spec_from_file_location("audit_world_tiles", REPO / "scripts/audit_world_tiles.py")
audit = importlib.util.module_from_spec(_SPEC)
assert _SPEC.loader is not None
sys.modules["audit_world_tiles"] = audit
_SPEC.loader.exec_module(audit)

Finding = audit.Finding
check_against_baseline = audit.check_against_baseline
_shader_resolved = audit._shader_resolved
_texture_resolved = audit._texture_resolved
load_baseline = audit.load_baseline


class AuditWorldTilesTests(unittest.TestCase):
    def test_shrink_only_baseline_rejects_new_finding(self) -> None:
        baseline = {Finding("terrain_meta", "22_22", "missing Meta t3d")}
        current = baseline | {Finding("sma_reconcile", "17_25", "foreign:StaticMeshActor0:pkg.mesh")}
        errors = check_against_baseline(baseline, current)
        self.assertTrue(any("new import-audit finding" in e for e in errors))

    def test_shrink_only_baseline_requires_line_removal_when_fixed(self) -> None:
        baseline = {Finding("missing_sma_mesh", "22_22", "Giran_Village_S.Wall01")}
        errors = check_against_baseline(baseline, set())
        self.assertTrue(any("remove its line" in e for e in errors))

    def test_shader_and_texture_resolution_helpers(self) -> None:
        tracked = {
            "l2-unity/Assets/Resources/Data/Textures/foo_pkg/bar.png",
            "l2-unity/Assets/Resources/Data/StaticMeshes/Pkg/Materials/shader_a.mat",
            "l2-unity/Assets/Resources/Data/Textures/foo_pkg/Shader/shader_b.props.txt",
        }
        committed = {("pkg", "shader_a"): "Assets/Resources/Data/StaticMeshes/Pkg/Materials/shader_a"}
        props_paths = {("foo_pkg", "shader_b"): "Data/Textures/foo_pkg/Shader/shader_b.props"}
        texture_paths = {("foo_pkg", "bar"): "Data/Textures/foo_pkg/bar"}
        self.assertTrue(
            _shader_resolved(
                "pkg", "shader_a", committed=committed, props_paths=props_paths, tracked=tracked
            )
        )
        self.assertTrue(
            _shader_resolved(
                "foo_pkg", "shader_b", committed=committed, props_paths=props_paths, tracked=tracked
            )
        )
        self.assertTrue(
            _texture_resolved("foo_pkg", "bar", texture_paths=texture_paths, tracked=tracked)
        )
        self.assertFalse(
            _texture_resolved("foo_pkg", "missing", texture_paths=texture_paths, tracked=tracked)
        )

    def test_committed_baseline_matches_live_scan(self) -> None:
        baseline_path = REPO / "scripts/world-tile-import-audit-baseline.txt"
        if not baseline_path.is_file():
            self.skipTest("baseline not generated yet")
        baseline = load_baseline(baseline_path)
        current = audit.collect_findings()
        errors = check_against_baseline(baseline, current)
        self.assertEqual([], errors)

    def test_report_includes_axis_totals(self) -> None:
        sample = {
            Finding("terrain_meta", "22_22", "missing Meta t3d"),
            Finding("material_texture", "22_22", "mesh:slot0:Shader:Pkg.Name"),
        }
        text = audit.format_report(sample, tiles_scanned=55)
        self.assertIn("terrain_meta", text)
        self.assertIn("material_texture", text)
        self.assertIn("22_22", text)


if __name__ == "__main__":
    unittest.main()