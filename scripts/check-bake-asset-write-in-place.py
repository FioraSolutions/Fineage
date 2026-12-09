#!/usr/bin/env python3
"""A bake never deletes an asset to create it again (FIN-24 b).

A prefab, a MeshFilter, a MeshCollider and a material hold a bake product by guid. Calling
AssetDatabase.DeleteAsset(path) and then AssetDatabase.CreateAsset(obj, path) mints a new guid on every rebake and
every reference to the old one dangles (the 16_24 prefab lost its terrain mesh that way). Mesh and material assets of
the tile bakes are written through L2BakedAssetWriter.WriteInPlace, which keeps the existing asset (file and guid).

Banned in the tile bake code (Assets/Scripts/Tools/Terrain):
* AssetDatabase.CreateAsset(<mesh or material>, ...) outside L2BakedAssetWriter.cs;
* AssetDatabase.DeleteAsset(...) followed within a few lines by AssetDatabase.CreateAsset(...) (delete + recreate).

LEGACY lists the sites that still delete and recreate a non-mesh asset. Each entry is a known patch with its reason;
the list must only shrink (an entry whose file no longer matches fails, so it gets removed).
"""

from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
# The tile/terrain bake code. Character, NPC and effect importers under Assets/Editor are a separate family
# with their own prefab builders; they are not covered here (see the PR notes).
SCAN = (ROOT / "l2-unity" / "Assets" / "Scripts" / "Tools" / "Terrain",)
WRITER = "L2BakedAssetWriter.cs"

CREATE = re.compile(r"\bAssetDatabase\.CreateAsset\s*\(\s*([^,]+?)\s*,")
DELETE = re.compile(r"\bAssetDatabase\.DeleteAsset\s*\(")
ASSET_KIND = re.compile(r"mesh|mat(?:s\b|erial)?|mat\b|terrainMat", re.IGNORECASE)
WINDOW = 10

# path (relative to l2-unity/Assets) -> reason it still deletes and recreates.
LEGACY = {
    "Scripts/Tools/Terrain/Texture2DArrayGenerator.cs":
        "Texture2DArray bake product; the owning material is rewritten in the same bake and takes the new guid",
}


def code(line: str) -> str:
    stripped = line.lstrip()
    if stripped.startswith("//") or stripped.startswith("*"):
        return ""
    if "//" in line:
        line = line[: line.index("//")]
    return line


def scan_text(rel: str, text: str) -> tuple[list[str], bool]:
    """Returns (errors, delete_recreate_seen)."""
    errors: list[str] = []
    lines = [code(l) for l in text.splitlines()]
    recreate = False
    for n, c in enumerate(lines):
        m = CREATE.search(c)
        if m and ASSET_KIND.search(m.group(1)):
            errors.append(
                f"{rel}:{n + 1}: AssetDatabase.CreateAsset on a mesh/material ({m.group(1)}); "
                f"use L2BakedAssetWriter.WriteInPlace so the asset keeps its guid"
            )
        if DELETE.search(c):
            for k in range(max(0, n - WINDOW), min(len(lines), n + WINDOW + 1)):
                if CREATE.search(lines[k]):
                    recreate = True
                    break
    return errors, recreate


def run(files: dict[str, str]) -> list[str]:
    errors: list[str] = []
    legacy_hit: set[str] = set()
    for rel, text in sorted(files.items()):
        if rel.endswith("/" + WRITER) or rel == WRITER:
            continue
        errs, recreate = scan_text(rel, text)
        if rel in LEGACY:
            legacy_hit.add(rel)
            # a legacy site may delete+recreate, but must not have grown a mesh/material CreateAsset
            errors.extend(errs)
            if not recreate:
                errors.append(f"{rel}: no longer deletes and recreates; remove it from LEGACY")
            continue
        errors.extend(errs)
        if recreate:
            errors.append(
                f"{rel}: AssetDatabase.DeleteAsset next to AssetDatabase.CreateAsset (delete + recreate changes the guid); "
                "overwrite in place with L2BakedAssetWriter.WriteInPlace"
            )
    return errors


def self_test() -> int:
    bad_mesh = "AssetDatabase.DeleteAsset(p);\nAssetDatabase.CreateAsset(mesh, p);\n"
    ok_writer = "mesh = L2BakedAssetWriter.WriteInPlace(mesh, p);\n"
    other = "AssetDatabase.CreateAsset(terrainData, p);\n"
    assert run({"Scripts/Tools/Terrain/A.cs": bad_mesh}), "delete+create of a mesh must fail"
    assert not run({"Scripts/Tools/Terrain/A.cs": ok_writer}), "the shared writer call must pass"
    assert not run({"Scripts/Tools/Terrain/A.cs": other}), "a non-mesh, non-material create alone is allowed"
    assert run({"Scripts/Tools/Terrain/A.cs": "AssetDatabase.CreateAsset(mats[i], p);\n"}), "bare material create must fail"
    stale = {next(iter(LEGACY)): ok_writer}
    assert run(stale), "a stale LEGACY entry must fail"
    print("check-bake-asset-write-in-place: self-test OK")
    return 0


def main() -> int:
    if "--self-test" in sys.argv:
        return self_test()
    assets = ROOT / "l2-unity" / "Assets"
    files: dict[str, str] = {}
    for base in SCAN:
        if not base.is_dir():
            continue
        for path in sorted(base.rglob("*.cs")):
            files[path.relative_to(assets).as_posix()] = path.read_text(encoding="utf-8-sig", errors="replace")
    if not files:
        print("check-bake-asset-write-in-place: FAIL (no bake sources found; the guard looks at the wrong place)")
        return 1
    missing = [rel for rel in LEGACY if rel not in files]
    errors = run(files)
    errors.extend(f"{rel}: LEGACY entry points at a file that does not exist" for rel in missing)
    if errors:
        print("check-bake-asset-write-in-place: FAIL")
        for e in errors:
            print("  " + e)
        return 1
    print(f"check-bake-asset-write-in-place: OK ({len(files)} files, {len(LEGACY)} legacy)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
