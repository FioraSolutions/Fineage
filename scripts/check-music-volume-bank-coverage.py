#!/usr/bin/env python3
"""CI guard: MusicVolume tracks vs Music.bank + shrink-only missing-track baseline.

- ``build_official_music_bank_events.py --check`` keeps official-music-bank-events.tsv in sync.
- ``scripts/music-volume-bank-missing-baseline.txt`` lists MusicVolume-referenced tracks not yet in
  Music.bank (shrink-only until Mac imports retail OGG + FMOD rebuild land).
"""
from __future__ import annotations

import argparse
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
BUILD = ROOT / "tools" / "interlude-extract" / "build_official_music_bank_events.py"
DEFAULT_BASELINE = ROOT / "scripts" / "music-volume-bank-missing-baseline.txt"

sys.path.insert(0, str(ROOT / "tools" / "interlude-extract"))
from build_official_music_bank_events import build_rows  # noqa: E402


def load_baseline(path: Path) -> set[str]:
    if not path.is_file():
        raise FileNotFoundError(f"baseline missing: {path}")
    lines = set()
    for raw in path.read_text(encoding="utf-8").splitlines():
        line = raw.strip()
        if line and not line.startswith("#"):
            lines.add(line)
    return lines


def check_baseline(baseline: set[str], current: set[str]) -> list[str]:
    errors: list[str] = []
    for track in sorted(current - baseline):
        errors.append(
            f"new MusicVolume track missing from Music.bank and not in shrink-only baseline: {track}"
        )
    for track in sorted(baseline - current):
        errors.append(
            f"baseline lists {track} but Music.bank now covers it — remove its line from "
            f"{DEFAULT_BASELINE.relative_to(ROOT)}"
        )
    return errors


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument(
        "--baseline",
        type=Path,
        default=DEFAULT_BASELINE,
        help="shrink-only backlog of MusicVolume tracks not yet in Music.bank",
    )
    parser.add_argument(
        "--print-missing",
        action="store_true",
        help="print current missing track names (stdout, one per line)",
    )
    parser.add_argument(
        "--skip-tsv-check",
        action="store_true",
        help="only run baseline comparison (for unit tests)",
    )
    args = parser.parse_args()

    _, missing_vol = build_rows()
    current = set(missing_vol)

    if args.print_missing:
        for track in sorted(current):
            print(track)
        return 0

    if not args.skip_tsv_check:
        if not BUILD.is_file():
            print(f"Missing {BUILD}", file=sys.stderr)
            return 1
        proc = subprocess.run([sys.executable, str(BUILD), "--check"], cwd=ROOT)
        if proc.returncode != 0:
            return proc.returncode

    baseline = load_baseline(args.baseline)
    errors = check_baseline(baseline, current)
    if errors:
        for err in errors:
            print(err, file=sys.stderr)
        return 1

    print(
        f"check-music-volume-bank-coverage: ok "
        f"({len(baseline)} tracks still pending Music.bank, baseline matches)",
        file=sys.stderr,
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())