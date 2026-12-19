#!/usr/bin/env python3
"""World emitter prefab coverage (#2357): every committed world emitter .uc has its generated prefab.

Data/Effects/world/we_<hash>/we_<hash>.uc is the official Interlude Emitter definition; the Unity batchmode
L2EffectGenerator turns it into we_<hash>.prefab next to it, and OfficialWorldEmitterPlayback loads that
prefab through Resources. A .uc without prefab means the emitter silently never plays in game, so this
guard fails and names every missing class plus the generator command. No allowlist, no fallback.

Regenerate:
  Unity -batchmode -nographics -quit -projectPath l2-unity \
    -executeMethod L2EffectGeneratorWindow.GenerateWorldMapEmittersCli [-skipExisting]

Usage:
  python3 scripts/check-world-emitter-prefabs.py
  python3 scripts/check-world-emitter-prefabs.py --self-test
"""
from __future__ import annotations

import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
WORLD = ROOT / "l2-unity/Assets/Resources/Data/Effects/world"
CMD = ("Unity -batchmode -nographics -quit -projectPath l2-unity "
       "-executeMethod L2EffectGeneratorWindow.GenerateWorldMapEmittersCli -skipExisting")


def missing_prefabs(world: Path) -> tuple[int, list[str]]:
    total, missing = 0, []
    for uc in sorted(world.glob("we_*/we_*.uc")):
        cls = uc.stem
        if uc.parent.name != cls:
            continue
        total += 1
        if not (uc.parent / f"{cls}.prefab").is_file():
            missing.append(cls)
    return total, missing


def self_test() -> None:
    with tempfile.TemporaryDirectory() as tmp:
        w = Path(tmp)
        for cls, prefab in (("we_a", True), ("we_b", False)):
            (w / cls).mkdir()
            (w / cls / f"{cls}.uc").write_text("x")
            if prefab:
                (w / cls / f"{cls}.prefab").write_text("x")
        total, missing = missing_prefabs(w)
        assert total == 2 and missing == ["we_b"], (total, missing)
    print("check-world-emitter-prefabs self-test OK")


def main() -> int:
    if "--self-test" in sys.argv:
        self_test()
        return 0
    total, missing = missing_prefabs(WORLD)
    if total == 0:
        print("check-world-emitter-prefabs: no world emitter .uc found under " + str(WORLD), file=sys.stderr)
        return 1
    for cls in missing:
        print(f"check-world-emitter-prefabs: {cls}.uc has no generated {cls}.prefab "
              f"(l2-unity/Assets/Resources/Data/Effects/world/{cls})", file=sys.stderr)
    if missing:
        print(f"check-world-emitter-prefabs: {len(missing)}/{total} world emitters without prefab; run: {CMD}",
              file=sys.stderr)
        return 1
    print(f"check-world-emitter-prefabs OK: {total} world emitter .uc, all have a generated prefab")
    return 0


if __name__ == "__main__":
    sys.exit(main())
