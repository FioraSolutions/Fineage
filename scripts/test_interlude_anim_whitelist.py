#!/usr/bin/env python3
"""Unit tests for scripts/interlude-anim-whitelist.py (no Unity)."""
from __future__ import annotations

import importlib.util
from pathlib import Path

_ROOT = Path(__file__).resolve().parents[1]
_SPEC = importlib.util.spec_from_file_location(
    "interlude_anim_whitelist", _ROOT / "scripts/interlude-anim-whitelist.py"
)
w = importlib.util.module_from_spec(_SPEC)
assert _SPEC.loader is not None
_SPEC.loader.exec_module(w)


def test_nested_e_guard_morc_run_bow_sequence():
    stem = "e_guard_MOrc_m00.ao_e_guard_MOrc_m00.ao_ao_Run_Bow"
    mesh = w.clip_mesh_stem(stem)
    take = w.try_resources_take_suffix(mesh, stem)
    seq = w.anim_tween_sequence_from_shipped_clip(stem, take)
    assert seq == "Run_Bow"
    assert take == "e_guard_MOrc_m00.ao_ao_Run_Bow"


def test_trader_walk_uses_double_ao_prefix_not_triple():
    stem = "a_trader_FDarkelf_m00.ao_a_trader_FDarkElf_m00.ao_Walk_1HS"
    mesh = w.clip_mesh_stem(stem)
    take = w.try_resources_take_suffix(mesh, stem)
    seq = w.anim_tween_sequence_from_shipped_clip(stem, take)
    assert seq == "Walk_1HS"
    assert take == "a_trader_FDarkElf_m00.ao_Walk_1HS"


def test_young_fox_wait_maps_to_fox_anim_mesh():
    tween = w.load_anim_tween_sequences()
    mesh_by_lower = {m.lower(): m for m in tween}
    skel_map = w.load_skeletal_mesh_animation_map()
    stem = "young_fox_m00.ao_Wait"
    mesh = w.clip_mesh_stem(stem)
    take = w.try_resources_take_suffix(mesh, stem)
    seq = w.anim_tween_sequence_from_shipped_clip(stem, take)
    assert seq == "Wait"
    mesh_anim = w.resolve_creature_mesh_animation(mesh, stem, skel_map, mesh_by_lower)
    assert mesh_anim == "Fox_anim"


if __name__ == "__main__":
    test_nested_e_guard_morc_run_bow_sequence()
    test_trader_walk_uses_double_ao_prefix_not_triple()
    test_young_fox_wait_maps_to_fox_anim_mesh()
    print("test_interlude_anim_whitelist OK")