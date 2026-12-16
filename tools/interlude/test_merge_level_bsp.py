#!/usr/bin/env python3
"""Regression tests for tools/interlude/merge_level_bsp.py (#2298 / #2333)."""

from __future__ import annotations

import re
import subprocess
import sys
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
MERGE = REPO / "tools/interlude/merge_level_bsp.py"
EXTRACT = Path("/Users/nikitarakitin/Projects/Fineage/.work/interlude-extract")


def _run_merge(
    tile: str,
    *,
    omit_sky_subtract: bool = False,
    out: Path,
) -> None:
    authored = EXTRACT / tile / "brushes.t3d"
    compiled = EXTRACT / tile / "level_bsp.t3d"
    if not authored.is_file() or not compiled.is_file():
        raise unittest.SkipTest(f"missing extract for {tile} under {EXTRACT}")
    cmd = [
        sys.executable,
        str(MERGE),
        "--authored",
        str(authored),
        "--compiled",
        str(compiled),
        "--out",
        str(out),
    ]
    if omit_sky_subtract:
        cmd.append("--omit-authored-sky-subtract-shells")
    subprocess.run(cmd, check=True, cwd=REPO)


def _brush_stats(text: str) -> tuple[int, int, list[str]]:
    brushes = len(re.findall(r"^Begin Actor Class=Brush Name=", text, re.M))
    polys = len(re.findall(r"Begin Polygon", text))
    names = re.findall(r"^Begin Actor Class=Brush Name=(\S+)$", text, re.M)
    return brushes, polys, names


@unittest.skipUnless(EXTRACT.is_dir(), "interlude extract dir not present")
class MergeLevelBspRegressionTests(unittest.TestCase):
    def test_dark_elf_20_18_matches_playtest_model500_invariants(self) -> None:
        out = EXTRACT / "20_18" / "_test_merge_20_18.t3d"
        _run_merge("20_18", omit_sky_subtract=True, out=out)
        brushes, polys, names = _brush_stats(out.read_text(encoding="utf-8"))
        self.assertEqual(127, brushes)
        self.assertEqual(1649, polys)
        self.assertEqual(["Brush279", "Brush281"], names[:2])
        self.assertNotIn("Brush6", names)
        self.assertNotIn("Brush275", names)

    def test_orc_18_14_keeps_sky_subtract_shells(self) -> None:
        out = EXTRACT / "18_14" / "_test_merge_18_14.t3d"
        _run_merge("18_14", omit_sky_subtract=False, out=out)
        _, _, names = _brush_stats(out.read_text(encoding="utf-8"))
        self.assertEqual(["Brush279", "Brush6", "Brush275", "Brush281"], names[:4])

    def test_orc_18_14_brush13_polygon_count_unchanged(self) -> None:
        out = EXTRACT / "18_14" / "_test_merge_18_14.t3d"
        _run_merge("18_14", omit_sky_subtract=False, out=out)
        text = out.read_text(encoding="utf-8")
        m = re.search(
            r"^Begin Actor Class=Brush Name=Brush13\s*\n(.*?)^End Actor",
            text,
            re.M | re.S,
        )
        self.assertIsNotNone(m)
        self.assertEqual(12, len(re.findall(r"Begin Polygon", m.group(0))))


if __name__ == "__main__":
    unittest.main()