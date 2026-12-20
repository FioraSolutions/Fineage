#!/usr/bin/env python3
"""Regenerate official-music-bank-events.tsv from FMOD Music events + Music.bank verification.

Rows are only written for tracks that resolve to a confirmed Music.bank event stem
(no invented events). Run after importing music and rebuilding Music.bank in FMOD Studio.
"""
from __future__ import annotations

import argparse
import csv
import shutil
import sys
from pathlib import Path

from music_bank_util import (
    BANK_EVENTS_TSV,
    MUSIC_BANK,
    bank_has_name,
    conventional_event_path,
    fmod_ogg_stem_categories,
    iter_fmod_music_events,
    music_volume_track_names,
    musicinfo_unique_tracks,
)

DOCS_TSV = (
    Path(__file__).resolve().parents[2]
    / "l2-unity"
    / "docs"
    / "interlude-ref"
    / "sounds"
    / "official-music-bank-events.tsv"
)


def _index_fmod_events() -> dict[str, str]:
    """Lowercase event leaf name -> full event path."""
    by_leaf: dict[str, str] = {}
    for path, leaf in iter_fmod_music_events():
        by_leaf[leaf.lower()] = path
    return by_leaf


def resolve_track(track: str, by_leaf: dict[str, str], bank: bytes) -> str | None:
    stem = track.strip()
    if not stem:
        return None
    low = stem.lower()

    if low in by_leaf and bank_has_name(bank, stem):
        return by_leaf[low]

    if bank_has_name(bank, stem):
        path = conventional_event_path(stem)
        leaf = path.rsplit("/", 1)[-1]
        if low in by_leaf and by_leaf[low] == path:
            return path
        # Bank contains the stem; conventional path is the Fineage contract until FMOD metadata catches up.
        if leaf == low:
            return path
    return None


def build_rows() -> tuple[list[dict[str, str]], list[str]]:
    if not MUSIC_BANK.is_file():
        raise SystemExit(f"Missing Music.bank at {MUSIC_BANK}")

    bank = MUSIC_BANK.read_bytes()
    by_leaf = _index_fmod_events()
    rows: list[dict[str, str]] = []
    seen_paths: set[tuple[str, str]] = set()

    def add(track: str, event_path: str) -> None:
        key = (track, event_path)
        if key in seen_paths:
            return
        seen_paths.add(key)
        rows.append({"track": track, "event_path": event_path})

    for track in sorted(musicinfo_unique_tracks()):
        event_path = resolve_track(track, by_leaf, bank)
        if not event_path:
            continue
        add(track, event_path)
        if track.lower() != track:
            add(track.lower(), event_path)

    missing_vol = [
        t
        for t in sorted(music_volume_track_names())
        if resolve_track(t, by_leaf, bank) is None
    ]
    rows.sort(key=lambda r: (r["event_path"], r["track"]))
    return rows, missing_vol


def write_tsv(path: Path, rows: list[dict[str, str]]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("w", encoding="utf-8", newline="") as f:
        w = csv.DictWriter(f, fieldnames=["track", "event_path"], delimiter="\t", lineterminator="\n")
        w.writeheader()
        for row in rows:
            w.writerow(row)


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--write", action="store_true", help="Write StreamingAssets + interlude-ref TSV")
    parser.add_argument("--check", action="store_true", help="Fail if committed TSV is stale")
    parser.add_argument("--audit", action="store_true", help="Print MusicVolume gaps; exit 2 if any missing")
    args = parser.parse_args()
    modes = sum([args.write, args.check, args.audit])
    if modes != 1:
        parser.error("Specify exactly one of --write, --check, or --audit")

    rows, missing_vol = build_rows()
    print(f"resolved tracks={len(rows)} music_volume_missing={len(missing_vol)}", file=sys.stderr)
    if missing_vol:
        preview = ", ".join(missing_vol[:20])
        suffix = "…" if len(missing_vol) > 20 else ""
        print(f"music_volume tracks without Music.bank event: {preview}{suffix}", file=sys.stderr)

    if args.audit:
        return 2 if missing_vol else 0

    if args.write:
        write_tsv(BANK_EVENTS_TSV, rows)
        write_tsv(DOCS_TSV, rows)
        print(f"wrote {BANK_EVENTS_TSV} ({len(rows)} rows)")
        return 0

    if not BANK_EVENTS_TSV.is_file():
        print(f"Missing {BANK_EVENTS_TSV}", file=sys.stderr)
        return 1
    tmp = BANK_EVENTS_TSV.with_suffix(".tsv.tmpcheck")
    write_tsv(tmp, rows)
    if BANK_EVENTS_TSV.read_text(encoding="utf-8") != tmp.read_text(encoding="utf-8"):
        print("official-music-bank-events.tsv is stale; run build_official_music_bank_events.py --write", file=sys.stderr)
        tmp.unlink(missing_ok=True)
        return 1
    tmp.unlink(missing_ok=True)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())