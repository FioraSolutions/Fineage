#!/usr/bin/env python3
"""Icon Resources path: spelled only in ItemIconIndex (#2042 duplicate-paths §4).

The folder constant ``Data/SysTextures/Icon`` must not appear as a string literal in
call-site code; resolve through ItemIconIndex / ItemIconResolver.
"""
from __future__ import annotations

import re
import subprocess
import sys

LITERAL = re.compile(r"Data/SysTextures/Icon")
INDEX = "l2-unity/Assets/Scripts/Fineage.Game/Item/ItemIconIndex.cs"
RESOLVER = "l2-unity/Assets/Scripts/Fineage.UI/ItemIconResolver.cs"
ALLOW = {INDEX, RESOLVER}
TEST_MARKERS = ("/Tests/", "/EditModeTests/")


def is_test_path(path: str) -> bool:
    return any(m in path for m in TEST_MARKERS)


def scan() -> list[tuple[str, int, str]]:
    res = subprocess.run(
        ["git", "grep", "-n", "Data/SysTextures/Icon", "--", "l2-unity/Assets/*.cs"],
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
        if path in ALLOW or is_test_path(path):
            continue
        if not LITERAL.search(code):
            continue
        hits.append((path, int(no_str), code.strip()))
    return hits


def self_test() -> None:
    assert LITERAL.search('"Data/SysTextures/Icon/foo"')
    print("check-icon-folder-single-path: self-test ok")


def main() -> int:
    if "--self-test" in sys.argv:
        self_test()
        return 0
    hits = scan()
    for path, no, code in hits:
        print(f"ERROR {path}:{no}: icon folder literal: {code}", file=sys.stderr)
        print("       route through ItemIconIndex", file=sys.stderr)
    if hits:
        print(f"check-icon-folder-single-path: {len(hits)} problem(s)", file=sys.stderr)
        return 1
    print("check-icon-folder-single-path: ok")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())