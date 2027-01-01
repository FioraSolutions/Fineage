#!/usr/bin/env python3
"""Unit tests for scripts/check_classic_runtime_tables_3140.py."""

from __future__ import annotations

import subprocess
import sys
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
SCRIPT = REPO / "scripts/check_classic_runtime_tables_3140.py"


class CheckClassicRuntimeTables3140Tests(unittest.TestCase):
    def test_report_contains_every_legacy_row(self) -> None:
        proc = subprocess.run(
            [sys.executable, str(SCRIPT), "--report"],
            cwd=REPO,
            capture_output=True,
            text=True,
            check=True,
        )
        report = proc.stdout
        for legacy in (
            "SysString_Classic-eu.txt",
            "SystemMsg_Classic-eu.txt",
            "NpcName_Classic-eu.txt",
            "SkillName_Classic-eu.txt",
            "Skillgrp_Classic.txt",
            "Npcgrp_Classic.txt",
            "ActionName_Classic-eu.txt",
        ):
            self.assertIn(legacy, report)

    def test_check_exits_zero_on_dev_tree(self) -> None:
        proc = subprocess.run(
            [sys.executable, str(SCRIPT), "--check"],
            cwd=REPO,
        )
        self.assertEqual(0, proc.returncode, "check_classic_runtime_tables_3140 --check failed")


if __name__ == "__main__":
    unittest.main()