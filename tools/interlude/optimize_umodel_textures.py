#!/usr/bin/env python3
"""Downscale umodel-exported PNG/TGA under an export tree (in place).

Run after umodel -export and before import_npc_materials / import_race_armor so boss
packages (e.g. LineageMonstersTex2 valakas_t00_sp at 2048–4096) stay within git/LFS
and ImportPolicy limits.

  python3 tools/interlude/optimize_umodel_textures.py .work/monster-export --max-edge 2048
  python3 tools/interlude/optimize_umodel_textures.py .work/monster-export --check
"""
from __future__ import annotations

import argparse
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(REPO / "scripts" / "lib"))

from texture_export_optimize import (  # noqa: E402
    DEFAULT_MAX_EDGE,
    DEFAULT_MAX_FILE_BYTES,
    optimize_image_file,
    walk_optimize,
)


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("root", type=Path, nargs="+", help="umodel export root(s)")
    ap.add_argument("--max-edge", type=int, default=DEFAULT_MAX_EDGE)
    ap.add_argument("--max-file-mib", type=float, default=DEFAULT_MAX_FILE_BYTES / (1024 * 1024))
    ap.add_argument("--check", action="store_true", help="report oversize files only; do not write")
    args = ap.parse_args()

    max_file = int(args.max_file_mib * 1024 * 1024)
    problems: list[str] = []
    optimized = 0

    for root in args.root:
        root = root.expanduser().resolve()
        if not root.is_dir():
            problems.append(f"not a directory: {root}")
            continue
        for path in sorted(root.rglob("*")):
            if not path.is_file() or path.suffix.lower() not in {".png", ".tga", ".tif", ".tiff", ".bmp"}:
                continue
            size_b = path.stat().st_size
            from texture_export_optimize import image_dimensions  # noqa: PLC0415

            dims = image_dimensions(path)
            long_edge = max(dims) if dims else 0
            if dims and max(dims) > args.max_edge:
                problems.append(f"{path}: {dims[0]}x{dims[1]} > max-edge {args.max_edge}")
            if size_b > max_file:
                problems.append(f"{path}: {size_b} bytes > limit {max_file}")
            if args.check:
                continue
            res = optimize_image_file(path, max_edge=args.max_edge)
            if res.changed:
                optimized += 1
                print(
                    f"optimized {res.path}: {res.before_size[0]}x{res.before_size[1]} "
                    f"{res.before_bytes} -> {res.after_size[0]}x{res.after_size[1]} {res.after_bytes}"
                )

    if problems:
        print(f"FAIL: {len(problems)} oversize texture(s)", file=sys.stderr)
        for line in problems[:50]:
            print(line, file=sys.stderr)
        if len(problems) > 50:
            print(f"... and {len(problems) - 50} more", file=sys.stderr)
        return 1

    if args.check:
        print(f"OK: export tree(s) within max-edge {args.max_edge} and {args.max_file_mib:.0f} MiB/file")
    else:
        print(f"OK: optimized {optimized} file(s)")
    return 0


if __name__ == "__main__":
    sys.exit(main())