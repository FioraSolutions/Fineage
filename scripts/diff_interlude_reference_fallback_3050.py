#!/usr/bin/env python3
"""Compare Interlude reference-usk fallback: loose (any desc match) vs Ready-only (#3050 PR review).

Scans every skill_id in skill-visual-table.txt at level 1. Reports skills whose fallback
acceptance changes between the two gates. Intended outcome on current data: only semantics
for skills with missing desc assets (if any); mob 4144 stays Ready under both gates.
"""

from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VISUAL_TABLE = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/SkillVisual/skill-visual-table.txt"
H5_PLACEMENT = ROOT / "l2-unity/docs/interlude-ref/skill-effects-h5-placement.tsv"
SKILLGRP = ROOT / "l2-unity/docs/interlude-ref/dats/skillgrp.tsv"
PLACEMENT = ROOT / "l2-unity/docs/interlude-ref/skills/skill-effect-placement.tsv"
PREFABS = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/SkillVisual/effect-prefabs.txt"
H5_CLASS = re.compile(r"l2_(\d+)_skill", re.I)
DESC_REF = re.compile(r"desc=(\d+)", re.I)


def load_table() -> list[dict[str, str]]:
    rows: list[dict[str, str]] = []
    for line in VISUAL_TABLE.read_text(encoding="utf-8").splitlines():
        if line.startswith("skill_id"):
            continue
        if not line.strip():
            continue
        sid, binding, visual, _effects, source = (line.split("\t") + ["", "", "", "", ""])[:5]
        rows.append(
            {
                "skill_id": int(sid),
                "binding": binding,
                "visual_key": visual,
                "source": source,
            }
        )
    return rows


def load_prefabs() -> set[str]:
    keys: set[str] = set()
    for line in PREFABS.read_text(encoding="utf-8").splitlines():
        if not line.strip() or line.startswith("#") or line.startswith("asset_key"):
            continue
        keys.add(line.split("\t", 1)[0].strip().lower())
    return keys


def load_h5_classes() -> set[str]:
    header = H5_PLACEMENT.read_text(encoding="utf-8").splitlines()[0].split("\t")
    col = {name: i for i, name in enumerate(header)}
    classes: set[str] = set()
    for line in H5_PLACEMENT.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        cols = line.split("\t")
        cls = cols[col["class"]].strip().lower() if col["class"] < len(cols) else ""
        if cls:
            classes.add(cls)
    return classes


def skillgrp_desc(skill_id: int, level: int = 1) -> str:
    header = SKILLGRP.read_text(encoding="utf-8").splitlines()[0].split("\t")
    col = {name: i for i, name in enumerate(header)}
    for line in SKILLGRP.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        cols = line.split("\t")
        if int(cols[col["skill_id"]]) != skill_id:
            continue
        if int(cols[col["skill_level"]]) != level:
            continue
        return cols[col["desc"]].strip()
    return ""


def stems_for_visual(visual_key: str) -> list[str]:
    header = PLACEMENT.read_text(encoding="utf-8").splitlines()[0].split("\t")
    col = {name: i for i, name in enumerate(header)}
    stems: list[str] = []
    needle = visual_key.strip().lower()
    for line in PLACEMENT.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        cols = line.split("\t")
        key = cols[col["visual_key"]].strip().lower()
        if key != needle:
            continue
        effect = cols[col["effect_class"]].strip() if "effect_class" in col else ""
        if effect:
            stems.append(effect.split(".")[-1].lower())
    return stems


def usk_row_skill_ids() -> dict[int, set[str]]:
    header = PLACEMENT.read_text(encoding="utf-8").splitlines()[0].split("\t")
    col = {name: i for i, name in enumerate(header)}
    by_skill: dict[int, set[str]] = {}
    for line in PLACEMENT.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        cols = line.split("\t")
        sid = int(cols[col["skill_id"]])
        key = cols[col["visual_key"]].strip().lower()
        by_skill.setdefault(sid, set()).add(key)
    return by_skill


def parse_ref_id(source: str) -> int | None:
    if not source:
        return None
    desc_m = DESC_REF.search(source)
    if desc_m:
        return int(desc_m.group(1))
    class_m = H5_CLASS.search(source)
    if class_m:
        return int(class_m.group(1))
    return None


def h5_class_of(source: str) -> str:
    m = re.search(r"l2_\d+_skill", source, re.I)
    return m.group(0).lower() if m else ""


def resolve_ref_usk(
    skill_id: int, ref_id: int, level: int, prefabs: set[str], by_skill: dict[int, set[str]]
) -> tuple[str | None, str | None, list[str]]:
    """Returns (status Ready/Missing, visual_key, effect_stems) or (None, None, []) if no path."""
    ref_desc = skillgrp_desc(ref_id, level) or skillgrp_desc(ref_id, 1)
    if ref_desc:
        stems = stems_for_visual(ref_desc)
        if stems:
            missing = [s for s in stems if s not in prefabs]
            status = "Ready" if not missing else "Missing"
            return status, ref_desc, stems

    visuals = by_skill.get(ref_id)
    if visuals and len(visuals) == 1:
        visual = next(iter(visuals))
        stems = stems_for_visual(visual)
        if stems:
            missing = [s for s in stems if s not in prefabs]
            status = "Ready" if not missing else "Missing"
            return status, visual, stems
    return None, None, []


def simulate_fallback(
    skill_id: int,
    source: str,
    level: int,
    prefabs: set[str],
    by_skill: dict[int, set[str]],
    require_ready: bool,
) -> str | None:
    ref_id = parse_ref_id(source)
    if ref_id is None or ref_id == skill_id:
        return None
    status, _vkey, _stems = resolve_ref_usk(skill_id, ref_id, level, prefabs, by_skill)
    if status is None:
        return None
    if require_ready:
        return status if status == "Ready" else None
    return status


def outcome_label(
    row: dict[str, str],
    h5_classes: set[str],
    prefabs: set[str],
    by_skill: dict[int, set[str]],
    require_ready: bool,
) -> tuple[str, str | None]:
    """Returns (high_level_outcome, fallback_status or None)."""
    sid = row["skill_id"]
    binding = row["binding"]
    source = row["source"]
    if binding != "unresolved":
        if binding == "visual":
            return ("visual_binding", row["visual_key"])
        if binding == "none":
            return ("none", None)
        return ("other_" + binding, None)

    h5_cls = h5_class_of(source)
    has_h5 = bool(h5_cls) and h5_cls in h5_classes
    fb = simulate_fallback(sid, source, 1, prefabs, by_skill, require_ready)
    if not has_h5:
        if fb == "Ready":
            return ("interlude_ref_ready", fb)
        if fb == "Missing":
            return ("interlude_ref_missing", fb)
        return ("unresolved_no_h5", None)
    # H5 present: fallback only when assets missing (not modeled here without full H5 asset scan)
    if fb == "Ready":
        return ("h5_plus_interlude_ref_ready", fb)
    if fb == "Missing" and not require_ready:
        return ("h5_plus_interlude_ref_missing", fb)
    return ("h5_primary", None)


def main() -> int:
    prefabs = load_prefabs()
    h5_classes = load_h5_classes()
    by_skill = usk_row_skill_ids()
    rows = load_table()
    gate_changes: list[str] = []
    missing_h5_interlude_ready: list[int] = []
    for row in rows:
        sid = row["skill_id"]
        before, fb_before = outcome_label(row, h5_classes, prefabs, by_skill, require_ready=False)
        after, fb_after = outcome_label(row, h5_classes, prefabs, by_skill, require_ready=True)
        if before != after or fb_before != fb_after:
            gate_changes.append(
                f"{sid}\tbefore={before}\tbefore_fb={fb_before}\tafter={after}\tafter_fb={fb_after}\tsource={row['source'][:80]}"
            )
        h5_cls = h5_class_of(row["source"])
        has_h5 = bool(h5_cls) and h5_cls in h5_classes
        if row["binding"] == "unresolved" and not has_h5:
            fb = simulate_fallback(sid, row["source"], 1, prefabs, by_skill, require_ready=True)
            if fb == "Ready":
                missing_h5_interlude_ready.append(sid)

    print(f"skill-visual-table rows: {len(rows)}")
    print(f"fallback gate changes (loose vs Ready-only): {len(gate_changes)}")
    for line in gate_changes:
        print(line)
    print(
        "missing_h5_class_interlude_ref_ready_skills: "
        + ",".join(str(s) for s in sorted(missing_h5_interlude_ready))
    )
    return 0


if __name__ == "__main__":
    sys.exit(main())