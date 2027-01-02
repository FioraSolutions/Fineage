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


def list_model_fbx() -> tuple[list[str], list[str]]:
    rel = str(MODELS.relative_to(REPO)) + "/"
    out = subprocess.check_output(
        ["git", "ls-tree", "--name-only", "HEAD", rel],
        cwd=REPO,
        text=True,
    )
    matched: list[str] = []
    skipped: list[str] = []
    for line in out.splitlines():
        if not line.endswith(".fbx"):
            continue
        name = Path(line).name[:-4]
        if RACE_PREFIX.match(name) and ACCESSORY_SUFFIX.search(name):
            matched.append(name)
        else:
            skipped.append(Path(line).name)
    return sorted(set(matched)), skipped


def load_metadata_keys() -> set[str]:
    payload = json.loads(META_JSON.read_text(encoding="utf-8"))
    return {p["mesh"].lower() for p in payload.get("parts", []) if p.get("mesh")}


def main() -> int:
    if not META_JSON.is_file():
        print(f"missing metadata: {META_JSON}", file=sys.stderr)
        return 1
    if not MODELS.is_dir():
        print(f"missing models dir: {MODELS}", file=sys.stderr)
        return 1

    stems, skipped = list_model_fbx()
    if not stems:
        print(f"no LineageAccessory *_a .fbx files found under {MODELS}", file=sys.stderr)
        if skipped:
            print("fbx files that did not match race prefix + _m###_a suffix:", file=sys.stderr)
            for name in skipped:
                print(f"  {name}", file=sys.stderr)
        return 1

    keys = load_metadata_keys()
    missing = [s for s in stems if s.lower() not in keys]
    if missing:
        print("part_rig_metadata.json missing LineageAccessory entries:", file=sys.stderr)
        for m in missing[:20]:
            print(f"  {m}", file=sys.stderr)
        if len(missing) > 20:
            print(f"  ... and {len(missing) - 20} more", file=sys.stderr)
        return 1
    print(f"ok: {len(stems)} LineageAccessory *_a meshes covered in part_rig_metadata.json")
    return 0


if __name__ == "__main__":
    sys.exit(main())