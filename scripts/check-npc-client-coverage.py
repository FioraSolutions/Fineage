#!/usr/bin/env python3
"""CI wrapper for ``tools/interlude-extract/check_npc_client_coverage.py``."""
from __future__ import annotations

import subprocess
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
TOOL = REPO / "tools/interlude-extract/check_npc_client_coverage.py"


def main(argv: list[str] | None = None) -> int:
    args = list(argv if argv is not None else sys.argv[1:])
    if "--self-test" in args:
        return subprocess.call([sys.executable, str(TOOL), "--self-test"])
    if "--check" not in args and "--write" not in args:
        args = ["--check", *args]
    return subprocess.call([sys.executable, str(TOOL), *args])


if __name__ == "__main__":
    raise SystemExit(main())