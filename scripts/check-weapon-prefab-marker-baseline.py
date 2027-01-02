#!/usr/bin/env python3
"""Shrink-only guard for LineageWeapons prefabs with bad/missing Sword markers (Refs #3021).

Baseline lists prefabs that still need a marker rebake. When markers are fixed, remove the stem from
the baseline (list only shrinks). Prefabs not in the baseline must carry a non-degenerate Sword span
on disk (same ~1 cm floor as WeaponPrefabMarkerBaseline3021EditModeTests).
"""
from __future__ import annotations

import argparse
import math
import re
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
PREFAB_DIR = REPO / "l2-unity/Assets/Resources/Data/Animations/LineageWeapons"
DEFAULT_BASELINE = REPO / "scripts/weapon-prefab-shrunk-markers-baseline.txt"
MIN_HEALTHY_MARKER_SPAN_M = 0.05


def load_baseline(path: Path) -> tuple[set[str], set[str]]:
    if not path.is_file():
        raise FileNotFoundError(f"baseline missing: {path}")
    section = "degenerate"
    degenerate: set[str] = set()
    missing: set[str] = set()
    for raw in path.read_text(encoding="utf-8").splitlines():
        line = raw.strip()
        if not line or line.startswith("#"):
            if line.startswith("# section:"):
                section = line.split(":", 1)[1].strip()
            continue
        stem = line
        if not stem.endswith("_wp"):
            stem = stem + "_wp" if not stem.endswith("_wp.prefab") else stem
        if stem.endswith(".prefab"):
            stem = stem[: -len(".prefab")]
        if section == "missing_markers":
            missing.add(stem)
        else:
            degenerate.add(stem)
    return degenerate, missing


def read_marker_span_meters(prefab_path: Path) -> float | None:
    """Distance between Sword_Tip and Sword_Base on the prefab root, or None if markers absent."""
    text = prefab_path.read_text(encoding="utf-8", errors="replace")
    positions: dict[str, tuple[float, float, float]] = {}
    for name in ("Sword_Tip", "Sword_Base"):
        pat = re.compile(
            rf"m_Name: {name}\n(?:.*?\n)*?  m_LocalPosition: "
            r"\{x: ([^,]+), y: ([^,]+), z: ([^}]+)\}",
            re.MULTILINE,
        )
        m = pat.search(text)
        if not m:
            return None
        positions[name] = (float(m.group(1)), float(m.group(2)), float(m.group(3)))
    a = positions["Sword_Tip"]
    b = positions["Sword_Base"]
    return math.dist(a, b)


def current_prefab_stems() -> set[str]:
    if not PREFAB_DIR.is_dir():
        return set()
    return {p.stem for p in PREFAB_DIR.glob("*_wp.prefab")}


def check(baseline_path: Path) -> list[str]:
    errors: list[str] = []
    degenerate, missing = load_baseline(baseline_path)
    allowed = degenerate | missing
    current = current_prefab_stems()

    orphans = sorted(current - allowed)
    unhealthy_orphans: list[str] = []
    for stem in orphans:
        prefab = PREFAB_DIR / f"{stem}.prefab"
        span = read_marker_span_meters(prefab)
        if span is None:
            unhealthy_orphans.append(f"{stem} (missing Sword_Tip/Sword_Base)")
            continue
        if span < MIN_HEALTHY_MARKER_SPAN_M:
            unhealthy_orphans.append(f"{stem} (marker span {span:.4f}m)")
    if unhealthy_orphans:
        errors.append(
            "weapon prefab(s) not in baseline and still have degenerate or missing markers "
            "(rebake with scripts/rebake-hero-weapon-prefab-markers.py or L2WeaponPrefabBuilder, "
            "or add to baseline only while still bad): "
            + ", ".join(unhealthy_orphans[:20])
            + (" ..." if len(unhealthy_orphans) > 20 else "")
        )

    for stem in sorted(allowed):
        prefab = PREFAB_DIR / f"{stem}.prefab"
        if not prefab.is_file():
            errors.append(f"baseline lists {stem} but prefab is missing: {prefab.relative_to(REPO)}")

    extra = sorted(allowed - current)
    for stem in extra:
        if stem in degenerate:
            errors.append(
                f"baseline section:degenerate lists {stem} but prefab was removed — "
                f"delete its line from {baseline_path.relative_to(REPO)}"
            )
        else:
            errors.append(
                f"baseline section:missing_markers lists {stem} but prefab was removed — "
                f"delete its line from {baseline_path.relative_to(REPO)}"
            )

    return errors


def self_test() -> None:
    degenerate, missing = load_baseline(DEFAULT_BASELINE)
    assert degenerate, "expected degenerate section entries"
    assert missing, "expected missing_markers section entries"
    assert len(degenerate & missing) == 0, "stem must not appear in both sections"
    stem = next(iter(degenerate))
    assert stem.endswith("_wp"), "baseline stems must be *_wp"


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--baseline", type=Path, default=DEFAULT_BASELINE)
    parser.add_argument("--check", action="store_true")
    parser.add_argument("--self-test", action="store_true")
    args = parser.parse_args()
    if args.self_test:
        self_test()
        print("check-weapon-prefab-marker-baseline: self-test ok")
        return 0
    if not args.check:
        parser.print_help()
        return 2
    errors = check(args.baseline)
    if errors:
        for e in errors:
            print(e, file=sys.stderr)
        return 1
    degenerate, missing = load_baseline(args.baseline)
    print(
        f"check-weapon-prefab-marker-baseline: OK "
        f"({len(current_prefab_stems())} prefabs; "
        f"baseline degenerate={len(degenerate)} missing_markers={len(missing)})"
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())