#!/usr/bin/env python3
"""Unit tests for per-npc client coverage guard (#64)."""
from __future__ import annotations

import sys
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(REPO / "tools/interlude-extract"))

from check_npc_client_coverage import (  # noqa: E402
    GapKey,
    check_against_baseline,
    gap_keys,
    load_baseline,
    scan,
)


class NpcClientCoverageTests(unittest.TestCase):
    def test_shrink_only_baseline_rejects_new_gap(self) -> None:
        baseline = {GapKey("20001", "prefab")}
        current = baseline | {GapKey("20002", "icon")}
        errors = check_against_baseline(baseline, current)
        self.assertTrue(any("new missing" in e for e in errors))

    def test_shrink_only_baseline_requires_line_removal_when_fixed(self) -> None:
        baseline = {GapKey("20001", "prefab")}
        errors = check_against_baseline(baseline, set())
        self.assertTrue(any("remove its line" in e for e in errors))

    def test_committed_baseline_matches_live_scan(self) -> None:
        baseline_path = REPO / "scripts/npc-client-coverage-baseline.txt"
        if not baseline_path.is_file():
            self.skipTest("baseline not generated yet")
        baseline = load_baseline(baseline_path)
        _rows, _summary, gaps = scan()
        self.assertEqual(baseline, gaps)


if __name__ == "__main__":
    unittest.main()