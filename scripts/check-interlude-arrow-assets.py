#!/usr/bin/env python3
"""Verify Interlude bow-arrow etcitem meshes have loadable Unity Resources prefabs (#3275)."""
from __future__ import annotations

import hashlib
import os
import sys

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
ETC = os.path.join(REPO, "l2-unity/Assets/StreamingAssets/Data/Meta/EtcItemgrp_interlude.txt")
PREFAB_DIR = os.path.join(REPO, "l2-unity/Assets/Resources/Data/Animations/LineageWeapons")
FBX_DIR = os.path.join(PREFAB_DIR, "Models")
TEX_DIR = os.path.join(REPO, "l2-unity/Assets/Resources/Data/SysTextures/LineageWeaponsTex")
MAT_DIR = os.path.join(TEX_DIR, "Materials")

ARROW_IDS = (17, 1341, 1342, 1343, 1344, 1345)
ID_COL = 1
MESH_COL = 24
TEX_COL = 26

# Retail LineageWeapons.ukx: wooden/shining share serial_size 13595; fine_steel is 18759.
WOODEN_MESH = "wooden_arrow_m00_et"
SHINING_MESH = "shining_arrow_m00_et"
FINE_STEEL_MESH = "fine_steel_arrow_m00_et"

EQUIP_TEX_STEMS = (
    "wooden_arrow_t00_et",
    "bone_arrow_t00_et",
    "fine_steel_arrow_t00_et",
    "silver_arrow_t00_et",
    "mithril_arrow_t00_et",
    "shining_arrow_t00_et",
)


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


def _tex_stems() -> set[str]:
    if not os.path.isfile(ETC):
        raise SystemExit(f"missing etcitemgrp table {ETC}")
    want = set(ARROW_IDS)
    stems: set[str] = set()
    with open(ETC, encoding="utf-8") as f:
        for raw in f:
            if raw.startswith("tag\t") or not raw.strip():
                continue
            cells = raw.rstrip("\n").split("\t")
            if len(cells) <= TEX_COL:
                continue
            try:
                item_id = int(cells[ID_COL])
            except ValueError:
                continue
            if item_id not in want:
                continue
            tex = cells[TEX_COL].strip()
            if not tex or "." not in tex:
                raise SystemExit(f"arrow itemId={item_id} has no equip texture in etcitemgrp")
            stems.add(tex.split(".", 1)[1])
    return stems


def _sha256(path: str) -> str:
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def _check_mesh_topology() -> list[str]:
    failures: list[str] = []
    paths = {
        WOODEN_MESH: os.path.join(FBX_DIR, f"{WOODEN_MESH}.fbx"),
        SHINING_MESH: os.path.join(FBX_DIR, f"{SHINING_MESH}.fbx"),
        FINE_STEEL_MESH: os.path.join(FBX_DIR, f"{FINE_STEEL_MESH}.fbx"),
    }
    for stem, path in paths.items():
        if not os.path.isfile(path):
            failures.append(f"missing model FBX LineageWeapons/Models/{stem}.fbx")
            return failures
    wooden = _sha256(paths[WOODEN_MESH])
    shining = _sha256(paths[SHINING_MESH])
    fine = _sha256(paths[FINE_STEEL_MESH])
    if wooden == fine:
        failures.append(
            f"{FINE_STEEL_MESH}.fbx must differ from {WOODEN_MESH}.fbx (retail UKX serial_size 18759 vs 13595)"
        )
    if wooden != shining:
        failures.append(
            f"{WOODEN_MESH}.fbx and {SHINING_MESH}.fbx should match (retail UKX same serial_size / identical PSK)"
        )
    return failures


def main() -> int:
  failures: list[str] = []
  failures.extend(_check_mesh_topology())
  for stem in sorted(_tex_stems()):
      png = os.path.join(TEX_DIR, f"{stem}.png")
      mat = os.path.join(MAT_DIR, f"{stem}.mat")
      if not os.path.isfile(png):
          failures.append(f"missing texture LineageWeaponsTex/{stem}.png")
      if not os.path.isfile(mat):
          failures.append(f"missing material LineageWeaponsTex/Materials/{stem}.mat")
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