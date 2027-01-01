#!/usr/bin/env python3
"""Verify Interlude bow-arrow etcitem meshes have loadable Unity Resources prefabs (#3275)."""
from __future__ import annotations

import os
import sys

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
ETC = os.path.join(REPO, "l2-unity/Assets/StreamingAssets/Data/Meta/EtcItemgrp_interlude.txt")
PREFAB_DIR = os.path.join(REPO, "l2-unity/Assets/Resources/Data/Animations/LineageWeapons")
FBX_DIR = os.path.join(PREFAB_DIR, "Models")

ARROW_IDS = (17, 1341, 1342, 1343, 1344, 1345)
ID_COL = 1
MESH_COL = 24


def _stems() -> set[str]:
    if not os.path.isfile(ETC):
        raise SystemExit(f"missing etcitemgrp table {ETC}")
    want = set(ARROW_IDS)
    stems: set[str] = set()
    with open(ETC, encoding="utf-8") as f:
        for raw in f:
            if raw.startswith("tag\t") or not raw.strip():
                continue
            cells = raw.rstrip("\n").split("\t")
            if len(cells) <= MESH_COL:
                continue
            try:
                item_id = int(cells[ID_COL])
            except ValueError:
                continue
            if item_id not in want:
                continue
            model = cells[MESH_COL].strip()
            if not model or "." not in model:
                raise SystemExit(f"arrow itemId={item_id} has no equip mesh in etcitemgrp")
            stems.add(model.split(".", 1)[1])
    if len(stems) < 2:
        raise SystemExit("expected at least wooden + fine_steel/shining arrow mesh stems")
    return stems


def main() -> int:
  failures: list[str] = []
  for stem in sorted(_stems()):
      prefab = os.path.join(PREFAB_DIR, f"{stem}.prefab")
      fbx = os.path.join(FBX_DIR, f"{stem}.fbx")
      if not os.path.isfile(prefab):
          failures.append(f"missing prefab Resources/Data/Animations/LineageWeapons/{stem}.prefab")
      if not os.path.isfile(fbx):
          failures.append(f"missing model FBX LineageWeapons/Models/{stem}.fbx")
  if failures:
      print("check-interlude-arrow-assets: FAIL", file=sys.stderr)
      for msg in failures:
          print(" ", msg, file=sys.stderr)
      return 1
  print(f"check-interlude-arrow-assets: OK {len(_stems())} arrow mesh stem(s)")
  return 0


if __name__ == "__main__":
    raise SystemExit(main())