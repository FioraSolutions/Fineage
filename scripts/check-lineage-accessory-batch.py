#!/usr/bin/env python3
"""Guard: imported LineageAccessory batches (manifest substrings) have prefabs + materials."""
from __future__ import annotations

import importlib.util
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
MANIFESTS = (
    ROOT / "Docs/manifests/lineage-accessory-import-batch-2705.txt",
    ROOT / "Docs/manifests/lineage-accessory-import-batch-2705-2.txt",
    ROOT / "Docs/manifests/lineage-accessory-import-batch-2705-3.txt",
)
ABSENT = ROOT / "Docs/manifests/lineage-accessory-ukx-absent-2705.txt"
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
    absent = mod.parse_absent_mesh_list(ABSENT) if ABSENT.is_file() else set()
    entries: dict[str, set[str]] = {}
    for manifest in MANIFESTS:
        if not manifest.is_file():
            print(f"check-lineage-accessory-batch: missing manifest {manifest}", file=sys.stderr)
            return 1
        subs = mod.parse_batch_manifest(manifest)
        batch = mod.accessory_armorgrp_entries(ARMORGRP, subs)
        for mesh, texs in batch.items():
            if mesh in absent:
                continue
            entries.setdefault(mesh, set()).update(texs)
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
    names = ", ".join(m.name for m in MANIFESTS)
    print(
        f"check-lineage-accessory-batch OK: {len(entries)} meshes, {len(textures)} textures "
        f"(manifests {names}; skipped {len(absent)} ukx-absent)"
    )
    return 0


if __name__ == "__main__":
    sys.exit(main())