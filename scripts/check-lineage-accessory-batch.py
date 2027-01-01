#!/usr/bin/env python3
"""Guard: batch-1 LineageAccessory assets from Docs/manifests/lineage-accessory-import-batch-2705.txt exist."""
from __future__ import annotations

import importlib.util
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
MANIFEST = ROOT / "Docs/manifests/lineage-accessory-import-batch-2705.txt"
ARMORGRP = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/Armorgrp_interlude.txt"
PREFAB_ROOT = ROOT / "l2-unity/Assets/Resources/Data/Animations/LineageAccessory"
MAT_ROOT = ROOT / "l2-unity/Assets/Resources/Data/SysTextures/LineageAccessoryTex/Materials"


def load_importer():
    spec = importlib.util.spec_from_file_location(
        "import_lineage_accessory", ROOT / "tools/interlude/import_lineage_accessory.py"
    )
    mod = importlib.util.module_from_spec(spec)
    sys.modules["import_lineage_accessory"] = mod
    spec.loader.exec_module(mod)
    return mod


def main() -> int:
    mod = load_importer()
    subs = mod.parse_batch_manifest(MANIFEST)
    entries = mod.accessory_armorgrp_entries(ARMORGRP, subs)
    errors: list[str] = []
    for mesh in sorted(entries):
        prefab = PREFAB_ROOT / f"{mesh}.prefab"
        if not prefab.is_file():
            errors.append(f"missing prefab {prefab.relative_to(ROOT)}")
    textures: set[str] = set()
    for texs in entries.values():
        textures |= texs
    for tex in sorted(textures):
        mat = MAT_ROOT / f"{tex}.mat"
        if not mat.is_file():
            errors.append(f"missing material {mat.relative_to(ROOT)}")
    for e in errors:
        print("check-lineage-accessory-batch: " + e, file=sys.stderr)
    if errors:
        print(f"check-lineage-accessory-batch: {len(errors)} problem(s)", file=sys.stderr)
        return 1
    print(
        f"check-lineage-accessory-batch OK: {len(entries)} meshes, {len(textures)} textures "
        f"(manifest {MANIFEST.name})"
    )
    return 0


if __name__ == "__main__":
    sys.exit(main())