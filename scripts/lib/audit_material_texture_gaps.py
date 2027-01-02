"""Helpers for audit_world_tiles material_texture gaps (Texture-class slots missing committed assets)."""
from __future__ import annotations

import re
from pathlib import Path

_MATERIAL_TEXTURE_LINE = re.compile(
    r"^material_texture\t[^\t]+\t[^:]+:slot\d+:(Texture):([^\s]+)$"
)


def parse_ue_texture_reference(ue_ref: str) -> tuple[str, str] | None:
    """Return (package, texture_stem) for ``Pkg.Name`` or grouped ``Pkg.grp.name`` refs."""
    if "." not in ue_ref:
        return None
    segments = ue_ref.split(".")
    return segments[0], segments[-1]


def texture_stems_from_baseline(
    baseline_text: str,
    *,
    package: str | None = None,
) -> dict[str, set[str]]:
    """package_lower -> set of texture short names referenced as Texture-class mesh slots."""
    want_pkg = package.lower() if package else None
    out: dict[str, set[str]] = {}
    for raw in baseline_text.splitlines():
        m = _MATERIAL_TEXTURE_LINE.match(raw.strip())
        if not m:
            continue
        parsed = parse_ue_texture_reference(m.group(2))
        if parsed is None:
            continue
        pkg, stem = parsed
        pkg_l = pkg.lower()
        if want_pkg is not None and pkg_l != want_pkg:
            continue
        out.setdefault(pkg_l, set()).add(stem)
    return out


def missing_texture_pngs(
    stems_by_package: dict[str, set[str]],
    *,
    textures_root: Path,
) -> dict[str, set[str]]:
    """Stems still absent as <textures_root>/<pkgDir>/<stem>.png (case-insensitive pkg dir)."""
    missing: dict[str, set[str]] = {}
    pkg_dirs = {child.name.lower(): child for child in textures_root.iterdir() if child.is_dir()}
    for pkg_l, stems in stems_by_package.items():
        pkg_dir = pkg_dirs.get(pkg_l)
        if pkg_dir is None:
            missing[pkg_l] = set(stems)
            continue
        absent = {s for s in stems if not (pkg_dir / f"{s}.png").is_file()}
        if absent:
            missing[pkg_l] = absent
    return missing