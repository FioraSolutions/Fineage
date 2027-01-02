#!/usr/bin/env python3
"""Committed alpha-test probes: one helper (#2042 duplicate-paths §3).

Runtime/editor code must not call ``GetFloat("_AlphaClip")`` to decide cutout; use
``L2Ue2MaterialApply.MaterialHasCommittedAlphaTest``. EditMode tests may read material
properties for assertions.
"""
from __future__ import annotations

import re
import subprocess
import sys

PROBE = re.compile(r'GetFloat\(\s*"_AlphaClip"\s*\)')
APPLY = "l2-unity/Assets/Scripts/Fineage.Game/Rendering/L2Ue2MaterialApply.cs"
TEST_MARKERS = ("/Tests/", "/EditModeTests/")


def is_test_path(path: str) -> bool:
    return any(m in path for m in TEST_MARKERS)


def scan() -> list[tuple[str, int, str]]:
    res = subprocess.run(
        ["git", "grep", "-n", r'GetFloat("_AlphaClip")', "--", "l2-unity/Assets/*.cs"],
        text=True,
        capture_output=True,
    )
    if res.returncode not in (0, 1):
        raise SystemExit("git grep failed: " + res.stderr.strip())
    hits: list[tuple[str, int, str]] = []
    for line in res.stdout.splitlines():
        if ":" not in line:
            continue
        path, rest = line.split(":", 1)
        no_str, _, code = rest.partition(":")
        if path == APPLY or is_test_path(path):
            continue
        if not PROBE.search(code):
            continue
        hits.append((path, int(no_str), code.strip()))
    return hits


def self_test() -> None:
    assert PROBE.search('mat.GetFloat("_AlphaClip")')
    assert not scan() or all(is_test_path(p) or p == APPLY for p, _, _ in scan())
    print("check-alpha-clip-probes: self-test ok")


def main() -> int:
    if "--self-test" in sys.argv:
        self_test()
        return 0
    hits = scan()
    for path, no, code in hits:
        print(f"ERROR {path}:{no}: inline _AlphaClip probe: {code}", file=sys.stderr)
        print("       use L2Ue2MaterialApply.MaterialHasCommittedAlphaTest", file=sys.stderr)
    if hits:
        print(f"check-alpha-clip-probes: {len(hits)} problem(s)", file=sys.stderr)
        return 1
    print("check-alpha-clip-probes: ok")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())