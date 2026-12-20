#!/usr/bin/env python3
"""Unit tests for embedded Mesh m_IsReadable policy (#2418 phase 2)."""

from __future__ import annotations

import sys
from pathlib import Path

_REPO = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(_REPO / "scripts" / "lib"))

from asset_import_policy import load_rules  # noqa: E402
from embedded_mesh_readable import (  # noqa: E402
    apply_embedded_mesh_readable,
    embedded_mesh_readable_expectation,
    mesh_readable_values_in_asset,
)


def test_solid_collider_cache_readable_off() -> None:
    rules = load_rules()
    asset = "Assets/Resources/Data/Meta/StaticMeshSolidColliders/deadbeef_solid.asset"
    exp = embedded_mesh_readable_expectation(asset, rules)
    assert exp is not None and exp.readable is False


def test_sh2_frame_bank_excluded_from_effects_readable_off() -> None:
    rules = load_rules()
    asset = "Assets/Resources/Data/StaticMeshes/LineageEffectsStaticmeshes/sh2_frames/sh2_frame_positions.asset"
    assert embedded_mesh_readable_expectation(asset, rules) is None


def test_apply_only_touches_mesh_documents() -> None:
    sample = (
        "%YAML 1.1\n"
        "--- !u!28 &1\n"
        "Texture2D:\n"
        "  m_IsReadable: 1\n"
        "--- !u!43 &2\n"
        "Mesh:\n"
        "  m_IsReadable: 1\n"
    )
    updated = apply_embedded_mesh_readable(sample, False)
    assert "Texture2D:\n  m_IsReadable: 1" in updated.replace("\r\n", "\n")
    assert mesh_readable_values_in_asset(updated) == [0]


if __name__ == "__main__":
    test_solid_collider_cache_readable_off()
    test_sh2_frame_bank_excluded_from_effects_readable_off()
    test_apply_only_touches_mesh_documents()
    print("test_embedded_mesh_readable OK")