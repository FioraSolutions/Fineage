#!/usr/bin/env python3
"""Merge skillsound* catalog rows into official-waves.tsv with package-aware paths.

Interlude reuses the same wave bytes under different group names in older SkillSound
packages (e.g. skillsound.uax aqua_swirl_* == ice_bolt_*). skillsoundgrp tokens name the
authoritative package (SkillSound4.aqua_swirl_cast). Fineage stores colliding names under
Data/Sounds/SkillSound/<package>/<name>; unique names stay flat under SkillSound/.

Does not copy audio. Run import_official_skill_waves.py after ExtractUaxWaves.
"""
from __future__ import annotations

import csv
import shutil
import sys
from collections import defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CATALOG = ROOT / "l2-unity" / "docs" / "interlude-ref" / "sounds" / "sound-catalog.tsv"
STREAM = ROOT / "l2-unity" / "Assets" / "StreamingAssets" / "Data" / "Meta" / "Sounds" / "official-waves.tsv"
DOCS = ROOT / "l2-unity" / "docs" / "interlude-ref" / "sounds" / "official-waves.tsv"

SKILL_PREFIXES = ("skillsound", "SkillSound")


def is_skill_package(package: str) -> bool:
    if not package:
        return False
    low = package.lower()
    if low.startswith("skillsound"):
        return True
    if package.startswith("SkillSound"):
        return True
    return False


def resources_path_for(package: str, group: str, name: str, colliding: bool) -> str:
    stem = name
    if colliding:
        pkg_seg = package.lower()
        rel = Path("SkillSound") / pkg_seg / stem
    else:
        rel = Path("SkillSound") / stem
    return "Data/Sounds/" + rel.as_posix()


def main() -> int:
    if not CATALOG.is_file():
        print(f"missing catalog: {CATALOG}", file=sys.stderr)
        return 1

    rows: list[dict] = []
    with CATALOG.open(encoding="utf-8", newline="") as f:
        reader = csv.DictReader(f, delimiter="\t")
        for rec in reader:
            rows.append(rec)

    # Names that appear in more than one skillsound package with different wave_bytes.
    by_name: dict[str, list[dict]] = defaultdict(list)
    for rec in rows:
        if not is_skill_package(rec["package"]):
            continue
        by_name[rec["name"]].append(rec)

    colliding: set[str] = set()
    for name, recs in by_name.items():
        if len(recs) < 2:
            continue
        bytes_set = {r["wave_bytes"] for r in recs}
        if len(bytes_set) > 1:
            colliding.add(name)

    skill_table: list[dict] = []
    for rec in rows:
        if not is_skill_package(rec["package"]):
            continue
        name = rec["name"]
        group = rec.get("group") or ""
        package = rec["package"]
        skill_table.append(
            {
                "package": package,
                "group": group,
                "name": name,
                "resources_path": resources_path_for(package, group, name, name in colliding),
            }
        )

    if not STREAM.is_file():
        print(f"missing existing official-waves: {STREAM}", file=sys.stderr)
        return 1

    existing: list[dict] = []
    with STREAM.open(encoding="utf-8", newline="") as f:
        reader = csv.DictReader(f, delimiter="\t")
        fieldnames = reader.fieldnames
        for rec in reader:
            if is_skill_package(rec.get("package", "")):
                continue
            existing.append(rec)

    merged = existing + skill_table
    merged.sort(key=lambda r: (r["package"].lower(), (r.get("group") or "").lower(), r["name"].lower()))

    for path in (STREAM, DOCS):
        path.parent.mkdir(parents=True, exist_ok=True)
        with path.open("w", encoding="utf-8", newline="") as f:
            w = csv.DictWriter(
                f,
                fieldnames=["package", "group", "name", "resources_path"],
                delimiter="\t",
                lineterminator="\n",
            )
            w.writeheader()
            for row in merged:
                w.writerow(row)

    print(
        f"skill_rows={len(skill_table)} colliding_names={len(colliding)} "
        f"total_official_waves={len(merged)}"
    )
    # Aqua Swirl / Ice Bolt alias check (Interlude C6 skillsound.uax).
    for name in ("aqua_swirl_cast", "aqua_swirl_shot"):
        if name in colliding:
            pairs = [(r["package"], r["wave_bytes"]) for r in by_name[name]]
            print(f"collision {name}: {pairs}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())