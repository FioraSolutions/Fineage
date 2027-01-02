#!/usr/bin/env python3
"""Infinity hero weapon marker guard (#3021)."""
from __future__ import annotations

import subprocess
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]

if __name__ == "__main__":
    proc = subprocess.run(
        [sys.executable, str(REPO / "scripts/check-weapon-prefab-marker-baseline.py"), "--heroes-only"],
        cwd=REPO,
    )
    raise SystemExit(proc.returncode)