#!/usr/bin/env python3
"""Runtime StreamingAssets paths must match on-disk casing under l2-unity/Assets/StreamingAssets.

Linux/macOS standalone builds are case-sensitive; a Loader that opens Data/Meta/Logongrp.txt
when the file is logongrp.txt loads nothing (#FIN-1010).

Scans runtime C# under l2-unity/Assets/Scripts (excluding Editor/, Tests/, Tools/).

  python3 scripts/check-streamingassets-runtime-paths.py --self-test
  python3 -m unittest -q scripts/test_check_streamingassets_runtime_paths.py
  python3 scripts/check-streamingassets-runtime-paths.py
"""
from __future__ import annotations

import argparse
import re
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
STREAMING = ROOT / "l2-unity" / "Assets" / "StreamingAssets"
SCRIPTS = ROOT / "l2-unity" / "Assets" / "Scripts"
SKIP_DIRS = frozenset({"Editor", "Tests", "Tools"})

# Packaged fallback when only the .gz ships (see OfficialAmbientSoundTable.ResolveDefaultBytes).
OPTIONAL_MISSING = frozenset(
    {
        "Data/Meta/Sounds/official-ambient-objects.tsv",
    }
)

COMBINE_RE = re.compile(
    r"Path\.Combine\s*\(\s*(?:UnityEngine\.)?Application\.streamingAssetsPath\s*,\s*([^)]+)\)",
    re.IGNORECASE,
)
CONST_RE = re.compile(
    r"(?:public\s+)?(?:const|static\s+readonly)\s+string\s+(\w+)\s*=\s*\"([^\"]*)\"",
)
DYNAMIC_RE = re.compile(
    r"(\+\s*\w+|\w+\s*\+|mapId|\.geodata|GetCurrentDirectory)",
    re.IGNORECASE,
)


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
    for path in sorted(SCRIPTS.rglob("*.cs")):
        if any(part in SKIP_DIRS for part in path.relative_to(SCRIPTS).parts):
            continue
        files.append(path)
    return files


def load_consts(path: Path) -> dict[str, str]:
    consts: dict[str, str] = {}
    text = path.read_text(encoding="utf-8", errors="replace")
    for match in CONST_RE.finditer(text):
        consts[match.group(1)] = match.group(2)
    return consts


def global_const_index() -> dict[str, str]:
    merged: dict[str, str] = {}
    for path in iter_runtime_cs_files():
        for name, value in load_consts(path).items():
            merged[name] = value
    return merged


def build_disk_index() -> tuple[dict[str, str], set[str]]:
    files: dict[str, str] = {}
    dirs: set[str] = set()
    if not STREAMING.is_dir():
        return files, dirs
    for entry in STREAMING.rglob("*"):
        rel = entry.relative_to(STREAMING).as_posix()
        if entry.is_dir():
            dirs.add(rel)
        elif entry.name.endswith(".meta"):
            continue
        else:
            files[rel.lower()] = rel
    # Parent dirs for nested files.
    for rel in list(files.values()):
        part = rel
        while "/" in part:
            part = part.rsplit("/", 1)[0]
            dirs.add(part)
    return files, dirs


def resolve_args(arg_text: str, file_consts: dict[str, str], global_consts: dict[str, str]) -> str | None:
    if DYNAMIC_RE.search(arg_text):
        return None
    parts: list[str] = []
    for piece in re.split(r"\s*,\s*", arg_text.strip()):
        if piece.startswith('"') and piece.endswith('"'):
            parts.append(piece[1:-1])
            continue
        ident = piece.split(".")[-1] if "." in piece else piece
        value = file_consts.get(ident) or global_consts.get(ident)
        if value is None:
            return None
        parts.append(value)
    if not parts:
        return None
    return "/".join(parts).replace("\\", "/")


def path_violation(rel: str, disk_files: dict[str, str], disk_dirs: set[str]) -> str | None:
    key = rel.lower()
    if key in disk_files:
        if disk_files[key] != rel:
            return f"case mismatch code={rel} disk={disk_files[key]}"
        return None
    if rel in disk_dirs:
        return None
    if rel in OPTIONAL_MISSING:
        return None
    return f"missing StreamingAssets path {rel}"


def scan_file(
    path: Path,
    global_consts: dict[str, str],
    disk_files: dict[str, str],
    disk_dirs: set[str],
) -> list[str]:
    hits: list[str] = []
    display = path.relative_to(ROOT) if path.is_relative_to(ROOT) else path.name
    file_consts = load_consts(path)
    editor_depth = 0
    text = path.read_text(encoding="utf-8", errors="replace")
    for line_no, raw in enumerate(text.splitlines(), start=1):
        line = raw.strip()
        if line.startswith("#if") and "UNITY_EDITOR" in line:
            editor_depth += 1
            continue
        if line.startswith("#elif") and "UNITY_EDITOR" in line:
            editor_depth += 1
            continue
        if line.startswith("#endif"):
            if editor_depth:
                editor_depth -= 1
            continue
        if editor_depth:
            continue
        code = strip_line_comment(raw)
        for match in COMBINE_RE.finditer(code):
            rel = resolve_args(match.group(1), file_consts, global_consts)
            if rel is None:
                continue
            issue = path_violation(rel, disk_files, disk_dirs)
            if issue:
                hits.append(f"{display}:{line_no}: {issue}")
    return hits


def run_check() -> int:
    if not STREAMING.is_dir():
        print(f"ERROR: missing {STREAMING}", file=sys.stderr)
        return 1
    global_consts = global_const_index()
    disk_files, disk_dirs = build_disk_index()
    violations: list[str] = []
    for path in iter_runtime_cs_files():
        violations.extend(scan_file(path, global_consts, disk_files, disk_dirs))
    if violations:
        print("ERROR: StreamingAssets runtime path guard:", file=sys.stderr)
        for row in sorted(violations):
            print("  " + row, file=sys.stderr)
        return 1
    print(f"StreamingAssets runtime path guard OK ({len(iter_runtime_cs_files())} files)")
    return 0


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--self-test", action="store_true")
    args = parser.parse_args()
    if args.self_test:
        suite = unittest.defaultTestLoader.discover(
            str(ROOT / "scripts"),
            pattern="test_check_streamingassets_runtime_paths.py",
        )
        return 0 if unittest.TextTestRunner(verbosity=1).run(suite).wasSuccessful() else 1
    return run_check()


if __name__ == "__main__":
    sys.exit(main())