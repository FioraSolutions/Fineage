#!/usr/bin/env python3
"""Forbid OS credential vaults (macOS Keychain, Windows Credential Manager) in the client.

"Remember me" on the login screen stores the account and password in Unity PlayerPrefs
(LoginRememberStore). The Keychain path prompted for the system password, so it was removed
and must not come back: no Security.framework / SecKeychain / SecItem calls, no advapi32
credential calls, and no native plugin built for them.
"""

from __future__ import annotations

import argparse
import re
import sys
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[1]
ASSETS = REPO_ROOT / "l2-unity/Assets"

CODE_SUFFIXES = {".cs", ".mm", ".m", ".h", ".cpp", ".c"}
NATIVE_SUFFIXES = {".bundle", ".dylib", ".so", ".dll", ".a"}

PATTERNS = (
    re.compile(r"\bSec(?:Keychain|Item)\w*"),
    re.compile(r"Security\.framework"),
    re.compile(r"\bCred(?:Read|Write|Delete|Enumerate)\w*"),
    re.compile(r"\badvapi32\b"),
)

SKIP_DIRS = {"Library", "Temp", "obj"}


def iter_files(root: Path):
    for path in sorted(root.rglob("*")):
        if not path.is_file():
            continue
        if any(part in SKIP_DIRS for part in path.parts):
            continue
        yield path


def find_violations(root: Path) -> list[str]:
    violations: list[str] = []
    for path in iter_files(root):
        suffix = path.suffix.lower()
        # Unity bundles are directories; a native plugin file named for the vault is caught by name.
        if suffix in NATIVE_SUFFIXES and re.search(r"keychain|credential|vault", path.name, re.I):
            violations.append(f"{path}: native plugin for an OS credential vault")
            continue
        if suffix not in CODE_SUFFIXES:
            continue
        text = path.read_text(encoding="utf-8", errors="replace")
        for pattern in PATTERNS:
            match = pattern.search(text)
            if match:
                line = text.count("\n", 0, match.start()) + 1
                violations.append(f"{path}:{line}: '{match.group(0)}'")
    return violations


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--assets", type=Path, default=ASSETS)
    args = parser.parse_args()

    if not args.assets.is_dir():
        print(f"missing assets folder: {args.assets}", file=sys.stderr)
        return 1

    violations = find_violations(args.assets)
    if violations:
        print("OS credential vault usage found. Remember me must use PlayerPrefs (LoginRememberStore):")
        for item in violations:
            print("  - " + item)
        return 1

    print("ok: no OS credential vault (Keychain / Credential Manager) usage in client assets")
    return 0


if __name__ == "__main__":
    sys.exit(main())
