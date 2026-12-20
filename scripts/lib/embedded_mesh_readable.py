"""Embedded Mesh YAML inside .asset files — Read/Write policy (#2418 phase 2)."""

from __future__ import annotations

import fnmatch
import re
from dataclasses import dataclass
from pathlib import Path
from typing import Any, Iterator

from asset_import_policy import L2_UNITY, load_rules, posix_path


@dataclass(frozen=True)
class EmbeddedMeshReadableExpectation:
    readable: bool
    rule_id: str
    reason: str


def _match_globs(asset_path: str, includes: list[str], excludes: list[str] | None) -> bool:
    if not any(fnmatch.fnmatch(asset_path, pattern) for pattern in includes):
        return False
    for pattern in excludes or []:
        if fnmatch.fnmatch(asset_path, pattern):
            return False
    return True


def embedded_mesh_policy(rules: dict[str, Any] | None = None) -> dict[str, Any]:
    rules = rules or load_rules()
    policy = rules.get("embeddedMeshReadable")
    if not policy:
        raise ValueError("asset-import-rules.json missing embeddedMeshReadable")
    return policy


def embedded_mesh_readable_expectation(
    asset_path: str, rules: dict[str, Any] | None = None
) -> EmbeddedMeshReadableExpectation | None:
    """Return expected m_IsReadable for Mesh documents in this .asset, or None if out of policy scope."""
    rules = rules or load_rules()
    policy = embedded_mesh_policy(rules)
    rel = posix_path(asset_path) if not asset_path.startswith("Assets/") else asset_path

    for entry in policy.get("allowReadableGlobs") or []:
        if _match_globs(rel, entry["pathGlobs"], entry.get("excludePathGlobs")):
            return EmbeddedMeshReadableExpectation(
                readable=True,
                rule_id=entry.get("id", "allow-readable"),
                reason=entry.get("reason", ""),
            )

    for entry in policy.get("readableOffGlobs") or []:
        if _match_globs(rel, entry["pathGlobs"], entry.get("excludePathGlobs")):
            return EmbeddedMeshReadableExpectation(
                readable=False,
                rule_id=entry.get("id", "readable-off"),
                reason=entry.get("reason", ""),
            )

    return None


def iter_embedded_mesh_policy_assets(rules: dict[str, Any] | None = None) -> Iterator[Path]:
    rules = rules or load_rules()
    unity_root = L2_UNITY.resolve()
    assets_root = unity_root / "Assets"
    for path in assets_root.rglob("*.asset"):
        path = path.resolve()
        try:
            rel = posix_path(path)
        except ValueError:
            continue
        if embedded_mesh_readable_expectation(rel, rules) is not None:
            yield path


def asset_contains_mesh_document(text: str) -> bool:
    return bool(re.search(r"^--- !u!43\b", text, re.MULTILINE))


def mesh_readable_values_in_asset(text: str) -> list[int]:
    values: list[int] = []
    in_mesh = False
    for line in text.splitlines():
        if line.startswith("--- !u!43"):
            in_mesh = True
            continue
        if line.startswith("--- !u!") and not line.startswith("--- !u!43"):
            in_mesh = False
            continue
        if in_mesh and line.startswith("  m_IsReadable:"):
            values.append(int(line.split(":", 1)[1].strip()))
    return values


def apply_embedded_mesh_readable(text: str, readable: bool) -> str:
    """Rewrite m_IsReadable only inside Unity Mesh (!u!43) YAML documents."""
    out: list[str] = []
    in_mesh = False
    for line in text.splitlines(keepends=True):
        if line.startswith("--- !u!43"):
            in_mesh = True
        elif line.startswith("--- !u!") and not line.startswith("--- !u!43"):
            in_mesh = False
        if in_mesh and line.startswith("  m_IsReadable:"):
            line = f"  m_IsReadable: {1 if readable else 0}\n"
        out.append(line)
    return "".join(out)


def embedded_mesh_asset_matches(text: str, expectation: EmbeddedMeshReadableExpectation) -> bool:
    if not asset_contains_mesh_document(text):
        return True
    want = 1 if expectation.readable else 0
    values = mesh_readable_values_in_asset(text)
    return all(value == want for value in values)