#!/usr/bin/env python3
"""Dion town (dion_sv_t / dion_v_tx) committed mats must bind albedo to live PNG .meta guids (#3542)."""
from __future__ import annotations

import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
LIB = ROOT / "scripts" / "lib"
if str(LIB) not in sys.path:
    sys.path.insert(0, str(LIB))

import committed_mat_albedo_guids as cma  # noqa: E402


def self_test() -> None:
    png = cma.TEX_ROOT / "dion_v_tx" / "di_tent02.png"
    mat = cma.TEX_ROOT / "dion_v_tx" / "Materials" / "di_tent02.mat"
    assert png.is_file() and mat.is_file()
    assert cma.png_guid(png) == cma.mat_base_map_guid(mat)
    props_mat = cma.TEX_ROOT / "dion_sv_t" / "Materials" / "di_s_roof_t.mat"
    roof = cma.TEX_ROOT / "dion_sv_t" / "di_s_roof.png"
    assert props_mat.is_file() and roof.is_file()
    assert cma.png_guid(roof) == cma.mat_base_map_guid(props_mat)
    print("check-dion-town-material-albedo: self-test ok")


def main() -> int:
    if len(sys.argv) > 1 and sys.argv[1] == "--self-test":
        self_test()
        return 0
    do_fix = "--fix" in sys.argv
    mismatches = cma.find_mismatches()
    if not mismatches and not do_fix:
        print("check-dion-town-material-albedo: ok")
        return 0

    patched = 0
    errors: list[str] = []
    for row in mismatches:
        rel = row.mat_path.relative_to(ROOT).as_posix()
        if do_fix and row.png_guid:
            if cma.patch_mat_albedo_guids(row.mat_path, row.png_guid):
                patched += 1
                print(f"patched {rel} -> {row.png_guid}")
        else:
            errors.append(
                f"{rel}: _BaseMap guid {row.mat_guid} != diffuse {row.png_guid} ({row.png_path})"
            )

    if do_fix:
        remaining = cma.find_mismatches()
        if remaining:
            for row in remaining[:20]:
                errors.append(f"still mismatched {row.mat_path.relative_to(ROOT)}")
        print(
            f"check-dion-town-material-albedo: patched={patched} remaining={len(remaining)}"
        )
        return 1 if remaining else 0

    print(f"check-dion-town-material-albedo: {len(errors)} mismatch(es)", file=sys.stderr)
    for e in errors[:40]:
        print("  " + e, file=sys.stderr)
    if len(errors) > 40:
        print(f"  ... and {len(errors) - 40} more", file=sys.stderr)
    return 1


if __name__ == "__main__":
    raise SystemExit(main())