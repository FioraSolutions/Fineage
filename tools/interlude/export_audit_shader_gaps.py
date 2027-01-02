#!/usr/bin/env python3
"""Export Shader/FinalBlend/Combiner props for audit_world_tiles Shader-class material_texture gaps.

Retail property dumps (ExportPackageProperties) drive material_props.write_named_exports.
Textures reachable from those props are exported with ExportNamedTextures and placed under
Data/Textures/ like import_audit_texture_gaps.py.
"""
from __future__ import annotations

import argparse
import os
import re
import subprocess
import sys
import uuid
from collections import defaultdict
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
_INTERLUDE = Path(__file__).resolve().parents[1]
_EXTRACT = REPO / "tools" / "interlude-extract"
sys.path.insert(0, str(_INTERLUDE))
sys.path.insert(0, str(REPO / "scripts" / "lib"))
sys.path.insert(0, str(_EXTRACT))

from audit_material_texture_gaps import (  # noqa: E402
    missing_shader_props,
    shader_stems_from_baseline,
)
from brush_face_class import (  # noqa: E402
    Face,
    classify,
    index as face_index,
    resolve_props_token,
)
from export_brush_textures import (  # noqa: E402
    dump_packages,
    expand_chain,
    export_textures,
    find_props,
    find_utx,
)
from material_props import (  # noqa: E402
    TEX_ASSETS,
    Dump,
    asset_package_name,
    find_dump_file,
    load_dump,
    render_face,
    write_named_exports,
)

BASELINE = REPO / "scripts/world-tile-import-audit-baseline.txt"
EXPORT_JAVA = REPO / "tools" / "interlude" / "ExportNamedTextures.java"
PROPS_META_TEMPLATE = TEX_ASSETS / "interior_B_t" / "Shader" / "z_table04.props.txt.meta"
DUMP_SCRIPT = _EXTRACT / "export_client_packages.sh"


def repo_package_name(package_lower: str) -> str:
    for child in TEX_ASSETS.iterdir():
        if child.is_dir() and child.name.lower() == package_lower:
            return child.name
    return package_lower


def ensure_dump(client: Path, package: str, dump_dir: Path) -> Dump:
    repo_pkg = repo_package_name(package)
    extra = [dump_dir]
    dump = load_dump(repo_pkg, extra)
    if dump is None:
        path = find_dump_file(repo_pkg, extra)
        if path is None:
            dump_packages(client, [repo_pkg], dump_dir)
            dump = load_dump(repo_pkg, extra)
        else:
            dump = Dump.load(path)
    if dump is None:
        raise SystemExit(f"ERROR property dump missing for {repo_pkg} after export")
    return dump


def read_props_for_chain(
    face: Face,
    *,
    props_roots: list[Path],
    dump_dirs: list[Path],
    dumps: dict[str, Dump],
) -> str | None:
    path = find_props(face, props_roots)
    if path is not None:
        return path.read_text(encoding="utf-8", errors="replace")
    pkg_l = face.package.lower()
    dump = dumps.get(pkg_l)
    if dump is None:
        dump = load_dump(face.package, dump_dirs)
        if dump is not None:
            dumps[pkg_l] = dump
    if dump is None:
        return None
    return render_face(dump, face)


def write_props_meta(props_paths: list[Path]) -> None:
    if not PROPS_META_TEMPLATE.is_file():
        raise SystemExit(f"ERROR props meta template missing: {PROPS_META_TEMPLATE}")
    template = PROPS_META_TEMPLATE.read_text(encoding="utf-8")
    for path in props_paths:
        meta = path.with_suffix(path.suffix + ".meta")
        if meta.is_file():
            continue
        guid = uuid.uuid4().hex
        text = re.sub(r"^guid: .+$", f"guid: {guid}", template, count=1, flags=re.M)
        meta.write_text(text, encoding="utf-8", newline="\n")


def expand_shader_names(
    package: str,
    roots: set[str],
    *,
    dump_dirs: list[Path],
) -> set[str]:
    """Closure of shader short names including material-chain operands in the same package."""
    idx = face_index()
    repo_pkg = repo_package_name(package)
    want: set[str] = set(roots)
    props_roots = [TEX_ASSETS]
    dumps: dict[str, Dump] = {}
    for _ in range(24):
        added = 0
        faces: list[Face] = [classify(f"{repo_pkg}.{name}", idx) for name in want]
        if dumps.get(repo_pkg.lower()) is None:
            dump = load_dump(repo_pkg, dump_dirs)
            if dump is not None:
                dumps[repo_pkg.lower()] = dump

        def read_props(face: Face) -> str | None:
            return read_props_for_chain(face, props_roots=props_roots, dump_dirs=dump_dirs, dumps=dumps)

        _textures, materials, _errors = expand_chain(faces, read_props)
        for face in materials:
            if face.package.lower() != repo_pkg.lower():
                continue
            if face.name.lower() not in want:
                want.add(face.name)
                added += 1
        if added == 0:
            break
    return want


def export_one_package(
    package_lower: str,
    stems: set[str],
    *,
    client: Path,
    jar: Path,
    dump_dir: Path,
    png_work: Path,
    dry_run: bool,
    java: str,
) -> tuple[int, int]:
    repo_pkg = repo_package_name(package_lower)
    dump_dirs = [dump_dir]
    want = expand_shader_names(package_lower, stems, dump_dirs=dump_dirs)
    dump = ensure_dump(client, package_lower, dump_dir)
    if dry_run:
        print(f"dry-run {repo_pkg}: would write {len(want)} shader/material props")
        return len(want), 0
    written = write_named_exports(dump, TEX_ASSETS, [TEX_ASSETS], want)
    write_props_meta(written)
    idx = face_index()
    faces = [classify(f"{repo_pkg}.{name}", idx) for name in want]
    props_roots = [TEX_ASSETS]
    dumps: dict[str, Dump] = {repo_pkg.lower(): dump}

    def read_props(face: Face) -> str | None:
        return read_props_for_chain(face, props_roots=props_roots, dump_dirs=dump_dirs, dumps=dumps)

    textures, _materials, errors = expand_chain(faces, read_props)
    if errors:
        names = ", ".join(face.format() for face in errors[:8])
        raise SystemExit(f"ERROR shader chain unresolved in {repo_pkg}: {names}")
    png_work.mkdir(parents=True, exist_ok=True)
    chain_errors = export_textures(
        client, jar, textures, png_work, props_roots, java=java
    )
    if chain_errors:
        detail = "\n".join(chain_errors[:16])
        raise SystemExit(f"ERROR texture export failed for {repo_pkg}:\n{detail}")
    return len(written), len(textures)


def place_pngs(
    png_work: Path,
    package_lower: str,
    *,
    meta_template: Path,
) -> int:
    import shutil

    from import_audit_texture_gaps import write_png_meta

    repo_pkg = repo_package_name(package_lower)
    pkg_dir = TEX_ASSETS / repo_pkg
    placed = 0
    for src in sorted(png_work.rglob("*.png")):
        if src.parent.name != "Texture":
            continue
        dest = pkg_dir / f"{src.stem}.png"
        if dest.is_file():
            continue
        shutil.copy2(src, dest)
        write_png_meta(dest, meta_template)
        placed += 1
    return placed


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--client", type=Path, required=True)
    ap.add_argument("--jar", type=Path, required=True)
    ap.add_argument("--java", default="java", help="Java executable for ExportNamedTextures")
    ap.add_argument("--dump-dir", type=Path, required=True)
    ap.add_argument("--png-work", type=Path, required=True)
    ap.add_argument("--package", help="Only this texture package (e.g. interior_B_t)")
    ap.add_argument("--dry-run", action="store_true")
    args = ap.parse_args(argv)

    baseline_text = BASELINE.read_text(encoding="utf-8")
    stems_by_pkg = shader_stems_from_baseline(baseline_text, package=args.package)
    need = missing_shader_props(stems_by_pkg, textures_root=TEX_ASSETS)
    if not need:
        print("export_audit_shader_gaps: no missing Shader props for selection")
        return 0

    client = args.client.expanduser().resolve()
    jar = args.jar.expanduser().resolve()
    dump_dir = args.dump_dir.expanduser().resolve()
    png_work = args.png_work.expanduser().resolve()

    total_props = 0
    for pkg_l in sorted(need, key=lambda p: (-len(need[p]), p)):
        stems = need[pkg_l]
        n_props, _n_tex = export_one_package(
            pkg_l,
            stems,
            client=client,
            jar=jar,
            dump_dir=dump_dir,
            png_work=png_work / pkg_l,
            dry_run=args.dry_run,
            java=args.java,
        )
        if not args.dry_run:
            meta_tpl = TEX_ASSETS / "Giran_Village_t" / "Giran_wall01.png.meta"
            place_pngs(png_work / pkg_l, pkg_l, meta_template=meta_tpl)
        total_props += n_props
        print(f"export_audit_shader_gaps: {repo_package_name(pkg_l)} props={n_props} stems={len(stems)}")

    if args.dry_run:
        return 0
    print(f"export_audit_shader_gaps: wrote {total_props} props file(s)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())