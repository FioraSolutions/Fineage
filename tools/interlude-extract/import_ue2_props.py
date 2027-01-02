#!/usr/bin/env python3
"""Place an umodel props export byte-for-byte into the Unity Resources tree.

umodel writes `<export>/<package>/<Class>[/<Group>]/<Name>.props.txt`. This is the one writer
of committed props, and `canonical_rel` is the one layout rule (CI checks it, see
scripts/ci-client-guards.sh; `check_props_corpus.py` checks the same rule against an export):

  Data/Textures/<pkg>/<Class>[/<Group>]/<Name>.props.txt   world materials keep the umodel path
  Data/SysTextures/<pkg>/Materials/<Name>.props.txt        actor skins sit next to their .mat
  Data/StaticMeshes/<pkg>/StaticMesh/<Name>.props.txt      mesh skin lists next to the mesh

Bytes are copied untouched, so `check_props_corpus.py` can prove the committed file equals
the original:

  python3 tools/interlude-extract/import_ue2_props.py --src /tmp/ue2-exports --roots Textures,SysTextures
  python3 tools/interlude-extract/build_ue2_props_index.py
  python3 tools/interlude-extract/check_props_corpus.py --src /tmp/ue2-exports --packages <pkg,...>

Rules, all loud:

* A class folder that is not a material (`Texture`, `StaticMesh`) is not placed under a
  texture root; a `StaticMesh` export goes next to its mesh under `Data/StaticMeshes/<pkg>/`.
* Two exports that land on one SysTextures path (same name in two groups) are an error
  naming both, never a silent pick.
* A destination that already holds different bytes is an error naming the file, never an
  overwrite, unless `--replace` says the export is the newer truth.
* Every new file gets a `.meta` cloned from a committed props meta with a fresh guid.
* When removing duplicate or wrong-path props from the tree, call ``remove_props_file`` so the
  paired ``.meta`` is deleted too (CI meta-integrity rejects orphan metas).
* A package with no folder in the tree is an error naming the package (a case mismatch is
  resolved to the folder already on disk; a genuinely new package needs its own decision).
"""
from __future__ import annotations

import argparse
import re
import shutil
import sys
import uuid
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
RES = REPO / "l2-unity/Assets/Resources"
ROOTS = {"Textures": "Data/Textures", "SysTextures": "Data/SysTextures", "StaticMeshes": "Data/StaticMeshes"}
META_TEMPLATE = RES / "Data/Textures/interior_a_t/Shader/interior_A_d_assassin_knife1.props.txt.meta"
SUFFIX = ".props.txt"
# Class folders that are not material objects: the pixels are a PNG, the mesh is an FBX.
NON_MATERIAL_CLASSES = frozenset({"Texture"})
MESH_CLASS = "StaticMesh"

_EXTRACT = Path(__file__).resolve().parent
if str(_EXTRACT) not in sys.path:
    sys.path.insert(0, str(_EXTRACT))
from props_layout_guard import flat_export_has_grouped_committed, prune_flat_duplicate_if_grouped  # noqa: E402


def _rel(path: Path) -> str:
    try:
        return path.relative_to(REPO).as_posix()
    except ValueError:
        return path.as_posix()


# SysTextures props live flat next to the actor .mat files of the package (ModelTable and
# the NPC importers resolve `Data/SysTextures/<pkg>/Materials/<asset>`).
SYS_FOLDER = "Materials"


def canonical_rel(root: str, export_rel: Path) -> Path:
    """Path under `<root>/<pkg>/` for an export file at `<pkg>/<export_rel>`."""
    if root == "SysTextures":
        return Path(SYS_FOLDER) / export_rel.name
    if root == "StaticMeshes":
        return Path(MESH_CLASS) / export_rel.name
    return export_rel


def repo_folder(root: str, package: str) -> Path | None:
    base = RES / ROOTS[root]
    if not base.is_dir():
        return None
    want = package.lower()
    for child in base.iterdir():
        if child.is_dir() and child.name.lower() == want:
            return child
    return None


def target_for(src_pkg: Path, rel: Path, roots: list[str]) -> tuple[Path, str] | str | None:
    """Destination for one export file, or None when the class does not belong to these roots.

    A StaticMesh export that has no `Data/StaticMeshes/<pkg>/` folder returns an error
    string: a texture package (`statues_t`) and the mesh package that ships the same meshes
    (`Statues_S`) are named differently, and guessing that pair is not this tool's job.
    """
    ue_class = rel.parts[0]
    if ue_class in NON_MATERIAL_CLASSES:
        return None
    if ue_class == MESH_CLASS:
        if "StaticMeshes" not in roots:
            return None
        folder = repo_folder("StaticMeshes", src_pkg.name)
        if folder is None:
            return (f"package {src_pkg.name}: mesh export "
                    f"({rel.name}) has no Data/StaticMeshes/{src_pkg.name}/ folder; "
                    "the mesh package is named differently")
        return folder / canonical_rel("StaticMeshes", rel), "StaticMeshes"
    for root in roots:
        if root == "StaticMeshes":
            continue
        folder = repo_folder(root, src_pkg.name)
        if folder is not None:
            return folder / canonical_rel(root, rel), root
    return None


def clone_meta(dest: Path, template: Path) -> None:
    meta = Path(str(dest) + ".meta")
    if meta.exists():
        return
    text = re.sub(r"^guid: .+$", f"guid: {uuid.uuid4().hex}", template.read_text(encoding="utf-8"),
                  count=1, flags=re.M)
    meta.write_text(text, encoding="utf-8")


def remove_props_file(dest: Path) -> None:
    """Drop a committed props file and its Unity ``.meta`` together (never leave orphan metas)."""
    meta = Path(str(dest) + ".meta")
    if dest.is_file():
        dest.unlink()
    if meta.is_file():
        meta.unlink()


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--src", type=Path, required=True, help="umodel export root (<pkg>/<Class>[/<Group>]/<Name>.props.txt)")
    ap.add_argument("--roots", default="Textures,SysTextures",
                    help="comma-separated destination roots (Textures, SysTextures, StaticMeshes)")
    ap.add_argument("--packages", default="", help="comma-separated packages; default every folder under --src")
    ap.add_argument("--replace", action="store_true", help="overwrite a destination whose bytes differ from the export")
    ap.add_argument("--check", action="store_true", help="report what would change; place nothing")
    ap.add_argument(
        "--qualify-staticmesh-materials",
        action="store_true",
        help="after import, rewrite StaticMesh Material= paths from hosting .usx import dumps",
    )
    ap.add_argument("--qualify-dump-dir", type=Path, help="ExportPackageProperties JSON dir (with --qualify-staticmesh-materials)")
    ap.add_argument("--qualify-client", type=Path, help="Interlude client root for missing dump export")
    ap.add_argument("--qualify-export-missing", action="store_true", help="export dumps before qualify")
    args = ap.parse_args(argv)

    roots = [r.strip() for r in args.roots.split(",") if r.strip()]
    unknown = [r for r in roots if r not in ROOTS]
    if unknown:
        ap.error(f"unknown roots: {', '.join(unknown)} (known: {', '.join(ROOTS)})")
    if not args.src.is_dir():
        print(f"ERROR export root not found: {args.src}", file=sys.stderr)
        return 2
    if not META_TEMPLATE.is_file():
        print(f"ERROR props meta template missing: {META_TEMPLATE}", file=sys.stderr)
        return 2

    wanted = {p.strip().lower() for p in args.packages.split(",") if p.strip()}
    packages = sorted(d for d in args.src.iterdir() if d.is_dir() and (not wanted or d.name.lower() in wanted))
    if wanted:
        missing = wanted - {d.name.lower() for d in packages}
        for name in sorted(missing):
            print(f"ERROR package {name}: no export under {args.src}", file=sys.stderr)
        if missing:
            return 1

    placed = identical = 0
    errors: list[str] = []
    skipped_classes: set[str] = set()
    claimed: dict[Path, Path] = {}
    # (package lower, props stem lower) -> one committed path (check-texture-alpha-import resolves by name)
    by_object_name: dict[tuple[str, str], Path] = {}
    for pkg in packages:
        if not any(rel.parts[0] not in NON_MATERIAL_CLASSES for rel in
                   (p.relative_to(pkg) for p in pkg.rglob("*" + SUFFIX))):
            print(f"note: package {pkg.name} holds no material object", file=sys.stderr)
            continue
        for root in roots:
            if root == "StaticMeshes":
                continue
            corpus_pkg = repo_folder(root, pkg.name)
            if corpus_pkg is None:
                continue
            for existing in corpus_pkg.rglob("*" + SUFFIX):
                if existing.name.startswith("._"):
                    continue
                key = (pkg.name.lower(), existing.stem.lower())
                by_object_name.setdefault(key, existing)
        for src in sorted(pkg.rglob("*" + SUFFIX)):
            if src.name.startswith("._"):
                continue
            rel = src.relative_to(pkg)
            target = target_for(pkg, rel, roots)
            if target is None:
                skipped_classes.add(rel.parts[0])
                continue
            if isinstance(target, str):
                errors.append(target)
                continue
            dest, _root = target
            corpus_pkg = dest.parent
            prefix = RES / ROOTS[_root]
            while corpus_pkg.parent != prefix:
                corpus_pkg = corpus_pkg.parent
            if flat_export_has_grouped_committed(corpus_pkg, rel):
                if not args.check:
                    prune_flat_duplicate_if_grouped(corpus_pkg, rel)
                continue
            first = claimed.setdefault(dest, src)
            if first != src:
                errors.append(f"CLASH {_rel(dest)}: both {first} and {src} map here")
                continue
            name_key = (pkg.name.lower(), dest.stem.lower())
            prev_name = by_object_name.get(name_key)
            if prev_name is not None and prev_name != dest:
                errors.append(
                    f"NAME_CLASH {_rel(dest)}: {dest.stem} already at {_rel(prev_name)} "
                    f"(export {rel.as_posix()}; keep the umodel Class/Group path, never a second copy)")
                continue
            by_object_name[name_key] = dest
            if dest.exists():
                if dest.read_bytes() == src.read_bytes():
                    identical += 1
                    continue
                if not args.replace:
                    errors.append(f"DIFF {_rel(dest)}: committed props differ from the export "
                                  "(rerun with --replace if the export is the newer truth)")
                    continue
            if not args.check:
                dest.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy2(src, dest)
                clone_meta(dest, META_TEMPLATE)
            placed += 1

    for cls in sorted(skipped_classes):
        print(f"note: class {cls} is not placed under {','.join(roots)}", file=sys.stderr)
    for line in errors[:50]:
        print(line, file=sys.stderr)
    if len(errors) > 50:
        print(f"... {len(errors) - 50} more", file=sys.stderr)
    verb = "would place" if args.check else "placed"
    print(f"{verb} {placed} props, {identical} already identical, {len(errors)} problems")
    if errors:
        return 1

    if args.qualify_staticmesh_materials and "StaticMeshes" in roots and not args.check:
        if args.qualify_dump_dir is None:
            ap.error("--qualify-staticmesh-materials requires --qualify-dump-dir")
        from qualify_staticmesh_props_materials import main as qualify_main

        qargv = ["--dump-dir", str(args.qualify_dump_dir), "--props-root", str(RES / "Data/StaticMeshes")]
        if args.qualify_client is not None:
            qargv.extend(["--client", str(args.qualify_client)])
        if args.qualify_export_missing:
            qargv.append("--export-missing")
        pkgs = ",".join(p.name for p in packages)
        if pkgs:
            qargv.extend(["--packages", pkgs])
        return qualify_main(qargv)

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
