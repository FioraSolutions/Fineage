#!/usr/bin/env python3
"""Committed tree bark materials must bind _BaseMap to the package diffuse PNG guid (#3555)."""
from __future__ import annotations

import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
LIB = ROOT / "scripts" / "lib"
if str(LIB) not in sys.path:
    sys.path.insert(0, str(LIB))

import tree_bark_material_albedo as tba  # noqa: E402


def self_test() -> None:
    png = tba.TEX_ROOT / "gludio_tree_t" / "gludio_tree6_bark1.png"
    mat = tba.TEX_ROOT / "gludio_tree_t" / "Materials" / "gludio_tree6_bark1.mat"
    assert png.is_file() and mat.is_file()
    want = tba.png_guid(png)
    assert want is not None
    # After --fix in CI/repo, mat guid must match; self-test only checks helpers parse.
    _ = tba.mat_base_map_guid(mat)
    print("check-tree-bark-material-albedo: self-test ok")


def main() -> int:
    if len(sys.argv) > 1 and sys.argv[1] == "--self-test":
        self_test()
        return 0
    do_fix = "--fix" in sys.argv
    mismatches = tba.find_mismatches()
    if not mismatches and not do_fix:
        print("check-tree-bark-material-albedo: ok")
        return 0

    patched = 0
    errors: list[str] = []
    for row in mismatches:
        rel = row.mat_path.relative_to(ROOT).as_posix()
        if do_fix and row.png_guid:
            if tba.patch_mat_albedo_guids(row.mat_path, row.png_guid):
                patched += 1
                print(f"patched {rel} -> {row.png_guid}")
            fork = tba.mirror_static_mesh_fork_for(row.mat_path)
            if fork and tba.patch_mat_albedo_guids(fork, row.png_guid):
                patched += 1
                print(f"patched fork {fork.relative_to(ROOT).as_posix()}")
        else:
            errors.append(
                f"{rel}: _BaseMap guid {row.mat_guid} != diffuse {row.png_guid} ({row.png_path})"
            )

    if do_fix:
        remaining = tba.find_mismatches()
        if remaining:
            for row in remaining[:20]:
                errors.append(
                    f"still mismatched {row.mat_path.relative_to(ROOT)}"
                )
        print(
            f"check-tree-bark-material-albedo: patched={patched} remaining={len(remaining)}"
        )
        return 1 if remaining else 0

    print(f"check-tree-bark-material-albedo: {len(errors)} mismatch(es)", file=sys.stderr)
    for e in errors[:40]:
        print("  " + e, file=sys.stderr)
    if len(errors) > 40:
        print(f"  ... and {len(errors) - 40} more", file=sys.stderr)
    return 1


if __name__ == "__main__":
    raise SystemExit(main())