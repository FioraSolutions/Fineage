#!/usr/bin/env python3
"""Copy umodel-export *.props.txt into Assets/Resources/Data/{Textures,StaticMeshes}."""
from __future__ import annotations

import argparse
import shutil
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
RES = REPO / "l2-unity" / "Assets" / "Resources" / "Data"

# umodel often emits Shader/<name>.props.txt while the committed corpus stores the same object
# under Shader/<group>/<name>.props.txt. Copying the flat export path would duplicate index
# rows and break L2TwoSidedMaterials / water chain resolution.
_MATERIAL_CLASS_FOLDERS = frozenset(
    {
        "Shader",
        "TexPanner",
        "TexOscillator",
        "TexRotator",
        "TexScaler",
        "Combiner",
        "FinalBlend",
        "TexEnvMap",
    }
)


def _skip_flat_when_grouped_committed(dest_root: Path, export_pkg: str, rel: Path) -> bool:
    if len(rel.parts) != 2 or rel.parts[0] not in _MATERIAL_CLASS_FOLDERS:
        return False
    class_dir = dest_root / export_pkg / rel.parts[0]
    if not class_dir.is_dir():
        return False
    filename = rel.name
    for child in class_dir.iterdir():
        if child.is_dir() and (child / filename).is_file():
            return True
    return False


def copy_tree(export: Path, export_pkg: str, dest_root: Path, subpath: Path) -> tuple[int, int]:
    src = export / export_pkg / subpath
    if not src.is_dir():
        return 0, 0
    n = 0
    skipped = 0
    for props in src.rglob("*.props.txt"):
        rel = props.relative_to(export / export_pkg)
        if _skip_flat_when_grouped_committed(dest_root, export_pkg, rel):
            skipped += 1
            continue
        dest = dest_root / export_pkg / rel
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
    if skipped_grouped:
        msg += f" (skipped {skipped_grouped} flat export path(s) with committed group-qualified props)"
    print(msg)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())