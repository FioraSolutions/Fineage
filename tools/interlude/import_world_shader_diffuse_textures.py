#!/usr/bin/env python3
"""Import diffuse Texture PNGs required by world Shader *_mask / *_side and OB_Masked static_mesh materials.

Shader props often reference inner UE2 packages (e.g. Texture'dion_punish_t.execution_tx.hope_gray09').
Those objects export as flat stems under the owning texture package. This script finds committed
shader props whose diffuse PNG is missing under Data/Textures/<pkg>/, then copies from umodel export
trees (--export) or from ExportNamedTextures.java output (--png-dir).

After import, regenerate ue2-texture-index.tsv (build_ue2_material_gap.py) and rebake .mat assets
(Unity L2MaterialBuilder.RebakeCommittedShaderMaterial or scripts/rebake-world-shader-material-albedo.py).
"""
from __future__ import annotations

import argparse
import re
import shutil
import struct
import sys
import uuid
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(REPO / "scripts" / "lib"))
from shader_world_diffuse import (  # noqa: E402
    diffuse_short_name,
    diffuse_texture_reference,
    iter_world_shader_albedo_rebake_props,
)

TEX_ROOT = REPO / "l2-unity/Assets/Resources/Data/Textures"
ROLE_TSV = (
    REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/staticmesh-material-shader-role.tsv"
)
DEFAULT_META = TEX_ROOT / "dion_punish_t" / "hope_gray02.png.meta"
_IMAGE_EXTS = {".png", ".tga", ".dds"}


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


def find_export_png(exports: list[Path], package: str, stem: str) -> Path | None:
    low = stem.lower()
    for root in exports:
        for pkg in sorted(p for p in root.iterdir() if p.is_dir() and p.name.lower() == package.lower()):
            tex_dir = pkg / "Texture"
            if not tex_dir.is_dir():
                continue
            for f in tex_dir.iterdir():
                if f.suffix.lower() not in _IMAGE_EXTS:
                    continue
                if f.stem.lower() == low:
                    return f
    return None


def write_png_meta(out_png: Path, template: Path) -> None:
    g = guid()
    meta = out_png.with_suffix(out_png.suffix + ".meta")
    if meta.is_file():
        return
    if not template.is_file():
        raise SystemExit(f"ERROR meta template missing: {template}")
    meta.write_text(strip_guid(template.read_text(encoding="utf-8"), g), encoding="utf-8", newline="\n")


def collect_missing() -> list[tuple[str, str, str, Path]]:
    """(package, shader_stem, diffuse_stem, props_path) rows needing a PNG."""
    missing: list[tuple[str, str, str, Path]] = []
    for props_path in iter_world_shader_albedo_rebake_props(TEX_ROOT, ROLE_TSV):
        package = props_path.parts[props_path.parts.index("Textures") + 1]
        shader_stem = props_path.name[: -len(".props.txt")]
        body = props_path.read_text(encoding="utf-8", errors="replace")
        ref = diffuse_texture_reference(
            body, shader_package=package, textures_root=TEX_ROOT
        )
        if not ref:
            print(f"WARN {package}.{shader_stem}: Shader props have no Diffuse Texture line", file=sys.stderr)
            continue
        diffuse_stem = diffuse_short_name(ref)
        png = pkg_dir(package) / f"{diffuse_stem}.png"
        if png.is_file():
            continue
        missing.append((package, shader_stem, diffuse_stem, props_path))
    return missing


def import_row(
    package: str,
    shader_stem: str,
    diffuse_stem: str,
    exports: list[Path],
    png_dir: Path | None,
    meta_template: Path,
    overwrite: bool,
    dry_run: bool,
) -> bool:
    dest = pkg_dir(package) / f"{diffuse_stem}.png"
    if dest.is_file() and not overwrite:
        return True
    src = None
    if png_dir is not None:
        cand = png_dir / f"{diffuse_stem}.png"
        if cand.is_file():
            src = cand
    if src is None and exports:
        src = find_export_png(exports, package, diffuse_stem)
    if src is None:
        print(f"MISSING {package}.{shader_stem}: diffuse {diffuse_stem} (no export PNG)", file=sys.stderr)
        return False
    if dry_run:
        print(f"WOULD import {dest.relative_to(REPO)} from {src}")
        return True
    shutil.copy2(src, dest)
    write_png_meta(dest, meta_template)
    print(f"imported {dest.relative_to(REPO)} for {package}.{shader_stem}")
    return True


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--export", action="append", type=Path, default=[], help="umodel export root; repeatable")
    ap.add_argument(
        "--png-dir",
        type=Path,
        help="Directory of flat <stem>.png from ExportNamedTextures.java",
    )
    ap.add_argument("--meta-template", type=Path, default=DEFAULT_META)
    ap.add_argument("--package", help="Only this texture package (e.g. dion_punish_t)")
    ap.add_argument("--overwrite", action="store_true")
    ap.add_argument("--check", action="store_true", help="Report missing; do not import")
    ap.add_argument("--dry-run", action="store_true")
    args = ap.parse_args(argv)
    exports = [p.expanduser().resolve() for p in args.export]
    missing = collect_missing()
    if args.package:
        want = args.package.lower()
        missing = [row for row in missing if row[0].lower() == want]
    if not missing:
        print("import_world_shader_diffuse_textures: no missing diffuse PNGs for *_mask/*_side shaders")
        return 0
    if args.check:
        for package, shader_stem, diffuse_stem, _ in missing:
            print(f"ABSENT {package}.{shader_stem}: diffuse PNG {diffuse_stem}.png")
        return 1
    ok = True
    for row in missing:
        if not import_row(
            row[0],
            row[1],
            row[2],
            exports,
            args.png_dir,
            args.meta_template,
            args.overwrite,
            args.dry_run,
        ):
            ok = False
    return 0 if ok else 1


if __name__ == "__main__":
    raise SystemExit(main())