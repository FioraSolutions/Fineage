#!/usr/bin/env python3
"""CI guard: MusicVolume tracks must be covered by official-music-bank-events.tsv / Music.bank."""
from __future__ import annotations

import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
BUILD = ROOT / "tools" / "interlude-extract" / "build_official_music_bank_events.py"


def main() -> int:
    if not BUILD.is_file():
        print(f"Missing {BUILD}", file=sys.stderr)
        return 1
    proc = subprocess.run([sys.executable, str(BUILD), "--check"], cwd=ROOT)
    return proc.returncode


if __name__ == "__main__":
    raise SystemExit(main())