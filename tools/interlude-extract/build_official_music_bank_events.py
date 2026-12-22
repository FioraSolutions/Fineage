#!/usr/bin/env python3
"""Regenerate official-music-bank-events.tsv from FMOD Music events + compiled bank GUID verification.

Rows are only written for tracks that resolve to a real FMOD Music-bank event whose GUID is
confirmed present in both Master.strings.bank and Music.bank (never invented conventional paths).
"""
from __future__ import annotations

import argparse
import csv
import sys
from pathlib import Path

from music_bank_util import (
    BANK_EVENTS_TSV,
    MASTER_STRINGS_BANK,
    MUSIC_BANK,
    bank_has_guid,
    iter_fmod_music_event_specs,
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


def _index_verified_fmod_events(
    music_bank: bytes,
    strings_bank: bytes,
) -> tuple[dict[str, str], dict[str, str]]:
    """Return (by_leaf, by_audio_stem) for real Music-bank events verified in both banks."""
    by_leaf: dict[str, str] = {}
    by_audio_stem: dict[str, str] = {}
    for event_path, leaf, guid, stems in iter_fmod_music_event_specs():
        if not bank_has_guid(music_bank, guid) or not bank_has_guid(strings_bank, guid):
            continue
        by_leaf.setdefault(leaf.lower(), event_path)
        for stem in stems:
            by_audio_stem.setdefault(stem.lower(), event_path)
    return by_leaf, by_audio_stem


def resolve_track(
    track: str,
    by_leaf: dict[str, str],
    by_audio_stem: dict[str, str],
) -> str | None:
    stem = track.strip()
    if not stem:
        return None
    low = stem.lower()
    if low in by_leaf:
        return by_leaf[low]
    if low in by_audio_stem:
        return by_audio_stem[low]
    return None


def build_rows() -> tuple[list[dict[str, str]], list[str]]:
    if not MUSIC_BANK.is_file():
        raise SystemExit(f"Missing Music.bank at {MUSIC_BANK}")
    if not MASTER_STRINGS_BANK.is_file():
        raise SystemExit(f"Missing Master.strings.bank at {MASTER_STRINGS_BANK}")

    music_bank = MUSIC_BANK.read_bytes()
    strings_bank = MASTER_STRINGS_BANK.read_bytes()
    by_leaf, by_audio_stem = _index_verified_fmod_events(music_bank, strings_bank)
    rows: list[dict[str, str]] = []
    seen_paths: set[tuple[str, str]] = set()

    def add(track: str, event_path: str) -> None:
        key = (track, event_path)
        if key in seen_paths:
            return
        seen_paths.add(key)
        rows.append({"track": track, "event_path": event_path})

    for track in sorted(musicinfo_unique_tracks()):
        event_path = resolve_track(track, by_leaf, by_audio_stem)
        if not event_path:
            continue
        add(track, event_path)
        if track.lower() != track:
            add(track.lower(), event_path)

    missing_vol = [
        t
        for t in sorted(music_volume_track_names())
        if resolve_track(t, by_leaf, by_audio_stem) is None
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
    expected = tmp.read_text(encoding="utf-8")
    tmp.unlink(missing_ok=True)
    if BANK_EVENTS_TSV.read_text(encoding="utf-8") != expected:
        print("official-music-bank-events.tsv is stale; run build_official_music_bank_events.py --write", file=sys.stderr)
        return 1
    if DOCS_TSV.is_file() and DOCS_TSV.read_text(encoding="utf-8") != expected:
        print("docs official-music-bank-events.tsv is stale; run build_official_music_bank_events.py --write", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
