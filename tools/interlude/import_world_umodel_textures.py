#!/usr/bin/env python3
"""Import umodel Texture/*.tga|png into Resources/Data/Textures/<pkg>/*.png (+ meta)."""
from __future__ import annotations

import argparse
import re
import shutil
import subprocess
import sys
import uuid
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(REPO / "scripts" / "lib"))
TEX_ROOT = REPO / "l2-unity/Assets/Resources/Data/Textures"
DEFAULT_META = TEX_ROOT / "godad_catacomb_t" / "Godad_cata01.png.meta"

from asset_import_policy import L2_UNITY, apply_texture_meta, build_texture_expectation, load_rules  # noqa: E402
from texture_export_optimize import env_max_edge, optimize_image_file  # noqa: E402


def to_png(src: Path, dst: Path) -> None:
    max_edge = env_max_edge()
    if src.suffix.lower() == ".png" and src.resolve() == dst.resolve():
        try:
            optimize_image_file(dst, max_edge=max_edge)
        except ModuleNotFoundError:
            pass
        return
    if shutil.which("magick"):
        resize = f"{max_edge}x{max_edge}>"
        subprocess.run(["magick", str(src), "-resize", resize, str(dst)], check=True)
        return
    from PIL import Image  # noqa: PLC0415

    with Image.open(src) as im:
        im.convert("RGBA").save(dst)
    optimize_image_file(dst, max_edge=max_edge)


def guid() -> str:
    return uuid.uuid4().hex


def strip_guid(text: str, g: str) -> str:
    return re.sub(r"^guid: .+$", f"guid: {g}", text, count=1, flags=re.M)


def repo_pkg_dir(name: str) -> Path:
    want = name.lower()
    for child in TEX_ROOT.iterdir():
        if child.is_dir() and child.name.lower() == want:
            return child
    out = TEX_ROOT / name
    out.mkdir(parents=True, exist_ok=True)
    return out


def import_pkg(export_root: Path, export_pkg: str, repo_pkg: str, meta_template: Path, overwrite: bool) -> tuple[int, int]:
    src_pkg = None
    want = export_pkg.lower()
    for child in export_root.iterdir():
        if child.is_dir() and child.name.lower() == want:
            src_pkg = child
            break
    if src_pkg is None:
        print(f"ERROR: export package missing: {export_pkg}", file=sys.stderr)
        return 0, 1
    tex_dir = src_pkg / "Texture"
    if not tex_dir.is_dir():
        print(f"WARN: no Texture/ in {src_pkg}", file=sys.stderr)
        return 0, 0
    dest_root = repo_pkg_dir(repo_pkg)
    imported = 0
    errors = 0
    for src in sorted(tex_dir.iterdir()):
        if src.suffix.lower() not in {".tga", ".png", ".dds"}:
            continue
        stem = src.stem
        out_png = dest_root / f"{stem}.png"
        if out_png.exists() and not overwrite:
            continue
        to_png(src, out_png)
        g = guid()
        meta_text = strip_guid(meta_template.read_text(encoding="utf-8"), g)
        rel = out_png.relative_to(L2_UNITY).as_posix()
        expectation = build_texture_expectation(rel, load_rules(), out_png)
        if expectation is not None:
            meta_text = apply_texture_meta(meta_text, expectation, rel)
        (out_png.parent / f"{out_png.name}.meta").write_text(meta_text, newline="\n")
        imported += 1
    return imported, errors


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("export_root", type=Path)
    ap.add_argument("--meta-template", type=Path, default=DEFAULT_META)
    ap.add_argument("--overwrite", action="store_true")
    ap.add_argument(
        "--packages",
        default="aden_memorial_t,dion_curumadungeon_t,godad_dragoncave_t,godad_catacomb_t,"
        "aden_tower_of_hubris_t,cruma_tr_t,quest_worldcamp_t",
        help="exportPkg:repoPkg pairs or single name when equal, comma-separated",
    )
    args = ap.parse_args(argv)
    if not args.meta_template.is_file():
        raise SystemExit(f"ERROR meta template missing: {args.meta_template}")
    export_root = args.export_root.resolve()
    total = 0
    errs = 0
    for item in args.packages.split(","):
        item = item.strip()
        if not item:
            continue
        if ":" in item:
            export_pkg, repo_pkg = item.split(":", 1)
        else:
            export_pkg = repo_pkg = item
        n, e = import_pkg(export_root, export_pkg, repo_pkg, args.meta_template, args.overwrite)
        print(f"{repo_pkg}: imported {n} texture(s)")
        total += n
        errs += e
    print(f"done: {total} imported, {errs} errors")
    return 1 if errs else 0


if __name__ == "__main__":
    raise SystemExit(main())