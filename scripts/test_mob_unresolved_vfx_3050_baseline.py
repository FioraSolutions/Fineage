#!/usr/bin/env python3
"""#3050 mob unresolved VFX ratchet helpers (allowlist shrink-only + degenerate H5 emitter audit)."""

from __future__ import annotations

import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ALLOWLIST = ROOT / "l2-unity/docs/interlude-ref/skills/mob-unresolved-vfx-allowlist.tsv"
H5_PLACEMENT = ROOT / "l2-unity/docs/interlude-ref/skill-effects-h5-placement.tsv"
LINEAGEEFFECT_CLASSES = ROOT / "l2-unity/docs/interlude-ref/scripts/lineageeffect.classes.txt"
SKILLGRP = ROOT / "l2-unity/docs/interlude-ref/dats/skillgrp.tsv"
SKILL_EFFECT_PLACEMENT = ROOT / "l2-unity/docs/interlude-ref/skills/skill-effect-placement.tsv"
VISUAL_TABLE = (
    ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/SkillVisual/skill-visual-table.txt"
)

MOB_UNRESOLVED_COUNT = 164
ALLOWLIST_SKILL_COUNT = 4
MOB_READY_BASELINE = 160


def load_allowlist_skill_ids() -> set[int]:
    ids: set[int] = set()
    for line in ALLOWLIST.read_text(encoding="utf-8").splitlines():
        if line.startswith("#") or line.startswith("skill_id"):
            continue
        if not line.strip():
            continue
        ids.add(int(line.split("\t")[0]))
    return ids


def load_mob_unresolved_skill_ids() -> set[int]:
    ids: set[int] = set()
    for line in VISUAL_TABLE.read_text(encoding="utf-8").splitlines():
        if line.startswith("skill_id"):
            continue
        cols = line.split("\t")
        if len(cols) < 2 or cols[1] != "unresolved":
            continue
        sid = int(cols[0])
        if sid >= 4000:
            ids.add(sid)
    return ids


def h5_rows_for_class(skill_class: str) -> list[dict[str, str]]:
    header = H5_PLACEMENT.read_text(encoding="utf-8").splitlines()[0].split("\t")
    col = {name: i for i, name in enumerate(header)}
    rows: list[dict[str, str]] = []
    for line in H5_PLACEMENT.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        cols = line.split("\t")
        cls = cols[col["class"]].strip() if col["class"] < len(cols) else ""
        if cls != skill_class:
            continue
        phase = cols[col["phase"]].strip().lower() if col["phase"] < len(cols) else ""
        if not phase:
            continue
        rows.append(
            {
                "skill_id": cols[col["skill_id"]].strip() if col["skill_id"] < len(cols) else "",
                "phase": phase,
                "effect_class": cols[col["effect_class"]].strip() if col["effect_class"] < len(cols) else "",
                "etc_effect": cols[col["etc_effect"]].strip() if col["etc_effect"] < len(cols) else "",
                "b_change_hand": cols[col["b_change_hand"]].strip() if col["b_change_hand"] < len(cols) else "",
                "effect_super": cols[col["effect_super"]].strip() if col["effect_super"] < len(cols) else "",
                "serialized_props": cols[col["serialized_props"]].strip()
                if col["serialized_props"] < len(cols)
                else "",
            }
        )
    return rows


def is_degenerate_h5_emitter_row(row: dict[str, str]) -> bool:
    if row["effect_class"]:
        return False
    if row["etc_effect"] or row["b_change_hand"] or row["effect_super"] or row["serialized_props"]:
        return False
    return True


GROUP_E_ALLOWLIST = {4584, 4656, 4776}
GROUP_F_ALLOWLIST = {4159}
SKILL_4144_REF_VISUAL = 4614
SKILL_4144_IL_VISUAL = "skill.mm.4143"


def load_lineageeffect_class_stems() -> set[str]:
    stems: set[str] = set()
    for line in LINEAGEEFFECT_CLASSES.read_text(encoding="utf-8").splitlines():
        stem = line.strip().lower()
        if stem and not stem.startswith("#"):
            stems.add(stem)
    return stems


def skillgrp_desc_lv1(skill_id: int) -> str:
    header = SKILLGRP.read_text(encoding="utf-8").splitlines()[0].split("\t")
    col = {name: i for i, name in enumerate(header)}
    for line in SKILLGRP.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        cols = line.split("\t")
        if int(cols[col["skill_id"]]) != skill_id:
            continue
        if int(cols[col["skill_level"]]) != 1:
            continue
        return cols[col["desc"]].strip()
    return ""


def has_skill_usk_visual(visual_key: str) -> bool:
    header = SKILL_EFFECT_PLACEMENT.read_text(encoding="utf-8").splitlines()[0].split("\t")
    col = {name: i for i, name in enumerate(header)}
    needle = visual_key.strip().lower()
    for line in SKILL_EFFECT_PLACEMENT.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        cols = line.split("\t")
        key = cols[col["visual_key"]].strip().lower() if "visual_key" in col else ""
        if key == needle:
            return True
    return False


class MobUnresolvedVfx3050BaselineTests(unittest.TestCase):
    def test_mob_unresolved_and_allowlist_counts(self) -> None:
        mob = load_mob_unresolved_skill_ids()
        allow = load_allowlist_skill_ids()
        self.assertEqual(MOB_UNRESOLVED_COUNT, len(mob))
        self.assertEqual(ALLOWLIST_SKILL_COUNT, len(allow))
        self.assertEqual(MOB_READY_BASELINE, len(mob) - len(allow))

    def test_skill_5006_not_on_allowlist(self) -> None:
        self.assertNotIn(5006, load_allowlist_skill_ids())

    def test_l2_5006_skill_h5_placement_is_placeholder_only(self) -> None:
        rows = h5_rows_for_class("l2_5006_skill")
        self.assertEqual(1, len(rows))
        row = rows[0]
        self.assertEqual("5006", row["skill_id"])
        self.assertEqual("casting", row["phase"])
        self.assertTrue(is_degenerate_h5_emitter_row(row))

    def test_skill_4144_interlude_retail_chain_skill_visual_effect_to_skill_mm_4143(self) -> None:
        ref_desc = skillgrp_desc_lv1(SKILL_4144_REF_VISUAL)
        self.assertEqual(SKILL_4144_IL_VISUAL, ref_desc)
        self.assertTrue(has_skill_usk_visual(SKILL_4144_IL_VISUAL))
        self.assertNotIn(4144, load_allowlist_skill_ids())

    def test_group_E_allowlist_effect_classes_absent_from_interlude_lineageeffect_u(self) -> None:
        il_stems = load_lineageeffect_class_stems()
        allow = load_allowlist_skill_ids()
        self.assertEqual(GROUP_E_ALLOWLIST, allow - GROUP_F_ALLOWLIST)
        missing: dict[int, set[str]] = {
            4584: {"s_u099_rapier_ca_a"},
            4656: {"s_u820_magic_cs", "s_u820_magic_fl", "s_u820_magic_long_ca", "s_u820_magic_ta"},
            4776: {"s_u215_ca", "s_u215_ca_sp"},
        }
        for skill_id, stems in missing.items():
            self.assertIn(skill_id, allow)
            for stem in stems:
                self.assertNotIn(stem.lower(), il_stems, f"skill {skill_id} stem {stem}")


if __name__ == "__main__":
    unittest.main()