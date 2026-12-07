#!/usr/bin/env python3
"""Compare the committed UE2 material dumps with a fresh umodel export.

The *.props.txt files under l2-unity/Assets/Resources/Data/Textures/<pkg>/ are the
output of umodel and nothing else; no field is edited by hand. This check re-reads an
umodel export and fails on every field where a committed file disagrees with the original
dump, naming the package, material and field, so a hand edit (or an old extractor) cannot
hide. It is corpus-driven: every committed file must have an original in the export; the
export may hold more (it usually holds all packages, the repo keeps a subset).

Originals are not in git, so run it on a machine that has them. umodel writes
<export>/<pkg>/<Class>/<Name>.props.txt (Class is Shader, Texture, FinalBlend, ...):

  umodel -game=ue2 ... -export <pkg>
  python3 tools/interlude-extract/check_props_corpus.py --src <export>

Matching is by package + file name, not by class folder: the corpus keeps a Materials/
folder next to Shader/ for the same package, and UE2 names are case-insensitive. macOS
AppleDouble files (._*) in an export are ignored. A committed file with no original is an
error, never skipped, unless --partial says the export is a subset. Use --require-all to also fail on export files the corpus lacks.
"""
from __future__ import annotations

import argparse
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
TEX = REPO / "l2-unity/Assets/Resources/Data/Textures"


def read_fields(path: Path) -> list[tuple[str, str]]:
    out = []
    for line in path.read_text(encoding="utf-8", errors="strict").splitlines():
        key, sep, value = line.partition(" = ")
        out.append((key.strip(), value.strip() if sep else ""))
    return out


def props_files(root: Path) -> list[Path]:
    return sorted(p for p in root.rglob("*.props.txt") if not p.name.startswith("._"))


def index_by_name(root: Path) -> dict[str, list[Path]]:
    by_name: dict[str, list[Path]] = {}
    for p in props_files(root):
        by_name.setdefault(p.name.lower(), []).append(p)
    return by_name


def compare_package(src_pkg: Path, corpus_pkg: Path, require_all: bool = False, partial: bool = False) -> tuple[int, list[str]]:
    """Returns (corpus files checked, problems)."""
    errors: list[str] = []
    originals = index_by_name(src_pkg)
    checked = 0
    for committed in props_files(corpus_pkg):
        label = f"{corpus_pkg.name}/{committed.name}"
        hits = originals.get(committed.name.lower(), [])
        if not hits and partial:
            continue  # a subset export (e.g. only brush-referenced materials) covers part of the package
        if not hits:
            errors.append(f"ERROR {label}: committed file has no original in the export {src_pkg}")
            continue
        if len(hits) > 1:
            errors.append(f"ERROR {label}: {len(hits)} export files share the name: " + ", ".join(str(h) for h in hits))
            continue
        checked += 1
        want = dict(read_fields(hits[0]))
        have = dict(read_fields(committed))
        for key in sorted(set(want) | set(have)):
            if want.get(key) != have.get(key):
                errors.append(f"DIFF {label} {key}: committed={have.get(key)!r} original={want.get(key)!r}")
    if require_all:
        committed_names = {p.name.lower() for p in props_files(corpus_pkg)}
        for lowered, paths in originals.items():
            if lowered not in committed_names:
                errors.append(f"ERROR {src_pkg.name}/{paths[0].name}: in the export but not in the corpus")
    return checked, errors


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--src", type=Path, required=True, help="umodel export root (<src>/<pkg>/<Class>/*.props.txt)")
    ap.add_argument("--corpus", type=Path, default=TEX, help="corpus root (default: Unity Textures)")
    ap.add_argument("--packages", default="", help="comma-separated package folders to check; default all in the corpus")
    ap.add_argument("--partial", action="store_true",
                    help="the export is a subset (brush export): committed files it does not hold are skipped, every file it holds is still compared")
    ap.add_argument("--require-all", action="store_true", help="also fail on export files that are not in the corpus")
    args = ap.parse_args(argv)

    if not args.src.is_dir():
        print(f"ERROR export root not found: {args.src}", file=sys.stderr)
        return 2
    wanted = {p.lower() for p in args.packages.split(",") if p}
    export_dirs = {d.name.lower(): d for d in args.src.iterdir() if d.is_dir()}
    if not export_dirs:
        print(f"ERROR no package folders under {args.src}", file=sys.stderr)
        return 2

    errors: list[str] = []
    checked = 0
    packages = 0
    uncovered: list[str] = []
    for corpus_pkg in sorted(d for d in args.corpus.iterdir() if d.is_dir()):
        if wanted and corpus_pkg.name.lower() not in wanted:
            continue
        if not props_files(corpus_pkg):
            continue
        export_pkg = export_dirs.get(corpus_pkg.name.lower())
        if export_pkg is None:
            if wanted or args.require_all:
                errors.append(f"ERROR package {corpus_pkg.name}: not in the export {args.src}")
            else:
                uncovered.append(corpus_pkg.name)
            continue
        packages += 1
        n, errs = compare_package(export_pkg, corpus_pkg, args.require_all, args.partial)
        checked += n
        errors.extend(errs)
    for line in errors:
        print(line, file=sys.stderr)
    if uncovered:
        print(f"note: {len(uncovered)} corpus packages are not in this export and were not checked: " + ", ".join(uncovered))
    print(f"checked {checked} committed props against the export in {packages} packages, {len(errors)} problems")
    return 1 if errors else 0


if __name__ == "__main__":
    raise SystemExit(main())
