#!/usr/bin/env python3
"""Committed terrain splat Texture2DArray assets must keep a non-empty m_Name.

In-place rebakes use L2BakedAssetWriter.WriteInPlace (CopySerialized onto the existing asset). A fresh
Texture2DArray often has no name; without setting m_Name on the object that is serialized, every rebaked
*_Alphamap.asset ends up with ``m_Name:`` blank (#2817 / PR #2996).
"""

from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
MAPS = ROOT / "l2-unity" / "Assets" / "Resources" / "Data" / "Maps"

NAME = re.compile(r"^  m_Name: (.*)$", re.MULTILINE)
GLOB = ("*_Alphamap.asset", "*_AlphaMap.asset")


def check_maps() -> list[str]:
    errors: list[str] = []
    for pattern in GLOB:
        for path in sorted(MAPS.glob(f"*/{pattern}")):
            text = path.read_text(encoding="utf-8")
            m = NAME.search(text)
            if m is None:
                errors.append(f"{path.relative_to(ROOT)}: no m_Name field on Texture2DArray")
                continue
            if not m.group(1).strip():
                errors.append(f"{path.relative_to(ROOT)}: empty m_Name (rebake must preserve asset name)")
    return errors


def self_test() -> int:
    good = "%YAML 1.1\n--- !u!187 &18700000\nTexture2DArray:\n  m_Name: 18_14_Alphamap\n"
    bad = "%YAML 1.1\n--- !u!187 &18700000\nTexture2DArray:\n  m_Name: \n"
    assert NAME.search(good) and NAME.search(good).group(1).strip()
    assert NAME.search(bad) and not NAME.search(bad).group(1).strip()
    print("check-terrain-alphamap-asset-names: self-test OK")
    return 0


def main() -> int:
    if "--self-test" in sys.argv:
        return self_test()
    errors = check_maps()
    if errors:
        print("check-terrain-alphamap-asset-names: FAIL")
        for e in errors:
            print("  " + e)
        return 1
    print("check-terrain-alphamap-asset-names: OK")
    return 0


if __name__ == "__main__":
    sys.exit(main())