#!/usr/bin/env python3
"""#3050 mob unresolved VFX ratchet helpers (allowlist shrink-only + degenerate H5 emitter audit)."""

from __future__ import annotations

import re
import subprocess
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ALLOWLIST = ROOT / "l2-unity/docs/interlude-ref/skills/mob-unresolved-vfx-allowlist.tsv"
H5_PLACEMENT = ROOT / "l2-unity/docs/interlude-ref/skill-effects-h5-placement.tsv"
LINEAGEEFFECT_CLASSES = ROOT / "l2-unity/docs/interlude-ref/scripts/lineageeffect.classes.txt"
SKILLGRP_TSV = ROOT / "l2-unity/docs/interlude-ref/dats/skillgrp.tsv"
SKILL_EFFECT_PLACEMENT = ROOT / "l2-unity/docs/interlude-ref/skills/skill-effect-placement.tsv"
SUPPLEMENT = ROOT / "l2-unity/docs/interlude-ref/dats/skillgrp-supplement.txt"
GEN_SUPPLEMENT = ROOT / "scripts/gen_skillgrp_supplement.py"
VISUAL_EFFECT_LV1 = re.compile(
    r"skill_id=(\d+)\s+skill_level=1\b.*?skill_visual_effect=\[(\d+)\]", re.DOTALL
)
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
    header = SKILLGRP_TSV.read_text(encoding="utf-8").splitlines()[0].split("\t")
    col = {name: i for i, name in enumerate(header)}
    for line in SKILLGRP_TSV.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        cols = line.split("\t")
        if int(cols[col["skill_id"]]) != skill_id:
            continue
        if int(cols[col["skill_level"]]) != 1:
            continue
        return cols[col["desc"]].strip()
    return ""


def skill_visual_effect_ref_lv1(skill_id: int) -> int | None:
    for line in SUPPLEMENT.read_text(encoding="utf-8").splitlines():
        m = VISUAL_EFFECT_LV1.search(line)
        if not m:
            continue
        if int(m.group(1)) == skill_id:
            return int(m.group(2))
    return None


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

    def test_skill_4144_interlude_retail_chain(self) -> None:
        """4144→4614 from Interlude skillgrp supplement; 4614→skill.mm.4143 from skillgrp.tsv; not H5."""
        self.assertEqual("", skillgrp_desc_lv1(4144), "skillgrp.tsv desc must be empty for 4144 L1")
        self.assertEqual(SKILL_4144_REF_VISUAL, skill_visual_effect_ref_lv1(4144))
        self.assertTrue(GEN_SUPPLEMENT.is_file())
        ref_desc = skillgrp_desc_lv1(SKILL_4144_REF_VISUAL)
        self.assertEqual(SKILL_4144_IL_VISUAL, ref_desc)
        self.assertTrue(has_skill_usk_visual(SKILL_4144_IL_VISUAL))
        self.assertNotIn(4144, load_allowlist_skill_ids())

    def test_interlude_reference_fallback_audit_across_skill_visual_table(self) -> None:
        proc = subprocess.run(
            ["python3", str(ROOT / "scripts/diff_interlude_reference_fallback_3050.py")],
            cwd=ROOT,
            capture_output=True,
            text=True,
            check=False,
        )
        self.assertEqual(0, proc.returncode, proc.stderr or proc.stdout)
        gate_lines = [ln for ln in proc.stdout.splitlines() if "\tbefore=" in ln]
        self.assertEqual(
            0,
            len(gate_lines),
            "Ready-only gate must not change outcomes vs loose gate on current data:\n" + proc.stdout,
        )
        ready_line = next(
            ln for ln in proc.stdout.splitlines() if ln.startswith("missing_h5_class_interlude_ref_ready_skills:")
        )
        self.assertEqual(
            "missing_h5_class_interlude_ref_ready_skills: 4144",
            ready_line.strip(),
            proc.stdout,
        )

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