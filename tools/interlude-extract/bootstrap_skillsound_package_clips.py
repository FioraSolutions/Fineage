#!/usr/bin/env python3
"""Stage flat SkillSound/*.ogg into package subfolders when catalog wave_bytes match.

Interlude reuses wave names across skillsound*.uax with different payloads. Flat imports
often came from the wrong package (e.g. skillsound.uax aqua_swirl_* aliases ice_bolt).
This script copies flat clips into Data/Sounds/SkillSound/<package>/ when fingerprinting
wave_bytes/ogg_size margin implicates that package among colliding catalog rows.

Does not invent audio. Names where skillsound4 loses the margin (e.g. aqua_swirl_*) need
ExtractUaxWaves + import_official_skill_waves.py.
"""
from __future__ import annotations

import csv
import shutil
import sys
from collections import defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
_EXTRACT = Path(__file__).resolve().parent
if str(_EXTRACT) not in sys.path:
    sys.path.insert(0, str(_EXTRACT))
from skill_sound_meta import ensure_folder_meta, write_audio_meta  # noqa: E402
CATALOG = ROOT / "l2-unity" / "docs" / "interlude-ref" / "sounds" / "sound-catalog.tsv"
FLAT = ROOT / "l2-unity" / "Assets" / "Resources" / "Data" / "Sounds" / "SkillSound"

def is_skill_package(package: str) -> bool:
    low = (package or "").lower()
    return low.startswith("skillsound") or (package or "").startswith("SkillSound")


def load_catalog() -> tuple[set[str], list[dict]]:
    by_name: dict[str, set[str]] = defaultdict(set)
    rows: list[dict] = []
    with CATALOG.open(encoding="utf-8", newline="") as f:
        for rec in csv.DictReader(f, delimiter="\t"):
            if not is_skill_package(rec["package"]):
                continue
            rows.append(rec)
            by_name[rec["name"]].add(rec["wave_bytes"])
    colliding = {n for n, waves in by_name.items() if len(waves) > 1}
    return colliding, rows


def margin_winner(name: str, ogg_size: int, recs: list[dict]) -> tuple[str | None, float]:
    hits = [r for r in recs if r["name"] == name]
    if ogg_size <= 0 or not hits:
        return None, 0.0
    if len(hits) == 1:
        return hits[0]["package"], 1.0
    ratios = {r["package"]: int(r["wave_bytes"]) / ogg_size for r in hits}

    def margin(pkg: str) -> float:
        r = ratios[pkg]
        return min(abs(r - v) for k, v in ratios.items() if k != pkg)

    margins = {pkg: margin(pkg) for pkg in ratios}
    max_m = max(margins.values())
    winners = [p for p, m in margins.items() if abs(m - max_m) < 1e-6]
    if len(winners) != 1:
        return None, max_m
    return winners[0], max_m


def main() -> int:
    only_packages = {p.lower() for p in sys.argv[1:]} if len(sys.argv) > 1 else None
    colliding, all_recs = load_catalog()
    copied = 0
    ambiguous: list[str] = []
    need_extract: list[tuple[str, str]] = []

    for name in sorted(colliding):
        flat = FLAT / f"{name}.ogg"
        if not flat.is_file():
            continue
        ogg_size = flat.stat().st_size
        winner, margin = margin_winner(name, ogg_size, all_recs)
        if winner is None:
            ambiguous.append(f"{name} (margin={margin:.3f})")
            continue

        winner_low = winner.lower()
        if only_packages and winner_low not in only_packages:
            if only_packages == {"skillsound4"}:
                need_extract.append(("skillsound4", name))
            continue

        dest_dir = FLAT / winner_low
        dest = dest_dir / f"{name}.ogg"
        if dest.is_file():
            continue
        ensure_folder_meta(dest_dir)
        shutil.copy2(flat, dest)
        write_audio_meta(dest)
        copied += 1

    if only_packages == {"skillsound4"}:
        for name in sorted(colliding):
            flat = FLAT / f"{name}.ogg"
            if not flat.is_file():
                continue
            dest = FLAT / "skillsound4" / f"{name}.ogg"
            if dest.is_file():
                continue
            winner, _ = margin_winner(name, flat.stat().st_size, all_recs)
            if winner is None or winner.lower() != "skillsound4":
                need_extract.append(("skillsound4", name))

    for pkg, name in sorted(set(need_extract)):
        print(f"NEED_EXTRACT {pkg} {name}", file=sys.stderr)
    print(f"copied={copied} ambiguous={len(ambiguous)} need_extract={len(set(need_extract))}")
    for line in ambiguous:
        print(f"ambiguous {line}", file=sys.stderr)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())