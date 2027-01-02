#!/usr/bin/env python3
"""Import ExportNamedTextures output for audit_world_tiles Texture-class material_texture gaps."""
from __future__ import annotations

import argparse
import re
import shutil
import sys
import uuid
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(REPO / "scripts" / "lib"))
from audit_material_texture_gaps import (  # noqa: E402
    missing_texture_pngs,
    texture_stems_from_baseline,
)

BASELINE = REPO / "scripts/world-tile-import-audit-baseline.txt"
TEX_ROOT = REPO / "l2-unity/Assets/Resources/Data/Textures"
DEFAULT_META = TEX_ROOT / "Giran_Village_t" / "Giran_wall01.png.meta"


def guid() -> str:
    return uuid.uuid4().hex


def strip_guid(text: str, g: str) -> str:
    return re.sub(r"^guid: .+$", f"guid: {g}", text, count=1, flags=re.M)


def pkg_dir(repo_pkg: str) -> Path:
    want = repo_pkg.lower()
    for child in TEX_ROOT.iterdir():
        if child.is_dir() and child.name.lower() == want:
            return child
    out = TEX_ROOT / repo_pkg
    out.mkdir(parents=True, exist_ok=True)
    return out


def write_png_meta(out_png: Path, template: Path) -> None:
    meta = out_png.with_suffix(out_png.suffix + ".meta")
    if meta.is_file():
        return
    if not template.is_file():
        raise SystemExit(f"ERROR meta template missing: {template}")
    meta.write_text(strip_guid(template.read_text(encoding="utf-8"), guid()), encoding="utf-8", newline="\n")


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--png-dir", type=Path, required=True, help="Per-package subdirs from export_audit_texture_gaps.py")
    ap.add_argument("--package", help="Only this texture package")
    ap.add_argument("--meta-template", type=Path, default=DEFAULT_META)
    ap.add_argument("--check", action="store_true")
    ap.add_argument("--dry-run", action="store_true")
    args = ap.parse_args(argv)

    stems_by_pkg = texture_stems_from_baseline(
        BASELINE.read_text(encoding="utf-8"), package=args.package
    )
    need = missing_texture_pngs(stems_by_pkg, textures_root=TEX_ROOT)
    if not need:
        print("import_audit_texture_gaps: nothing to import")
        return 0
    if args.check:
        for pkg_l, stems in sorted(need.items()):
            for stem in sorted(stems):
                print(f"ABSENT {pkg_l}:{stem}.png")
        return 1

    png_root = args.png_dir.expanduser().resolve()
    imported = 0
    missing_src = 0
    for pkg_l, stems in sorted(need.items()):
        pkg_dir_path = pkg_dir(pkg_l if pkg_l in {c.name.lower() for c in TEX_ROOT.iterdir()} else pkg_l)
        # resolve folder name casing
        for child in TEX_ROOT.iterdir():
            if child.is_dir() and child.name.lower() == pkg_l:
                pkg_dir_path = child
                break
        src_pkg = None
        for child in png_root.iterdir():
            if child.is_dir() and child.name.lower() == pkg_l:
                src_pkg = child
                break
        if src_pkg is None:
            print(f"ERROR export subdir missing for {pkg_l} under {png_root}", file=sys.stderr)
            missing_src += len(stems)
            continue
        for stem in sorted(stems):
            src = src_pkg / f"{stem}.png"
            dest = pkg_dir_path / f"{stem}.png"
            if not src.is_file():
                print(f"MISSING export PNG {src}", file=sys.stderr)
                missing_src += 1
                continue
            if args.dry_run:
                print(f"WOULD import {dest.relative_to(REPO)}")
                imported += 1
                continue
            shutil.copy2(src, dest)
            write_png_meta(dest, args.meta_template)
            print(f"imported {dest.relative_to(REPO)}")
            imported += 1
    print(f"import_audit_texture_gaps: imported={imported} missing_src={missing_src}")
    return 0 if missing_src == 0 else 1


if __name__ == "__main__":
    raise SystemExit(main())