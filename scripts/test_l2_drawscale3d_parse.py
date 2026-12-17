#!/usr/bin/env python3
"""Regression: UE2 DrawScale3D partial tuples default omitted axes to 1.0."""

from __future__ import annotations

import re
import unittest


def parse_draw_scale3d(line: str) -> tuple[float, float, float]:
    """Mirror L2MetaDataUtils.ParseDrawScale3D (defaultComponent=1)."""
    eq = line.index("=")
    inner = line[eq + 1 :].strip()
    if inner.startswith("(") and inner.endswith(")"):
        inner = inner[1:-1]
    default = 1.0
    x = y = z = default
    has_x = has_y = has_z = False
    for part in inner.split(","):
        part = part.strip()
        if part.startswith("X="):
            x = float(part[2:])
            has_x = True
        elif part.startswith("Y="):
            y = float(part[2:])
            has_y = True
        elif part.startswith("Z="):
            z = float(part[2:])
            has_z = True
    if not has_x:
        x = default
    if not has_y:
        y = default
    if not has_z:
        z = default
    return x, y, z


class DrawScale3DParseTests(unittest.TestCase):
    def test_x_mirror_only(self) -> None:
        self.assertEqual(parse_draw_scale3d("DrawScale3D=(X=-1.000000)"), (-1.0, 1.0, 1.0))

    def test_full_tuple(self) -> None:
        self.assertEqual(
            parse_draw_scale3d("DrawScale3D=(X=-1.000000,Y=1.000000,Z=1.000000)"),
            (-1.0, 1.0, 1.0),
        )


if __name__ == "__main__":
    unittest.main()