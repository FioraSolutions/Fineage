#!/usr/bin/env python3
"""[agent 1] CI guard: the L2 UU -> Unity meters scale has exactly one definition.

L2WorldUnits.UuPerMeter = 52.5f (and UuToUnity = 1f / UuPerMeter) in
l2-unity/Assets/Scripts/Fineage.Domain/World/L2DecoGenerator.cs is the only place a bare 52.5 literal may
appear in C# code. Any other code line containing the literal fails with file:line.

Comment lines (after indentation starting with // or ///) and commented-out legacy code are ignored.
Trailing // comments on code lines are NOT ignored. Strings/attributes are code and are checked.
"""
from __future__ import annotations

import re
import subprocess
import sys
from pathlib import Path

DEFINITION_FILE = "l2-unity/Assets/Scripts/Fineage.Domain/World/L2DecoGenerator.cs"
DEFINITION_RE = re.compile(r"^\s*public const float UuPerMeter = 52\.5f;\s*$")
# 52.5 not part of a longer number (512.5, 52.55, 152.5).
LITERAL_RE = re.compile(r"(?<![\d.])52\.5(?!\d)")
# The reciprocal typed out (0.019047...) is the same constant in disguise.
RECIPROCAL_RE = re.compile(r"(?<![\d.])0\.01904\d*f?")
# Parallel scale knobs that were retired: a map-wide multiplier that was always 1, and a per-component
# copy of UuToUnity. Reintroducing either is a second definition of the world scale.
RETIRED_NAMES_RE = re.compile(r"\b(MAP_SCALE|ueToUnityUnitScale)\b")


def repo_cs_files(root: Path) -> list[str]:
    out = subprocess.check_output(["git", "ls-files", "-z", "*.cs"], cwd=root)
    return [p for p in out.decode("utf-8").split("\0") if p]


def scan(root: Path, files: list[str]) -> tuple[list[str], int]:
    violations: list[str] = []
    definitions = 0
    for rel in files:
        text = (root / rel).read_text(encoding="utf-8", errors="replace")
        if "52.5" not in text and "MAP_SCALE" not in text and "ueToUnityUnitScale" not in text and "0.0190" not in text:
            continue
        for no, line in enumerate(text.splitlines(), 1):
            if line.lstrip().startswith("//"):
                continue
            if RETIRED_NAMES_RE.search(line) or RECIPROCAL_RE.search(line):
                violations.append(f"{rel}:{no}: retired/duplicate scale definition: {line.strip()}")
                continue
            if not LITERAL_RE.search(line):
                continue
            if rel == DEFINITION_FILE and DEFINITION_RE.match(line):
                definitions += 1
                continue
            violations.append(f"{rel}:{no}: {line.strip()}")
    return violations, definitions


def main() -> int:
    root = Path(__file__).resolve().parent.parent
    violations, definitions = scan(root, repo_cs_files(root))
    ok = True
    if definitions != 1:
        print(
            f"uu-scale: expected exactly one definition 'public const float UuPerMeter = 52.5f;' "
            f"in {DEFINITION_FILE}, found {definitions}",
            file=sys.stderr,
        )
        ok = False
    if violations:
        print(
            "uu-scale: bare 52.5 literal outside L2WorldUnits. Use L2WorldUnits.UuPerMeter "
            "(meters -> UU) or L2WorldUnits.UuToUnity / VectorUtils.L2UuToUnity (UU -> meters):",
            file=sys.stderr,
        )
        for v in violations:
            print("  " + v, file=sys.stderr)
        ok = False
    if ok:
        print("uu-scale: OK (single definition in L2WorldUnits)")
    return 0 if ok else 1


if __name__ == "__main__":
    sys.exit(main())
