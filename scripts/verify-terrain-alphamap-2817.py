#!/usr/bin/env python3
"""Dump pre-rebake _Alphamap mip0 slice bytes for #2817 verification."""
from __future__ import annotations

import os
import struct
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
UNITY_PROJECT = ROOT / "l2-unity"
OUT = ROOT / ".work" / "fineage-2817-alphamap-baseline"

TILES = [
    "17_21", "17_22", "17_23", "17_25", "18_14", "18_24", "19_13", "19_14", "19_15",
    "19_18", "19_19", "20_17", "20_18", "20_19", "20_20", "20_22", "20_23", "21_18",
    "21_19", "21_20", "21_21", "21_22", "21_23", "22_21", "22_22", "22_23", "23_11",
    "23_12", "23_13", "23_21", "23_22", "23_23", "24_11", "24_12", "24_13", "l2_lobby",
]


def main() -> int:
  if os.environ.get("FINEAGE_2817_BASELINE_ROOT"):
    out = Path(os.environ["FINEAGE_2817_BASELINE_ROOT"])
  else:
    out = OUT
  out.mkdir(parents=True, exist_ok=True)
  env = os.environ.copy()
  env["FINEAGE_2817_BASELINE_ROOT"] = str(out)
  unity = os.environ.get(
      "UNITY",
      "/Applications/Unity/Hub/Editor/6000.3.27f1/Unity.app/Contents/MacOS/Unity",
  )
  cmd = [
      sys.executable,
      "/tmp/fineage-unity-flock-runner.py",
      "-batchmode",
      "-quit",
      "-projectPath",
      str(UNITY_PROJECT),
      "-executeMethod",
      "L2TerrainAlphamap2817Cli.DumpBaselineCli",
      "-logFile",
      str(ROOT / ".work" / "fineage-2817-baseline-dump.log"),
  ]
  return subprocess.call(cmd, env=env)


if __name__ == "__main__":
  raise SystemExit(main())