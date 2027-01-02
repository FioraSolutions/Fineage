#!/usr/bin/env python3
"""Copy L2TerrainExtractor detail-map PNGs into ``Assets/Resources/Data/Textures/L2DecoLayer``.

Expects extractor output layout ``<export>/<tile>/<tile>_detailmap_<N>.png`` and official
``TerrainInfo0.txt`` DecoLayers indices. Refs #2016.
"""
from __future__ import annotations

import argparse
import re
import shutil
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
MAPS = REPO / "l2-unity/Assets/Resources/Data/Maps"
DEST = REPO / "l2-unity/Assets/Resources/Data/Textures/L2DecoLayer"

DENSITY_REF = re.compile(r"DensityMap=Texture'[^']+\.([^']+)'")
DECO_LAYER = re.compile(r"^\s*DecoLayers\(\d+\)=")


def density_stems(info0: Path) -> list[str]:
    stems: list[str] = []
    for line in info0.read_text(encoding="utf-8", errors="replace").splitlines():
        if not DECO_LAYER.match(line):
            continue
        m = DENSITY_REF.search(line)
        if not m:
            raise RuntimeError(f"{info0}: DecoLayer without DensityMap: {line[:120]}")
        stems.append(m.group(1))
    return stems


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument(
        "--export-dir",
        type=Path,
        required=True,
        help="Directory passed to L2TerrainExtractor -o (contains per-tile subfolders)",
    )
    ap.add_argument("--dry-run", action="store_true")
    args = ap.parse_args()
    export_dir: Path = args.export_dir.resolve()
    if not export_dir.is_dir():
        print(f"export-dir missing: {export_dir}", file=sys.stderr)
        return 1

    installed = 0
    errors: list[str] = []
    for tile_dir in sorted(p for p in export_dir.iterdir() if p.is_dir()):
        tile = tile_dir.name
        info0 = MAPS / tile / "Meta" / "TerrainInfo0.txt"
        if not info0.is_file():
            continue
        try:
            stems = density_stems(info0)
        except RuntimeError as exc:
            errors.append(str(exc))
            continue
        for index, stem in enumerate(stems):
            src = tile_dir / f"{tile}_detailmap_{index}.png"
            if not src.is_file():
                errors.append(f"{tile} layer {index}: missing {src.name} (want {stem}.png)")
                continue
            dst = DEST / f"{stem}.png"
            if args.dry_run:
                print(f"would copy {src.relative_to(export_dir)} -> {dst.relative_to(REPO)}")
            else:
                DEST.mkdir(parents=True, exist_ok=True)
                shutil.copy2(src, dst)
            installed += 1

    if errors:
        print("install_l2deco_layer_pngs failed:", file=sys.stderr)
        for e in errors:
            print(f"  - {e}", file=sys.stderr)
        return 1
    print(f"install_l2deco_layer_pngs: ok ({installed} png(s))")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())