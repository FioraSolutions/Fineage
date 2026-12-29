#!/usr/bin/env python3
"""Dump pre-rebake _Alphamap mip0 slice bytes for #2817 verification."""
from __future__ import annotations

import os
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
UNITY_PROJECT = ROOT / "l2-unity"
OUT = ROOT / ".work" / "fineage-2817-alphamap-baseline"


def unity_command(execute_method: str, log_file: Path) -> list[str]:
  unity = os.environ.get(
      "UNITY",
      "/Applications/Unity/Hub/Editor/6000.3.27f1/Unity.app/Contents/MacOS/Unity",
  )
  unity_args = [
      "-batchmode",
      "-quit",
      "-projectPath",
      str(UNITY_PROJECT),
      "-executeMethod",
      execute_method,
      "-logFile",
      str(log_file),
  ]
  flock = os.environ.get("FINEAGE_UNITY_FLOCK_RUNNER")
  if flock:
    return [sys.executable, flock, *unity_args]
  if not os.path.isfile(unity) and not os.access(unity, os.X_OK):
    raise SystemExit(f"error: Unity editor not found at {unity} (set UNITY=/path/to/Unity)")
  return [unity, *unity_args]


def main() -> int:
  if os.environ.get("FINEAGE_2817_BASELINE_ROOT"):
    out = Path(os.environ["FINEAGE_2817_BASELINE_ROOT"])
  else:
    out = OUT
  out.mkdir(parents=True, exist_ok=True)
  env = os.environ.copy()
  env["FINEAGE_2817_BASELINE_ROOT"] = str(out)
  cmd = unity_command(
      "L2TerrainAlphamap2817Cli.DumpBaselineCli",
      ROOT / ".work" / "fineage-2817-baseline-dump.log",
  )
  return subprocess.call(cmd, env=env)


if __name__ == "__main__":
  raise SystemExit(main())