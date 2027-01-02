#!/usr/bin/env python3
"""Copy umodel-export *.props.txt into Assets/Resources/Data/{Textures,StaticMeshes}."""
from __future__ import annotations

import argparse
import shutil
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
RES = REPO / "l2-unity" / "Assets" / "Resources" / "Data"
_EXTRACT = REPO / "tools" / "interlude-extract"
if str(_EXTRACT) not in sys.path:
    sys.path.insert(0, str(_EXTRACT))
from props_layout_guard import (  # noqa: E402
    flat_export_has_grouped_committed,
    prune_all_flat_duplicates_under,
    prune_flat_duplicate_if_grouped,
    repo_package_dir,
)


def copy_tree(export: Path, export_pkg: str, dest_root: Path, subpath: Path) -> tuple[int, int]:
    src = export / export_pkg / subpath
    if not src.is_dir():
        return 0, 0
    n = 0
    skipped = 0
    dest_pkg = repo_package_dir(dest_root, export_pkg)
    for props in src.rglob("*.props.txt"):
        rel = props.relative_to(export / export_pkg)
        if flat_export_has_grouped_committed(dest_pkg, rel):
            if prune_flat_duplicate_if_grouped(dest_pkg, rel):
                skipped += 1
            else:
                skipped += 1
            continue
        dest = dest_pkg / rel
        dest.parent.mkdir(parents=True, exist_ok=True)
        if not dest.exists() or props.stat().st_mtime > dest.stat().st_mtime:
            shutil.copy2(props, dest)
            n += 1
    return n, skipped


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("export_dir", type=Path, help="per-tile umodel export root")
    args = ap.parse_args(argv)
    export = args.export_dir.resolve()
    if not export.is_dir():
        print(f"ERROR: export dir missing: {export}", file=sys.stderr)
        return 1
    total = 0
    skipped_grouped = 0
    for pkg_dir in sorted(p for p in export.iterdir() if p.is_dir() and not p.is_symlink()):
        pkg = pkg_dir.name
        for sub in (
            "Shader",
            "TexPanner",
            "TexOscillator",
            "TexRotator",
            "TexScaler",
            "Combiner",
            "FinalBlend",
            "TexEnvMap",
        ):
            n, sk = copy_tree(export, pkg, RES / "Textures", Path(sub))
            total += n
            skipped_grouped += sk
        n, sk = copy_tree(export, pkg, RES / "StaticMeshes", Path("StaticMesh"))
        total += n
        skipped_grouped += sk
    msg = f"synced {total} props file(s) from {export}"
    pruned = prune_all_flat_duplicates_under(RES)
    if skipped_grouped:
        msg += f" (skipped {skipped_grouped} flat export path(s) with committed group-qualified props)"
    if pruned:
        msg += f"; pruned {pruned} stale flat duplicate(s) on disk"
    print(msg)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())