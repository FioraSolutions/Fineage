#!/usr/bin/env python3
"""Compare the committed UE2 material dumps with a fresh umodel export.

The *.props.txt files under l2-unity/Assets/Resources/Data/Textures/<pkg>/ are the
output of umodel and nothing else; no field is edited by hand. This check re-reads an
umodel export and fails on every field where the committed file disagrees, naming the
package, material and field, so a hand edit (or an old extractor) cannot hide.

Originals are not in git, so run it on a machine that has them:

  umodel -game=ue2 ... -export <pkg>      # produces <export>/<pkg>/<Group>/<Name>.props.txt
  python3 tools/interlude-extract/check_props_corpus.py --src <export>

Matching is by package + file name, not by group folder: the corpus keeps both
Materials/ and Shader/ folders for the same package, and UE2 names are
case-insensitive. A file missing on either side is an error, never skipped.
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


def index_by_name(root: Path) -> dict[str, list[Path]]:
    by_name: dict[str, list[Path]] = {}
    for p in root.rglob("*.props.txt"):
        by_name.setdefault(p.name.lower(), []).append(p)
    return by_name


def compare_package(src_pkg: Path, corpus_pkg: Path, partial: bool = False) -> list[str]:
    errors: list[str] = []
    corpus = index_by_name(corpus_pkg)
    for exported in sorted(src_pkg.rglob("*.props.txt")):
        name = exported.name
        hits = corpus.get(name.lower(), [])
        label = f"{src_pkg.name}/{name}"
        if not hits:
            errors.append(f"ERROR {label}: in umodel export but not in corpus {corpus_pkg}")
            continue
        if len(hits) > 1:
            errors.append(f"ERROR {label}: {len(hits)} corpus files share the name: " + ", ".join(str(h) for h in hits))
            continue
        want = dict(read_fields(exported))
        have = dict(read_fields(hits[0]))
        for key in sorted(set(want) | set(have)):
            if want.get(key) != have.get(key):
                errors.append(
                    f"DIFF {label} {key}: corpus={have.get(key)!r} umodel={want.get(key)!r}"
                )
    if partial:
        return errors
    exported_names = {p.name.lower() for p in src_pkg.rglob("*.props.txt")}
    for lowered, paths in corpus.items():
        if lowered not in exported_names:
            errors.append(f"ERROR {src_pkg.name}/{paths[0].name}: in corpus but not in umodel export")
    return errors


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--src", type=Path, required=True, help="umodel export root (<src>/<pkg>/<Group>/*.props.txt)")
    ap.add_argument("--corpus", type=Path, default=TEX, help="corpus root (default: Unity Textures)")
    ap.add_argument(
        "--partial", action="store_true",
        help="the export covers only some materials of each package (brush-face export): do not "
             "report corpus files that are absent from it",
    )
    ap.add_argument("--packages", default="", help="comma-separated package folders; default all under --src")
    args = ap.parse_args(argv)

    if not args.src.is_dir():
        print(f"ERROR export root not found: {args.src}", file=sys.stderr)
        return 2
    wanted = [p for p in args.packages.split(",") if p]
    packages = sorted(d for d in args.src.iterdir() if d.is_dir() and (not wanted or d.name in wanted))
    if not packages:
        print(f"ERROR no package folders under {args.src}", file=sys.stderr)
        return 2

    corpus_dirs = {d.name.lower(): d for d in args.corpus.iterdir() if d.is_dir()}
    errors: list[str] = []
    checked = 0
    for pkg in packages:
        corpus_pkg = corpus_dirs.get(pkg.name.lower())
        if corpus_pkg is None:
            errors.append(f"ERROR package {pkg.name}: no folder under {args.corpus}")
            continue
        checked += sum(1 for _ in pkg.rglob("*.props.txt"))
        errors.extend(compare_package(pkg, corpus_pkg, args.partial))
    for line in errors:
        print(line, file=sys.stderr)
    print(f"checked {checked} umodel props in {len(packages)} packages, {len(errors)} problems")
    return 1 if errors else 0


if __name__ == "__main__":
    raise SystemExit(main())
