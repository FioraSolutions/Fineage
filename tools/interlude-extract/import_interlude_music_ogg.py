#!/usr/bin/env python3
"""Copy official Interlude music/*.ogg into l2-unity-fmod/Assets/Music.

Expects the retail client's flat music folder (music/t14_f.ogg, …). L2SD headers are
patched to OggS. Does not rebuild Music.bank — run FMOD Studio after import.
"""
from __future__ import annotations

import argparse
import mmap
import shutil
import sys
from pathlib import Path

from music_bank_util import FMOD_MUSIC_ASSETS, guess_ogg_category, musicinfo_unique_tracks, ROOT

DEFAULT_CLIENT = Path("/Users/nikitarakitin/Downloads/L2_Interlude_Client/Lineage II")


def decrypt_l2sd_ogg(path: Path) -> None:
    with path.open("r+b") as f:
        mm = mmap.mmap(f.fileno(), 0)
        try:
            if mm[:4] == b"L2SD":
                mm[:4] = b"OggS"
        finally:
            mm.close()


def import_track(client_music: Path, track: str, *, dry_run: bool) -> bool:
    stem = track.strip()
    if not stem:
        return False
    src = client_music / f"{stem.lower()}.ogg"
    if not src.is_file():
        return False
    category = guess_ogg_category(stem)
    dest_dir = FMOD_MUSIC_ASSETS / category
    dest = dest_dir / f"{stem.lower()}.ogg"
    if dest.is_file() and dest.stat().st_size == src.stat().st_size:
        return True
    if dry_run:
        print(f"would copy {src} -> {dest}")
        return True
    dest_dir.mkdir(parents=True, exist_ok=True)
    shutil.copy2(src, dest)
    decrypt_l2sd_ogg(dest)
    return True


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument(
        "--client-root",
        type=Path,
        default=Path(environ_client_root()),
        help="Lineage II folder containing music/",
    )
    parser.add_argument("--dry-run", action="store_true")
    parser.add_argument("--tracks", nargs="*", help="Import only these musicinfo track names")
    args = parser.parse_args()

    music_dir = args.client_root / "music"
    if not music_dir.is_dir():
        print(
            f"Missing retail music folder: {music_dir}\n"
            "Copy the full Interlude client's Lineage II/music/ tree (flat .ogg files) and retry.",
            file=sys.stderr,
        )
        return 1

    tracks = args.tracks if args.tracks else sorted(musicinfo_unique_tracks())
    missing: list[str] = []
    copied = 0
    for t in tracks:
        if import_track(music_dir, t, dry_run=args.dry_run):
            copied += 1
        else:
            missing.append(t)

    print(f"imported_or_present={copied} missing_client_ogg={len(missing)}", file=sys.stderr)
    if missing:
        preview = ", ".join(missing[:24])
        suffix = "…" if len(missing) > 24 else ""
        print(f"missing in client music/: {preview}{suffix}", file=sys.stderr)
        return 2
    return 0


def environ_client_root() -> str:
    import os

    for key in ("FINEAGE_L2_CLIENT", "L2_INTERLUDE_CLIENT"):
        val = os.environ.get(key)
        if val:
            return val
    if DEFAULT_CLIENT.is_dir():
        return str(DEFAULT_CLIENT)
    return str(DEFAULT_CLIENT)


if __name__ == "__main__":
    raise SystemExit(main())