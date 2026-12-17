#!/usr/bin/env python3
"""Resolve a map import index to package.group.Object using the import outer chain."""
from __future__ import annotations


def imports_by_index(imports: list[dict]) -> dict[int, dict]:
    by_idx: dict[int, dict] = {}
    for row in imports:
        i = int(row["import_index"])
        if i in by_idx:
            raise ValueError(
                f"duplicate import_index {i}: {by_idx[i].get('object_name')!r} vs {row.get('object_name')!r}"
            )
        by_idx[i] = row
    return by_idx


def normalize_package_folder(name: str) -> str:
    if name == "L2_Skies":
        return "l2_skies"
    return name


def qualified_import_ref(imports: list[dict], index: int) -> str:
    if index == 0:
        raise ValueError("object index 0 is none")
    if index > 0:
        raise ValueError(f"positive export index {index} is not an import qualification")

    by_idx = imports_by_index(imports)
    imp_idx = -index - 1
    if imp_idx not in by_idx:
        raise ValueError(f"import index {index} (slot {imp_idx}) missing from dump imports")

    parts: list[str] = []
    current = by_idx[imp_idx]
    for _ in range(32):
        parts.insert(0, current["object_name"])
        if "package_index" not in current:
            raise ValueError(
                f"import[{current.get('import_index')}] {current.get('object_name')!r} "
                "missing package_index"
            )
        pkg_i = int(current["package_index"])
        if pkg_i == 0:
            break
        if pkg_i > 0:
            raise ValueError(f"import outer {pkg_i} is an export, not an import")
        outer_idx = -pkg_i - 1
        if outer_idx not in by_idx:
            raise ValueError(
                f"import outer index {pkg_i} missing while qualifying {current.get('object_name')}"
            )
        current = by_idx[outer_idx]
    else:
        raise ValueError(f"import outer chain too deep for index {index}")

    if not parts:
        raise ValueError(f"empty qualification for import index {index}")

    parts[0] = normalize_package_folder(parts[0])
    return ".".join(parts)


def assert_qualified_matches(prop: dict, imports: list[dict], index: int) -> str:
    """Single source of truth: outer chain from import index; optional dump field must match."""
    computed = qualified_import_ref(imports, index)
    qref = prop.get("qualified_ref")
    if qref is not None and str(qref) != computed:
        raise ValueError(f"qualified_ref {qref!r} != import outer chain {computed!r}")
    return computed