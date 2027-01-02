#!/usr/bin/env python3
"""Guard: every committed LineageAccessory *_a FBX stem has a part_rig_metadata.json entry."""
from __future__ import annotations

import json
import re
import subprocess
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
MODELS = REPO / "l2-unity/Assets/Resources/Data/Animations/LineageAccessory/Models"
META_JSON = REPO / "l2-unity/Assets/Resources/Data/Animations/part_rig_metadata.json"
RACE_PREFIX = re.compile(r"^([MF][A-Za-z]+)_", re.I)
ACCESSORY_SUFFIX = re.compile(r"_m\d{3}_a$", re.I)


def accessory_stems() -> list[str]:
    out = subprocess.check_output(
        ["git", "ls-tree", "--name-only", "HEAD", str(MODELS.relative_to(REPO)) + "/"],
        cwd=REPO,
        text=True,
    )
    stems: list[str] = []
    for line in out.splitlines():
        if not line.endswith(".fbx"):
            continue
        name = Path(line).name[:-4]
        if RACE_PREFIX.match(name) and ACCESSORY_SUFFIX.search(name):
            stems.append(name)
    return sorted(set(stems))


def load_metadata_keys() -> set[str]:
    payload = json.loads(META_JSON.read_text(encoding="utf-8"))
    return {p["mesh"].lower() for p in payload.get("parts", []) if p.get("mesh")}


def main() -> int:
    if not META_JSON.is_file():
        print(f"missing metadata: {META_JSON}", file=sys.stderr)
        return 1
    keys = load_metadata_keys()
    missing = [s for s in accessory_stems() if s.lower() not in keys]
    if missing:
        print("part_rig_metadata.json missing LineageAccessory entries:", file=sys.stderr)
        for m in missing[:20]:
            print(f"  {m}", file=sys.stderr)
        if len(missing) > 20:
            print(f"  ... and {len(missing) - 20} more", file=sys.stderr)
        return 1
    print(f"ok: {len(accessory_stems())} LineageAccessory *_a meshes covered in part_rig_metadata.json")
    return 0


if __name__ == "__main__":
    sys.exit(main())