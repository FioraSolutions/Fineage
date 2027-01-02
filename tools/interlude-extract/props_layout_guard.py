#!/usr/bin/env python3
"""Skip or remove umodel flat material paths when a group-qualified props file is committed."""
from __future__ import annotations

from pathlib import Path

MATERIAL_CLASS_FOLDERS = frozenset(
    {
        "Shader",
        "TexPanner",
        "TexOscillator",
        "TexRotator",
        "TexScaler",
        "Combiner",
        "FinalBlend",
        "TexEnvMap",
    }
)


def is_flat_material_export_rel(rel: Path) -> bool:
    return len(rel.parts) == 2 and rel.parts[0] in MATERIAL_CLASS_FOLDERS


def grouped_committed_sibling(class_dir: Path, filename: str) -> Path | None:
    """Return Shader/<group>/<filename> when it exists; None when this is not a flat duplicate case."""
    if not class_dir.is_dir():
        return None
    for child in class_dir.iterdir():
        if child.is_dir() and (child / filename).is_file():
            return child / filename
    return None


def flat_export_has_grouped_committed(dest_pkg_dir: Path, rel: Path) -> bool:
    if not is_flat_material_export_rel(rel):
        return False
    return grouped_committed_sibling(dest_pkg_dir / rel.parts[0], rel.name) is not None


def remove_props_file(dest: Path) -> None:
    meta = Path(str(dest) + ".meta")
    if dest.is_file():
        dest.unlink()
    if meta.is_file():
        meta.unlink()


def grouped_props_for_flat(dest_pkg_dir: Path, rel: Path) -> Path | None:
    """Path to the group-qualified props file that supersedes a flat layout, if any."""
    if not is_flat_material_export_rel(rel):
        return None
    return grouped_committed_sibling(dest_pkg_dir / rel.parts[0], rel.name)


def flat_duplicate_contents_match(dest_pkg_dir: Path, rel: Path) -> tuple[bool, str | None]:
    """True when flat and grouped props are byte-identical (safe to drop the flat copy)."""
    grouped = grouped_props_for_flat(dest_pkg_dir, rel)
    if grouped is None:
        return False, None
    flat = dest_pkg_dir / rel
    if not flat.is_file():
        return True, None
    flat_bytes = flat.read_bytes()
    grouped_bytes = grouped.read_bytes()
    if flat_bytes == grouped_bytes:
        return True, None
    return False, (
        f"flat props {flat} differs from grouped canonical {grouped}; "
        "will not delete committed material data (fix export sync or qualify the path)"
    )


def prune_flat_duplicate_if_grouped(dest_pkg_dir: Path, rel: Path, *, fail_on_mismatch: bool = True) -> bool:
    """Drop a stale flat props file when group-qualified props are already committed and identical."""
    grouped = grouped_props_for_flat(dest_pkg_dir, rel)
    if grouped is None:
        return False
    flat = dest_pkg_dir / rel
    if not flat.is_file():
        return False
    ok, err = flat_duplicate_contents_match(dest_pkg_dir, rel)
    if not ok:
        if fail_on_mismatch:
            raise SystemExit(f"ERROR props layout guard: {err}")
        return False
    remove_props_file(flat)
    return True


def repo_package_dir(dest_root: Path, export_package: str) -> Path:
    """Resolve the committed folder for a package (case-insensitive)."""
    if not dest_root.is_dir():
        return dest_root / export_package
    want = export_package.lower()
    for child in dest_root.iterdir():
        if child.is_dir() and child.name.lower() == want:
            return child
    return dest_root / export_package


def prune_all_flat_duplicates_under(resources_data: Path) -> int:
    """Remove every flat Shader/… props file that duplicates Shader/<group>/…."""
    removed = 0
    for root_name in ("Textures", "StaticMeshes"):
        root = resources_data / root_name
        if not root.is_dir():
            continue
        for pkg_dir in root.iterdir():
            if not pkg_dir.is_dir():
                continue
            for class_name in MATERIAL_CLASS_FOLDERS:
                class_dir = pkg_dir / class_name
                if not class_dir.is_dir():
                    continue
                for props in class_dir.glob("*.props.txt"):
                    rel = Path(class_name) / props.name
                    if prune_flat_duplicate_if_grouped(pkg_dir, rel):
                        removed += 1
    return removed