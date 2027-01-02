#!/usr/bin/env python3
"""CI guard: every shipped MusicVolume nMusicID must exist in musicinfo-tracks.tsv."""
from __future__ import annotations

import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools" / "interlude-extract"))

from music_bank_util import MUSICINFO_TSV, MUSIC_VOLUMES_GZ, music_volume_music_ids, musicinfo_ids  # noqa: E402


def main() -> int:
    if not MUSIC_VOLUMES_GZ.is_file():
        print(f"Missing {MUSIC_VOLUMES_GZ}", file=sys.stderr)
        return 1
    if not MUSICINFO_TSV.is_file():
        print(f"Missing {MUSICINFO_TSV}", file=sys.stderr)
        return 1

    volume_ids = music_volume_music_ids()
    info_ids = musicinfo_ids()
    missing = sorted(volume_ids - info_ids)
    if missing:
        preview = ", ".join(str(i) for i in missing[:24])
        suffix = "…" if len(missing) > 24 else ""
        print(
            "check-music-volume-musicinfo: MusicVolume nMusicID(s) missing from musicinfo-tracks.tsv: "
            f"{preview}{suffix}",
            file=sys.stderr,
        )
        return 1
    print(
        f"check-music-volume-musicinfo: ok ({len(volume_ids)} distinct nMusicID values in official volumes)",
        file=sys.stderr,
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())