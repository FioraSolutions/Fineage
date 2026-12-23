#!/usr/bin/env python3
"""Standalone player must not read repo-only paths (docs/, ref/, interlude-ref via Application.dataPath).

Editor/dev machines often have the full git tree next to Assets/, so a loader that walks
``../docs/interlude-ref`` appears to work in Play Mode and in the Editor, then crashes a
Windows/macOS zip where only ``*_Data/StreamingAssets`` ships (#playtest gray screen).

Scans runtime C# under ``l2-unity/Assets/Scripts`` excluding ``Editor/``, ``Tests/``, and
``Tools/`` (bake/import tooling that intentionally uses the repository root).

  python3 scripts/check-runtime-repo-paths.py --self-test
  python3 scripts/check-runtime-repo-paths.py
"""
from __future__ import annotations

import argparse
import re
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SCRIPTS_ROOT = ROOT / "l2-unity" / "Assets" / "Scripts"
SKIP_DIRS = {"Editor", "Tests", "Tools"}

# Code lines matching these force a failure (comments stripped per line).
FORBIDDEN = (
    re.compile(r"Application\.dataPath.*\.\./.*(?:docs|Docs|interlude-ref|ref/)", re.I),
    re.compile(r'Path\.Combine\s*\(\s*Application\.dataPath\s*,\s*"\.\.', re.I),
    re.compile(r'"\.\./docs/', re.I),
    re.compile(r'"docs/interlude-ref', re.I),
    re.compile(r'"Docs/interlude-ref', re.I),
    re.compile(r'Directory\.GetCurrentDirectory\s*\(', re.I),
)

# Bake/domain helpers take an explicit repository root from editor tools — not Application.dataPath.
ALLOWLIST = {
    SCRIPTS_ROOT / "Fineage.Domain" / "World",
}


def strip_line_comment(line: str) -> str:
    in_string = False
    escape = False
    for index, char in enumerate(line):
        if escape:
            escape = False
            continue
        if char == "\\" and in_string:
            escape = True
            continue
        if char == '"':
            in_string = not in_string
            continue
        if not in_string and char == "/" and index + 1 < len(line) and line[index + 1] == "/":
            return line[:index]
    return line


def iter_runtime_cs_files() -> list[Path]:
    files: list[Path] = []
    for path in sorted(SCRIPTS_ROOT.rglob("*.cs")):
        if any(part in SKIP_DIRS for part in path.relative_to(SCRIPTS_ROOT).parts):
            continue
        if any(path.is_relative_to(allowed) for allowed in ALLOWLIST if allowed.is_dir()):
            continue
        files.append(path)
    return files


def scan_file(path: Path) -> list[str]:
    hits: list[str] = []
    text = path.read_text(encoding="utf-8", errors="replace")
    in_block = False
    editor_if_depth = 0
    display = path.relative_to(ROOT) if path.is_relative_to(ROOT) else path.name
    for line_no, raw in enumerate(text.splitlines(), start=1):
        line = raw.strip()
        if in_block:
            if "*/" in line:
                in_block = False
            continue
        if line.startswith("/*"):
            in_block = "*/" not in line
            continue
        if line.startswith("*"):
            continue
        if line.startswith("#if") and "UNITY_EDITOR" in line:
            editor_if_depth += 1
            continue
        if line.startswith("#elif") and "UNITY_EDITOR" in line:
            editor_if_depth += 1
            continue
        if line.startswith("#endif"):
            if editor_if_depth > 0:
                editor_if_depth -= 1
            continue
        if editor_if_depth > 0:
            continue
        code = strip_line_comment(raw)
        for pattern in FORBIDDEN:
            if pattern.search(code):
                hits.append(f"{display}:{line_no}: {raw.strip()}")
                break
    return hits


def run_check() -> int:
    violations: list[str] = []
    for path in iter_runtime_cs_files():
        violations.extend(scan_file(path))
    if violations:
        print("ERROR: runtime scripts reference repo-only paths (standalone builds will miss them):", file=sys.stderr)
        for row in violations:
            print("  " + row, file=sys.stderr)
        return 1
    print(f"runtime repo-path guard OK ({len(iter_runtime_cs_files())} files)")
    return 0


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--self-test", action="store_true", help="run scripts/test_check_runtime_repo_paths.py")
    args = parser.parse_args()
    if args.self_test:
        import subprocess

        test = ROOT / "scripts" / "test_check_runtime_repo_paths.py"
        return subprocess.call([sys.executable, str(test), "-q"])
    return run_check()


if __name__ == "__main__":
    raise SystemExit(main())