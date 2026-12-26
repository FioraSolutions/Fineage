#!/usr/bin/env python3
"""Audit / patch SpriteEmitter materials where UC UseDirectionAs=PTDU_Up but _OrientationMode != 1."""
from __future__ import annotations

import argparse
import re
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
EFFECTS = REPO / "l2-unity" / "Assets/Resources/Data/Effects"
BEGIN_OBJECT_RE = re.compile(
    r"^\s*Begin Object Class=(?P<class>\w+) Name=(?P<name>\w+)\s*$", re.IGNORECASE
)
USE_DIR_RE = re.compile(r"^\s*UseDirectionAs=(?P<value>\S+)\s*$", re.IGNORECASE)
ORIENT_LINE_RE = re.compile(
    r"^(?P<indent>\s*)- _OrientationMode:\s*(?P<val>\d+(?:\.\d+)?)\s*$",
    re.MULTILINE,
)
# Unity serializes m_Floats list items as four spaces before the dash.
MAT_FLOAT_LIST_INDENT = "    "
EXPECTED_ORIENTATION_LINE = f"{MAT_FLOAT_LIST_INDENT}- _OrientationMode: 1"
SPRITE_SHADER_GUID = "748e51cf1e6d475fbb467f790cbb8a74"
MANIFEST_DEFAULT = (
    REPO
    / "l2-unity/Assets/Editor/EditModeTests/pr2932_ptdu_up_mat_paths.txt"
)


def normalize_use_direction_as(value: str | None) -> str:
    if not value:
        return "PTDU_None"
    trimmed = value.strip().rstrip(",")
    table = {
        "0": "PTDU_None",
        "1": "PTDU_Up",
        "2": "PTDU_Right",
        "3": "PTDU_Forward",
        "4": "PTDU_Normal",
        "5": "PTDU_UpAndNormal",
        "6": "PTDU_RightAndNormal",
        "7": "PTDU_Scale",
    }
    if trimmed in table:
        return table[trimmed]
    return trimmed


def parse_uc_emitters(text: str) -> list[dict]:
    emitters: list[dict] = []
    current: dict | None = None
    for line in text.splitlines():
        begin = BEGIN_OBJECT_RE.match(line)
        if begin:
            if current is not None:
                emitters.append(current)
            current = {
                "class": begin.group("class"),
                "name": begin.group("name"),
                "use_direction_as": None,
            }
            continue
        if current is None:
            continue
        if line.strip().startswith("End Object"):
            emitters.append(current)
            current = None
            continue
        uda = USE_DIR_RE.match(line)
        if uda:
            current["use_direction_as"] = uda.group("value")
    if current is not None:
        emitters.append(current)
    return emitters


def mat_paths_for_emitter(uc_path: Path, emitter_name: str) -> list[Path]:
    uc_dir = uc_path.parent
    stem = uc_path.stem
    out: list[Path] = []
    for folder in (uc_dir / stem, uc_dir):
        exact = folder / f"{emitter_name}.mat"
        if exact.is_file():
            out.append(exact)
        if folder.is_dir():
            out.extend(sorted(folder.glob(f"{emitter_name}_sub*.mat")))
    return out


def is_unified_sprite_mat(mat_path: Path) -> bool:
    try:
        text = mat_path.read_text(encoding="utf-8", errors="replace")
    except OSError:
        return False
    return SPRITE_SHADER_GUID in text and "_OrientationMode" in text


def read_orientation_mode(mat_path: Path) -> float | None:
    text = mat_path.read_text(encoding="utf-8", errors="replace")
    m = ORIENT_LINE_RE.search(text)
    if not m:
        return None
    return float(m.group("val"))


def orientation_line_needs_patch(text: str, expected: float = 1.0) -> bool:
    m = ORIENT_LINE_RE.search(text)
    if not m:
        return True
    if abs(float(m.group("val")) - expected) > 1e-4:
        return True
    correct = f"{MAT_FLOAT_LIST_INDENT}- _OrientationMode: {expected:g}"
    return m.group(0) != correct


def patch_orientation_mode(mat_path: Path, expected: float = 1.0) -> bool:
    text = mat_path.read_text(encoding="utf-8", errors="replace")
    replacement = f"{MAT_FLOAT_LIST_INDENT}- _OrientationMode: {expected:g}"

    def repl(_m: re.Match[str]) -> str:
        return replacement

    new_text, n = ORIENT_LINE_RE.subn(repl, text, count=1)
    if n == 0:
        return False
    if new_text != text:
        mat_path.write_text(new_text, encoding="utf-8")
    return True


def load_manifest_paths(manifest: Path) -> list[Path]:
    paths: list[Path] = []
    for line in manifest.read_text(encoding="utf-8").splitlines():
        trimmed = line.strip()
        if not trimmed or trimmed.startswith("#"):
            continue
        rel = trimmed.removeprefix("Assets/")
        paths.append(REPO / "l2-unity" / "Assets" / rel)
    return paths


def repair_manifest(manifest: Path, expected: float = 1.0) -> tuple[int, int]:
    patched = 0
    missing = 0
    for mat_path in load_manifest_paths(manifest):
        if not mat_path.is_file():
            missing += 1
            continue
        if patch_orientation_mode(mat_path, expected):
            patched += 1
    return patched, missing


def collect_mismatches() -> list[tuple[str, float | None]]:
    mismatches: list[tuple[str, float | None]] = []
    for uc_path in sorted(EFFECTS.rglob("*.uc")):
        emitters = parse_uc_emitters(uc_path.read_text(encoding="utf-8", errors="replace"))
        for em in emitters:
            if em["class"] != "SpriteEmitter":
                continue
            if normalize_use_direction_as(em["use_direction_as"]) != "PTDU_Up":
                continue
            for mat_path in mat_paths_for_emitter(uc_path, em["name"]):
                if not is_unified_sprite_mat(mat_path):
                    continue
                rel = mat_path.relative_to(REPO / "l2-unity").as_posix()
                asset_path = rel if rel.startswith("Assets/") else "Assets/" + rel.split("Assets/", 1)[-1]
                text = mat_path.read_text(encoding="utf-8", errors="replace")
                if orientation_line_needs_patch(text, 1.0):
                    got = read_orientation_mode(mat_path)
                    mismatches.append((asset_path, got))
    # stable sort, dedupe
    seen: set[str] = set()
    unique: list[tuple[str, float | None]] = []
    for path, got in sorted(mismatches):
        if path in seen:
            continue
        seen.add(path)
        unique.append((path, got))
    return unique


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument(
        "--write-manifest",
        type=Path,
        help="Write asset paths (one per line) for mismatched materials",
    )
    parser.add_argument(
        "--patch",
        action="store_true",
        help="Set _OrientationMode to 1 on mismatched unified SpriteEmitter mats",
    )
    parser.add_argument(
        "--repair-manifest",
        type=Path,
        nargs="?",
        const=MANIFEST_DEFAULT,
        help="Re-apply orientation line on every path in the manifest (fixes YAML indent)",
    )
    args = parser.parse_args()

    if args.repair_manifest is not None:
        patched, missing = repair_manifest(args.repair_manifest)
        if missing:
            print(f"Missing {missing} manifest paths", file=sys.stderr)
        print(f"Repaired orientation line on {patched} materials", file=sys.stderr)
        if not args.write_manifest and not args.patch:
            return 1 if missing else 0

    mismatches = collect_mismatches()
    print(f"PTDU_Up sprite materials needing _OrientationMode=1: {len(mismatches)}", file=sys.stderr)

    if args.write_manifest:
        header = (
            "# PR B / Refs #2932: SpriteEmitter UC PTDU_Up (UseDirectionAs=1) unified mats\n"
            "# where committed _OrientationMode was not 1 (MaterialConfigurator parity).\n"
        )
        lines = [m[0] for m in mismatches]
        args.write_manifest.write_text(header + "\n".join(lines) + "\n", encoding="utf-8")
        print(f"Wrote {len(lines)} paths to {args.write_manifest}", file=sys.stderr)

    if args.patch:
        patched = 0
        for asset_path, _ in mismatches:
            disk = REPO / "l2-unity" / asset_path
            if patch_orientation_mode(disk, 1.0):
                patched += 1
        print(f"Patched {patched} materials", file=sys.stderr)

    return 0


if __name__ == "__main__":
    raise SystemExit(main())