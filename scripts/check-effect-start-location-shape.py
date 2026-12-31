#!/usr/bin/env python3
"""Compare effect .mat start-location shape fields to sibling .uc emitter definitions.

Report-only by default (exit 0). Pass --strict to fail CI (PR2 gate).
"""
from __future__ import annotations

import argparse
import re
import sys
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
EFFECTS = ROOT / "l2-unity" / "Assets" / "Resources" / "Data" / "Effects"

BOX, SPHERE, POLAR, ALL = 0, 1, 2, 3

SUB_MAT = re.compile(r"_sub\d+$")

FLOAT_RE = re.compile(
    r"^\s*-\s+(?P<name>_HeLocationShape|_FullTlsShape|_UsePolar):\s*(?P<val>-?\d+(?:\.\d+)?)\s*$"
)


def normalize_start_location_shape(raw: str) -> str:
    raw = (raw or "").strip()
    table = {
        "0": "PTLS_Box",
        "1": "PTLS_Sphere",
        "2": "PTLS_Polar",
        "3": "PTLS_All",
    }
    return table.get(raw, raw)


def shape_ordinal(normalized: str) -> int | None:
    return {
        "PTLS_Box": BOX,
        "PTLS_Sphere": SPHERE,
        "PTLS_Polar": POLAR,
        "PTLS_All": ALL,
    }.get(normalized)


def legacy_polar_tls_flag(ordinal: int) -> float:
    return 1.0 if ordinal in (POLAR, ALL) else 0.0


def resolve_uc_path(mat_dir: Path) -> Path | None:
    local = sorted(mat_dir.glob("*.uc"))
    if local:
        return local[0]
    nested = mat_dir / f"{mat_dir.name}.uc"
    if nested.is_file():
        return nested
    parent = mat_dir.parent
    parent_uc = parent / f"{mat_dir.name}.uc"
    if parent_uc.is_file():
        return parent_uc
    return None


def parse_emitters(uc_text: str) -> dict[str, dict[str, str]]:
    emitters: dict[str, dict[str, str]] = {}
    current_name: str | None = None
    current: dict[str, str] = {}
    begin_rx = re.compile(r"^\s*Begin Object Class=\w+ Name=(?P<name>\w+)\s*$")

    for line in uc_text.splitlines():
        if begin_rx.match(line):
            if current_name is not None:
                emitters[current_name] = current
            current_name = begin_rx.match(line).group("name")
            current = {}
            continue
        if current_name is None:
            continue
        if line.strip().startswith("End Object"):
            emitters[current_name] = current
            current_name = None
            current = {}
            continue
        if "=" in line and not line.strip().startswith("//"):
            key, _, val = line.partition("=")
            key = key.strip()
            if key:
                current[key] = val.strip()

    if current_name is not None:
        emitters[current_name] = current
    return emitters


def read_mat_floats(mat_path: Path) -> dict[str, float]:
    out: dict[str, float] = {}
    text = mat_path.read_text(encoding="utf-8", errors="replace")
    for line in text.splitlines():
        m = FLOAT_RE.match(line)
        if m:
            out[m.group("name")] = float(m.group("val"))
    return out


def emitter_base_name(mat_path: Path) -> str:
    name = mat_path.stem
    if SUB_MAT.search(name):
        name = SUB_MAT.sub("", name)
    return name


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument(
        "--strict",
        action="store_true",
        help="Exit 1 when any material shape fields drift from UC.",
    )
    args = parser.parse_args()

    if not EFFECTS.is_dir():
        print(f"check-effect-start-location-shape: missing {EFFECTS}", file=sys.stderr)
        return 1

    mismatches: list[str] = []
    mats_without_uc: list[str] = []
    mats_uc_no_emitter: list[str] = []
    expected_by_shape = Counter()

    for mat_path in sorted(EFFECTS.rglob("*.mat")):
        rel = mat_path.relative_to(ROOT).as_posix()
        uc_path = resolve_uc_path(mat_path.parent)
        if uc_path is None:
            mats_without_uc.append(rel)
            continue

        emitters = parse_emitters(uc_path.read_text(encoding="utf-8", errors="replace"))
        base = emitter_base_name(mat_path)
        em = emitters.get(base)
        if em is None:
            mats_uc_no_emitter.append(rel)
            continue

        raw_shape = em.get("StartLocationShape", "0")
        norm = normalize_start_location_shape(raw_shape)
        ordinal = shape_ordinal(norm)
        if ordinal is None:
            mismatches.append(f"{rel}: unknown UC StartLocationShape={raw_shape!r}")
            continue

        expected_by_shape[ordinal] += 1
        floats = read_mat_floats(mat_path)
        legacy = legacy_polar_tls_flag(ordinal)

        if "_HeLocationShape" in floats and abs(floats["_HeLocationShape"] - ordinal) > 1e-3:
            mismatches.append(
                f"{rel}: _HeLocationShape={floats['_HeLocationShape']} expected {ordinal} ({norm})"
            )

        if "_FullTlsShape" in floats and abs(floats["_FullTlsShape"] - legacy) > 1e-3:
            mismatches.append(
                f"{rel}: _FullTlsShape={floats['_FullTlsShape']} expected {legacy} ({norm})"
            )

        if "_UsePolar" in floats and abs(floats["_UsePolar"] - legacy) > 1e-3:
            mismatches.append(
                f"{rel}: _UsePolar={floats['_UsePolar']} expected {legacy} ({norm})"
            )

    print(
        "check-effect-start-location-shape: "
        f"mismatches={len(mismatches)} "
        f"mats_without_uc={len(mats_without_uc)} "
        f"mats_uc_no_emitter={len(mats_uc_no_emitter)}"
    )
    shape_labels = {BOX: "box", SPHERE: "sphere", POLAR: "polar", ALL: "all"}
    for shape_id in (BOX, SPHERE, POLAR, ALL):
        print(
            f"  expected_by_shape {shape_labels[shape_id]} ({shape_id}): "
            f"{expected_by_shape[shape_id]}"
        )

    if mismatches:
        print("mismatch sample (first 15):")
        for line in mismatches[:15]:
            print("  " + line)

    if mats_without_uc:
        print("mats without matching .uc (first 10):")
        for line in mats_without_uc[:10]:
            print("  " + line)

    if args.strict and mismatches:
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())