#!/usr/bin/env python3
"""Drive ExportNamedTextures.java for every diffuse stem import_world_shader_diffuse_textures reports missing."""
from __future__ import annotations

import argparse
import importlib.util
import subprocess
import sys
from collections import defaultdict
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]


def _load_collect_missing():
    spec = importlib.util.spec_from_file_location(
        "import_world_shader_diffuse_textures",
        REPO / "tools/interlude/import_world_shader_diffuse_textures.py",
    )
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod.collect_missing


def group_by_package(rows: list[tuple[str, str, str, Path]]) -> dict[str, set[str]]:
    out: dict[str, set[str]] = defaultdict(set)
    for package, _shader, diffuse_stem, _props in rows:
        out[package].add(diffuse_stem)
    return out


def utx_path(client: Path, package: str) -> Path:
    tex = client / "Textures"
    want = f"{package}.utx"
    for f in tex.iterdir():
        if f.is_file() and f.name.lower() == want.lower():
            return f
    return tex / want


def export_package(
    java: str,
    jar: Path,
    export_java: Path,
    utx: Path,
    stems: set[str],
    out_dir: Path,
    dry_run: bool,
) -> tuple[int, int]:
    if not utx.is_file():
        raise SystemExit(f"ERROR missing retail utx for {utx.name}: {utx}")
    out_dir.mkdir(parents=True, exist_ok=True)
    names = ",".join(sorted(stems))
    cmd = [java, "-cp", str(jar), str(export_java), str(utx), str(out_dir), names]
    if dry_run:
        print(" ".join(cmd))
        return len(stems), 0
    proc = subprocess.run(cmd, capture_output=True, text=True)
    sys.stdout.write(proc.stdout)
    if proc.returncode != 0:
        sys.stderr.write(proc.stderr)
        raise SystemExit(f"ExportNamedTextures failed for {utx.name} (exit {proc.returncode})")
    wrote = sum(1 for line in proc.stdout.splitlines() if line.startswith("WROTE "))
    return len(stems), wrote


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--client", type=Path, required=True, help="Lineage II client root (contains Textures/)")
    ap.add_argument("--jar", type=Path, required=True)
    ap.add_argument("--java", default="java")
    ap.add_argument("--out", type=Path, required=True, help="Per-package subdirs of exported PNGs")
    ap.add_argument("--dry-run", action="store_true")
    args = ap.parse_args(argv)

    collect_missing = _load_collect_missing()
    grouped = group_by_package(collect_missing())
    if not grouped:
        print("export_world_shader_missing_diffuses: nothing missing")
        return 0

    export_java = REPO / "tools/interlude/ExportNamedTextures.java"
    total_want = 0
    total_wrote = 0
    for package in sorted(grouped):
        stems = grouped[package]
        utx = utx_path(args.client.expanduser().resolve(), package)
        pkg_out = args.out / package
        want, wrote = export_package(
            args.java, args.jar.expanduser().resolve(), export_java, utx, stems, pkg_out, args.dry_run
        )
        total_want += want
        total_wrote += wrote
        if not args.dry_run and wrote < want:
            print(
                f"WARN {package}: exported {wrote}/{want} textures from {utx.name}",
                file=sys.stderr,
            )
    print(f"export_world_shader_missing_diffuses: {total_wrote}/{total_want} PNGs under {args.out}")
    if not args.dry_run and total_wrote < total_want:
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())