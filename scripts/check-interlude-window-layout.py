#!/usr/bin/env python3
"""Fail when the runtime window layout drifts from docs/ui-original."""

from __future__ import annotations

import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
TOOL = ROOT / "tools/ui-extract/compile_window_layout.py"

if __name__ == "__main__":
    raise SystemExit(subprocess.run([sys.executable, str(TOOL), "--check"]).returncode)
