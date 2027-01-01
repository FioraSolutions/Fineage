#!/usr/bin/env python3
"""Copy umodel-export *.props.txt into Assets/Resources/Data/{Textures,StaticMeshes}."""
from __future__ import annotations

import argparse
import shutil
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
RES = REPO / "l2-unity" / "Assets" / "Resources" / "Data"


def copy_tree(export: Path, export_pkg: str, dest_root: Path, subpath: Path) -> int:
    src = export / export_pkg / subpath
    if not src.is_dir():
        return 0
    n = 0
    for props in src.rglob("*.props.txt"):
        rel = props.relative_to(export / export_pkg)
        dest = dest_root / export_pkg / rel
        dest.parent.mkdir(parents=True, exist_ok=True)
        if not dest.exists() or props.stat().st_mtime > dest.stat().st_mtime:
            shutil.copy2(props, dest)
            n += 1
    return n


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("export_dir", type=Path, help="per-tile umodel export root")
    args = ap.parse_args(argv)
    export = args.export_dir.resolve()
    if not export.is_dir():
        print(f"ERROR: export dir missing: {export}", file=sys.stderr)
        return 1
    total = 0
    for pkg_dir in sorted(p for p in export.iterdir() if p.is_dir() and not p.is_symlink()):
        pkg = pkg_dir.name
        for sub in ("Shader", "TexPanner", "TexOscillator", "TexRotator", "TexScaler", "Combiner", "FinalBlend"):
            total += copy_tree(export, pkg, RES / "Textures", Path(sub))
        total += copy_tree(export, pkg, RES / "StaticMeshes", Path("StaticMesh"))
    print(f"synced {total} props file(s) from {export}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())