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
SOUNDS_RES = ROOT / "l2-unity" / "Assets" / "Resources" / "Data" / "Sounds"
STREAM = ROOT / "l2-unity" / "Assets" / "StreamingAssets" / "Data" / "Meta" / "Sounds" / "official-waves.tsv"
DOCS = ROOT / "l2-unity" / "docs" / "interlude-ref" / "sounds" / "official-waves.tsv"

# Official skillsoundgrp tokens that typo the uax wave name; map to the catalog stem only.
DAT_SKILL_SOUND_ALIASES: list[tuple[str, str, str, str]] = [
    ("skillsound4", "fiend_archer", "doublewind_explotion", "doublewind_explosion"),
    ("skillsound2", "antaras", "antaras_creak", "antaras_crack"),
]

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


def resource_file_exists(resources_path: str) -> bool:
    if not resources_path.startswith("Data/Sounds/"):
        return False
    rel = resources_path[len("Data/Sounds/") :]
    base = SOUNDS_RES / rel
    if base.is_file():
        return True
    for ext in (".wav", ".ogg"):
        if base.with_suffix(ext).is_file():
            return True
    return False


def alias_skill_rows(skill_table: list[dict]) -> list[dict]:
    by_pkg_name = {(r["package"].lower(), r["name"].lower()): r for r in skill_table}
    extras: list[dict] = []
    for package, group, alias, canonical in DAT_SKILL_SOUND_ALIASES:
        key = (package.lower(), canonical.lower())
        canonical_row = by_pkg_name.get(key)
        if canonical_row is None:
            print(
                f"alias missing canonical package={package} name={canonical} (for {alias})",
                file=sys.stderr,
            )
            continue
        path = canonical_row["resources_path"]
        if not resource_file_exists(path):
            print(f"alias skip missing asset path={path} alias={alias}", file=sys.stderr)
            continue
        extras.append(
            {
                "package": package,
                "group": group,
                "name": alias,
                "resources_path": path,
            }
        )
    return extras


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
    skipped_missing = 0
    for rec in rows:
        if not is_skill_package(rec["package"]):
            continue
        name = rec["name"]
        group = rec.get("group") or ""
        package = rec["package"]
        path = resources_path_for(package, group, name, name in colliding)
        if not resource_file_exists(path):
            skipped_missing += 1
            print(
                f"skip skill row missing asset package={package} name={name} path={path}",
                file=sys.stderr,
            )
            continue
        skill_table.append(
            {
                "package": package,
                "group": group,
                "name": name,
                "resources_path": path,
            }
        )
    skill_table.extend(alias_skill_rows(skill_table))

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
        f"skill_rows={len(skill_table)} skipped_missing_assets={skipped_missing} "
        f"colliding_names={len(colliding)} total_official_waves={len(merged)}"
    )
    # Aqua Swirl / Ice Bolt alias check (Interlude C6 skillsound.uax).
    for name in ("aqua_swirl_cast", "aqua_swirl_shot"):
        if name in colliding:
            pairs = [(r["package"], r["wave_bytes"]) for r in by_name[name]]
            print(f"collision {name}: {pairs}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())