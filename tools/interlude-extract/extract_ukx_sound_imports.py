#!/usr/bin/env python3
"""Lossless UKX AnimNotify_Sound import bindings → official-ukx-sound-imports.tsv."""
from __future__ import annotations

import gzip
import json
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
ANIMS = REPO / "l2-unity/docs/interlude-ref/world/anims"
OUT = (
    REPO
    / "l2-unity/Assets/StreamingAssets/Data/Meta/Sounds/official-ukx-sound-imports.tsv"
)


def main() -> int:
    if not ANIMS.is_dir():
        print(f"missing anim catalog: {ANIMS}", file=sys.stderr)
        return 1

    rows: list[tuple[str, str, str, str, str]] = []
    for path in sorted(ANIMS.glob("*.ukx.json.gz")):
        ukx_package = path.name.replace(".ukx.json.gz", "")
        with gzip.open(path, "rt", encoding="utf-8") as fh:
            doc = json.load(fh)
        for notify in doc.get("notifies", []):
            if notify.get("class") != "AnimNotify_Sound":
                continue
            sound = notify.get("sound") or notify.get("Sound")
            if not sound:
                continue
            stem = sound.split(".")[-1] if "." in sound else sound
            wave_package = ""
            wave_group = ""
            if "." in sound:
                parts = sound.split(".")
                if len(parts) >= 2:
                    wave_package = parts[0]
                    if len(parts) >= 3:
                        wave_group = parts[1]
            notify_name = notify.get("name") or notify.get("notify_name") or ""
            if not notify_name or not stem:
                continue
            rows.append((ukx_package, notify_name, stem, wave_package, wave_group))

    rows.sort()
    OUT.parent.mkdir(parents=True, exist_ok=True)
    with OUT.open("w", encoding="utf-8") as out:
        out.write("ukx_package\tnotify_name\tsound_stem\twave_package\twave_group\n")
        for row in rows:
            out.write("\t".join(row) + "\n")
    print(f"wrote {len(rows)} rows → {OUT}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())