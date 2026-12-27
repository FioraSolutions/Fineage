#!/usr/bin/env python3
"""Ensure player runtime resolves effect prefabs only via effect-prefabs.txt (build-time index)."""
from __future__ import annotations

import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
GAME = ROOT / "l2-unity" / "Assets" / "Scripts" / "Fineage.Game"


def main() -> int:
    errors: list[str] = []
    resolver_file = GAME / "Combat" / "EffectPrefabResolver.cs"
    if resolver_file.is_file():
        errors.append(f"{resolver_file.relative_to(ROOT)} must not ship in Fineage.Game (Editor/build-time resolver only)")

    for path in GAME.rglob("*.cs"):
        text = path.read_text(encoding="utf-8")
        if "EffectPrefabResolver" in text:
            errors.append(f"{path.relative_to(ROOT)} references EffectPrefabResolver")
        if "ChoosePrefabResourcePath" in text:
            errors.append(f"{path.relative_to(ROOT)} references ChoosePrefabResourcePath (use effect-prefabs.txt at runtime)")

    if errors:
        for line in errors:
            print(f"check-runtime-effect-prefab-table-only: {line}", file=sys.stderr)
        return 1

    print("check-runtime-effect-prefab-table-only: ok")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())