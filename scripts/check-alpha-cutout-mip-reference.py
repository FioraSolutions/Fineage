#!/usr/bin/env python3
"""CI guard: cutout textures must carry AlphaRef/255 in committed .meta mip settings."""

from __future__ import annotations

import re
import sys
from pathlib import Path

_REPO = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(_REPO / "scripts" / "lib"))

from asset_import_policy import L2_UNITY, degenerate_mip_coverage, mip_alpha_reference  # noqa: E402
from l2_alpha_test_reference_index import iter_cutout_texture_asset_paths, preserves_coverage  # noqa: E402

_TOLERANCE = 1e-5


def _read_preserve(text: str) -> int | None:
    m = re.search(r"^    mipMapsPreserveCoverage: (\d+)\s*$", text, re.MULTILINE)
    return int(m.group(1)) if m else None


def main() -> int:
    errors: list[str] = []
    checked = 0
    for asset_path, want_ref in iter_cutout_texture_asset_paths():
        checked += 1
        png_path = L2_UNITY / asset_path
        meta_path = Path(str(png_path) + ".meta")
        if not meta_path.is_file():
            errors.append(f"missing meta for cutout texture {asset_path}")
            continue
        text = meta_path.read_text(encoding="utf-8")
        meta_ref = mip_alpha_reference(text)
        if meta_ref is None:
            errors.append(f"{asset_path}: cutout texture meta has no alphaTestReferenceValue")
            continue
        if abs(meta_ref - want_ref) > _TOLERANCE:
            errors.append(
                f"{asset_path}: alphaTestReferenceValue {meta_ref} != AlphaRef/255 ({want_ref})"
            )
        want_cov = 1 if preserves_coverage(want_ref) else 0
        cov = _read_preserve(text)
        if cov != want_cov:
            errors.append(
                f"{asset_path}: mipMapsPreserveCoverage {cov} expected {want_cov} for AlphaRef {want_ref * 255:.0f}"
            )
        if degenerate_mip_coverage(text):
            errors.append(f"{asset_path}: degenerate mip coverage (preserve 1 with reference 0)")

    if checked == 0:
        errors.append("L2AlphaTestReferenceIndex: no cutout textures resolved from committed props")

    if errors:
        print("alpha cutout mip reference:", file=sys.stderr)
        for line in errors[:50]:
            print(f"  {line}", file=sys.stderr)
        if len(errors) > 50:
            print(f"  ... and {len(errors) - 50} more", file=sys.stderr)
        return 1

    print(f"alpha cutout mip reference: ok ({checked} textures)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())