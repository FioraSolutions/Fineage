#!/usr/bin/env python3
"""Skip or remove umodel flat material paths when a group-qualified props file is committed."""
from __future__ import annotations

import sys
from functools import lru_cache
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


_REPO = Path(__file__).resolve().parents[2]


@lru_cache(maxsize=1)
def _ref_catalog():
    _EXTRACT = Path(__file__).resolve().parent
    if str(_EXTRACT) not in sys.path:
        sys.path.insert(0, str(_EXTRACT))
    from material_props import PropsRefCatalog  # noqa: WPS433

    index = _REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/ue2-props-index.tsv"
    return PropsRefCatalog.load(index)


def canonical_props_text(owner_package: str, text: str) -> tuple[str | None, str | None]:
    """Qualify object refs in props text for comparison. None text means unresolvable ambiguity."""
    try:
        cat = _ref_catalog()
        body, _ = cat.qualify_props_text(owner_package, text)
        return body, None
    except (SystemExit, ValueError) as exc:
        return None, str(exc)


def props_texts_materially_equal(owner_package: str, left: str, right: str) -> tuple[bool, str | None]:
    """True when two props bodies differ only by in-package reference qualification."""
    from props_umodel_loss import overlay_umodel_none_loss  # noqa: WPS433

    left_merged = overlay_umodel_none_loss(left, right)
    right_merged = overlay_umodel_none_loss(right, left)
    left_canon, left_err = canonical_props_text(owner_package, left_merged)
    right_canon, right_err = canonical_props_text(owner_package, right_merged)
    if left_err or right_err:
        bits = []
        if left_err:
            bits.append(f"left: {left_err}")
        if right_err:
            bits.append(f"right: {right_err}")
        return False, "cannot canonicalize props references (" + "; ".join(bits) + ")"
    assert left_canon is not None and right_canon is not None
    if left_canon == right_canon:
        return True, None
    return False, "qualified props bodies differ"


def flat_duplicate_contents_match(dest_pkg_dir: Path, rel: Path) -> tuple[bool, str | None]:
    """True when flat and grouped props are the same material (safe to drop the flat copy)."""
    grouped = grouped_props_for_flat(dest_pkg_dir, rel)
    if grouped is None:
        return False, None
    flat = dest_pkg_dir / rel
    if not flat.is_file():
        return True, None
    flat_text = flat.read_text(encoding="utf-8", errors="replace")
    grouped_text = grouped.read_text(encoding="utf-8", errors="replace")
    if flat.read_bytes() == grouped.read_bytes():
        return True, None
    owner = dest_pkg_dir.name
    ok, err = props_texts_materially_equal(owner, flat_text, grouped_text)
    if ok:
        return True, None
    return False, (
        f"flat props {flat} differs from grouped canonical {grouped}; "
        f"{err}; will not delete committed material data (fix export sync or qualify the path)"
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


def iter_flat_grouped_pairs(resources_data: Path):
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
                    grouped = grouped_props_for_flat(pkg_dir, rel)
                    if grouped is not None:
                        yield pkg_dir, rel, props, grouped


def check_flat_duplicates_under(resources_data: Path) -> list[str]:
    """Read-only: report flat layout duplicates (stale flat or mismatched bodies)."""
    errors: list[str] = []
    for pkg_dir, rel, flat, grouped in iter_flat_grouped_pairs(resources_data):
        ok, err = flat_duplicate_contents_match(pkg_dir, rel)
        if not ok:
            errors.append(f"ERROR props layout guard: {err}")
        else:
            errors.append(
                f"ERROR props layout guard: stale flat props {flat} duplicates grouped {grouped}; "
                "prune the flat copy (build_ue2_props_index without --check)"
            )
    return errors


def prune_all_flat_duplicates_under(resources_data: Path) -> int:
    """Remove every flat Shader/… props file that duplicates Shader/<group>/…."""
    removed = 0
    for pkg_dir, rel, _flat, _grouped in iter_flat_grouped_pairs(resources_data):
        if prune_flat_duplicate_if_grouped(pkg_dir, rel):
            removed += 1
    return removed


def skip_incoming_flat_export(
    dest_pkg_dir: Path,
    rel: Path,
    incoming: Path | None = None,
    *,
    fail_on_mismatch: bool = True,
    dry_run: bool = False,
) -> bool:
    """True when an incoming flat export should not be copied because grouped props are canonical."""
    if not flat_export_has_grouped_committed(dest_pkg_dir, rel):
        return False
    grouped = grouped_props_for_flat(dest_pkg_dir, rel)
    assert grouped is not None
    if incoming is not None and incoming.is_file():
        if incoming.read_bytes() == grouped.read_bytes():
            if not dry_run:
                prune_flat_duplicate_if_grouped(dest_pkg_dir, rel, fail_on_mismatch=fail_on_mismatch)
            return True
        inc_text = incoming.read_text(encoding="utf-8", errors="replace")
        grp_text = grouped.read_text(encoding="utf-8", errors="replace")
        owner = dest_pkg_dir.name
        ok, err = props_texts_materially_equal(owner, inc_text, grp_text)
        if not ok:
            msg = f"incoming flat export {incoming} disagrees with committed grouped {grouped}; {err}"
            if fail_on_mismatch:
                raise SystemExit(f"ERROR props layout guard: {msg}")
            return False
        if not dry_run:
            prune_flat_duplicate_if_grouped(dest_pkg_dir, rel, fail_on_mismatch=fail_on_mismatch)
        return True
    if not dry_run:
        prune_flat_duplicate_if_grouped(dest_pkg_dir, rel, fail_on_mismatch=fail_on_mismatch)
    return True