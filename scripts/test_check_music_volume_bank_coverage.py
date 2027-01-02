#!/usr/bin/env python3
from __future__ import annotations

import subprocess
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SCRIPT = ROOT / "scripts" / "check-music-volume-bank-coverage.py"


class CheckMusicVolumeBankCoverageTests(unittest.TestCase):
    def test_baseline_self_check_matches(self) -> None:
        proc = subprocess.run(
            ["python3", str(SCRIPT), "--skip-tsv-check"],
            cwd=ROOT,
            capture_output=True,
            text=True,
        )
        self.assertEqual(0, proc.returncode, proc.stderr or proc.stdout)


if __name__ == "__main__":
    unittest.main()