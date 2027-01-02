#!/usr/bin/env python3
"""Shrink-only guard for LineageWeapons prefabs with bad/missing Sword markers (Refs #3021).

Baseline lists prefabs that still need a marker rebake. When markers are fixed, remove the stem from
the baseline (list only shrinks). Prefabs not in the baseline must carry a non-degenerate Sword span
on disk within 1% of the mesh/catalog reference span (same as WeaponSwordMarkerBake.ValidateBakedSpan).
"""
from __future__ import annotations

import argparse
import csv
import math
import re
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
PREFAB_DIR = REPO / "l2-unity/Assets/Resources/Data/Animations/LineageWeapons"
DEFAULT_BASELINE = REPO / "scripts/weapon-prefab-shrunk-markers-baseline.txt"
CATALOG_TSV = REPO / "l2-unity/docs/interlude-ref/weapon-blade-axis.tsv"
SPAN_RELATIVE_TOLERANCE = 0.01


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
        if stem.endswith(".prefab"):
            stem = stem[: -len(".prefab")]
        if section == "missing_markers":
            missing.add(stem)
        else:
            degenerate.add(stem)
    return degenerate, missing


def load_catalog_mesh_spans() -> dict[str, float]:
    spans: dict[str, float] = {}
    if not CATALOG_TSV.is_file():
        return spans
    with CATALOG_TSV.open(encoding="utf-8") as f:
        for row in csv.DictReader(f, delimiter="\t"):
            stem = row.get("mesh_stem", "")
            val = row.get("mesh_bounds_span_m") or row.get("socket_span_m")
            if stem and val:
                try:
                    spans[stem] = float(val)
                except ValueError:
                    pass
    return spans


def go_file_id(text: str, marker_name: str) -> str | None:
    block_pat = re.compile(r"--- !u!1 &(\d+)\nGameObject:(.*?)(?=\n--- !u!|\Z)", re.DOTALL)
    name_pat = re.compile(rf"^\s+m_Name: {re.escape(marker_name)}\s*$", re.MULTILINE)
    for m in block_pat.finditer(text):
        if name_pat.search(m.group(2)):
            return m.group(1)
    return None


def read_marker_local(text: str, marker_name: str) -> tuple[float, float, float] | None:
    gid = go_file_id(text, marker_name)
    if not gid:
        return None
    pat = re.compile(
        rf"--- !u!4 &\d+\nTransform:\n(?:.*?\n)*?  m_GameObject: {{fileID: {gid}}}\n"
        rf"(?:.*?\n)*?  m_LocalPosition: \{{x: ([^,]+), y: ([^,]+), z: ([^}}]+)\}}",
        re.MULTILINE,
    )
    m = pat.search(text)
    if not m:
        return None
    return float(m.group(1)), float(m.group(2)), float(m.group(3))


def read_marker_span_meters(prefab_path: Path) -> float | None:
    text = prefab_path.read_text(encoding="utf-8", errors="replace")
    tip = read_marker_local(text, "Sword_Tip")
    base = read_marker_local(text, "Sword_Base")
    if tip is None or base is None:
        return None
    return math.dist(tip, base)


def validate_baked_span(reference: float, baked: float) -> tuple[bool, str]:
    if reference < 1e-6:
        return False, "reference span is zero"
    rel = abs(baked - reference) / reference
    if rel > SPAN_RELATIVE_TOLERANCE:
        return (
            False,
            f"marker span {baked:.6f}m differs from reference {reference:.6f}m by "
            f"{rel * 100:.2f}% (max {SPAN_RELATIVE_TOLERANCE * 100:.1f}%)",
        )
    return True, ""


def current_prefab_stems() -> set[str]:
    if not PREFAB_DIR.is_dir():
        return set()
    return {p.stem for p in PREFAB_DIR.glob("*_wp.prefab")}


def check(baseline_path: Path) -> list[str]:
    errors: list[str] = []
    catalog_spans = load_catalog_mesh_spans()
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
        ref = catalog_spans.get(stem)
        if ref is None or ref < 1e-6:
            unhealthy_orphans.append(f"{stem} (no catalog mesh_bounds_span_m for span check)")
            continue
        ok, err = validate_baked_span(ref, span)
        if not ok:
            unhealthy_orphans.append(f"{stem} ({err})")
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
    # fileID-based lookup on a hero prefab (must not confuse root mesh with Sword_Tip child)
    hero = PREFAB_DIR / "the_axe_of_hero_m00_wp.prefab"
    assert hero.is_file(), "hero axe prefab required for self-test"
    text = hero.read_text(encoding="utf-8")
    root_id = go_file_id(text, "the_axe_of_hero_m00_wp")
    tip_id = go_file_id(text, "Sword_Tip")
    assert root_id and tip_id and root_id != tip_id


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