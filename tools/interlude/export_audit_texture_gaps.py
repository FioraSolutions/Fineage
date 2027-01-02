#!/usr/bin/env python3
"""Export retail Texture PNGs for audit_world_tiles material_texture gaps (Texture-class slots)."""
from __future__ import annotations

import argparse
import subprocess
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(REPO / "scripts" / "lib"))
from audit_material_texture_gaps import (  # noqa: E402
    missing_texture_pngs,
    texture_stems_from_baseline,
)

BASELINE = REPO / "scripts/world-tile-import-audit-baseline.txt"
TEX_ROOT = REPO / "l2-unity/Assets/Resources/Data/Textures"
EXPORT_JAVA = REPO / "tools/interlude/ExportNamedTextures.java"


def utx_path(client: Path, package: str) -> Path:
    tex = client / "Textures"
    want = f"{package}.utx"
    for f in tex.iterdir():
        if f.is_file() and f.name.lower() == want.lower():
            return f
    return tex / want


def repo_package_name(package_lower: str) -> str:
    for child in TEX_ROOT.iterdir():
        if child.is_dir() and child.name.lower() == package_lower:
            return child.name
    return package_lower


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--client", type=Path, required=True)
    ap.add_argument("--jar", type=Path, required=True)
    ap.add_argument("--java", default="java")
    ap.add_argument("--out", type=Path, required=True)
    ap.add_argument("--package", help="Only this texture package (e.g. Giran_Village_T)")
    ap.add_argument("--dry-run", action="store_true")
    args = ap.parse_args(argv)

    baseline_text = BASELINE.read_text(encoding="utf-8")
    stems_by_pkg = texture_stems_from_baseline(baseline_text, package=args.package)
    need = missing_texture_pngs(stems_by_pkg, textures_root=TEX_ROOT)
    if not need:
        print("export_audit_texture_gaps: no missing Texture-class PNGs for selection")
        return 0

    client = args.client.expanduser().resolve()
    jar = args.jar.expanduser().resolve()
    total_want = 0
    total_written = 0
    for pkg_l in sorted(need):
        repo_pkg = repo_package_name(pkg_l)
        stems = need[pkg_l]
        total_want += len(stems)
        utx = utx_path(client, repo_pkg)
        if not utx.is_file():
            raise SystemExit(f"ERROR missing retail utx: {utx}")
        out_dir = args.out / repo_pkg
        names = ",".join(sorted(stems))
        cmd = [args.java, "-cp", str(jar), str(EXPORT_JAVA), str(utx), str(out_dir), names]
        if args.dry_run:
            print(" ".join(cmd))
            continue
        out_dir.mkdir(parents=True, exist_ok=True)
        proc = subprocess.run(cmd, capture_output=True, text=True)
        sys.stdout.write(proc.stdout)
        if proc.returncode != 0:
            sys.stderr.write(proc.stderr)
            raise SystemExit(f"ExportNamedTextures failed for {utx.name}")
        total_written += sum(1 for line in proc.stdout.splitlines() if line.startswith("WROTE "))
    print(f"export_audit_texture_gaps: wrote {total_written} PNG(s) under {args.out}")
    if not args.dry_run and total_written < total_want:
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())