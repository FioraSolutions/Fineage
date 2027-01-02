#!/usr/bin/env python3
"""Regression tests for Interlude C6 VFX anchor catalog (#3569)."""

from __future__ import annotations

import json
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VFX = ROOT / "l2-unity/docs/interlude-ref/vfx-anchors"
PLACEMENT = ROOT / "l2-unity/docs/interlude-ref/skills/skill-effect-placement.tsv"
LAUNCH_TSV = ROOT / "l2-unity/Assets/Editor/L2EffectGenerator/Data/skill-effects.tsv"
LOCATE_UC = ROOT / "l2-unity/docs/interlude-ref/scripts/Engine.u/SkillAction_LocateEffect.uc"

PHASE_TO_LAUNCH = {
    "casting": "CastingAction",
    "channeling": "ChannelingAction",
    "preshot": "ShotAction",
    "shot": "ShotAction",
    "explosion": "ExplosionAction",
}

# Refs #3569 PR follow-up: retail skill.usk variants that shared skill_id with another visual.
FORMER_MISSING_PLACEMENT_GROUPS: tuple[tuple[int, str, str], ...] = (
    (1012, "CastingAction", "LineageEffect.wh_sec_heal_ca"),
    (4641, "CastingAction", "LineageEffect.mp_super_strike_a_ca"),
    (4641, "CastingAction", "LineageEffect.mp_super_strike_a_co"),
    (4641, "CastingAction", "LineageEffect.mp_super_strike_a_cs"),
    (4641, "CastingAction", "LineageEffect.mp_super_strike_b_ca"),
    (4641, "ShotAction", "LineageEffect.mp_super_strike_a_ta"),
    (4641, "ShotAction", "LineageEffect.mp_super_strike_b_ta"),
)


class VfxAnchorSpec3569Tests(unittest.TestCase):
    def test_catalog_manifest_exists(self) -> None:
        man = VFX / "manifest.json"
        self.assertTrue(man.is_file(), "run tools/interlude-extract/build_vfx_anchor_catalog.py")
        data = json.loads(man.read_text(encoding="utf-8"))
        self.assertEqual(data.get("issue"), 3569)
        stats = data.get("stats") or {}
        self.assertGreaterEqual(stats.get("skill_placement_rows", 0), 500)
        self.assertGreaterEqual(stats.get("anim_notify_sequence_bindings", 0), 200)
        self.assertGreater(stats.get("npc_persistent_rows", 0), 100)

    def test_skill_placement_row_count(self) -> None:
        lines = [ln for ln in PLACEMENT.read_text(encoding="utf-8").splitlines() if ln.strip()]
        self.assertEqual(len(lines) - 1, 522)

    def test_wind_strike_1177_trail_feet_cast(self) -> None:
        header = lines = PLACEMENT.read_text(encoding="utf-8").splitlines()
        cols = header[0].split("\t")
        idx = {n: i for i, n in enumerate(cols)}
        cast = None
        for ln in lines[1:]:
            c = ln.split("\t")
            if int(c[idx["skill_id"]]) != 1177:
                continue
            if c[idx["phase"]] == "casting" and c[idx["effect_class"]] == "el_wind_strike_ca":
                cast = c
                break
        self.assertIsNotNone(cast, "Wind Strike cast row")
        assert cast is not None
        self.assertEqual(cast[idx["attach_on_raw"]], "5")
        self.assertEqual(cast[idx["attach_on_name"]], "trail")
        self.assertEqual(cast[idx["offset_z"]], "-1")
        self.assertEqual(cast[idx["b_relative_to_cylinder"]], "1")

    def test_attach_enum_in_uc_matches_eight_values(self) -> None:
        text = LOCATE_UC.read_text(encoding="utf-8")
        self.assertIn("EAM_None", text)
        self.assertIn("EAM_LF", text)
        # last enum value = 7
        self.assertRegex(text, r"EAM_LF\s*//\s*7")

    def test_anim_notify_sequences_join_effect_class(self) -> None:
        path = VFX / "anim-notify-effect-sequences.tsv"
        self.assertTrue(path.is_file())
        lines = path.read_text(encoding="utf-8").splitlines()
        header = lines[0].split("\t")
        col = {n: i for i, n in enumerate(header)}
        wyvern = [
            ln.split("\t")
            for ln in lines[1:]
            if "wyvern" in ln.lower() and ln.split("\t")[col["notify_object"]] == "AnimNotify_Effect4"
        ]
        self.assertTrue(wyvern, "expected wyvern atk01 AnimNotify_Effect4 row")
        self.assertEqual(wyvern[0][col["effect_class"]], "e_u020_a")

    def test_fineage_mismatch_report_present(self) -> None:
        md = VFX / "fineage-launch-mismatch.md"
        self.assertTrue(md.is_file())
        body = md.read_text(encoding="utf-8")
        self.assertIn("placement groups", body.lower())

    def test_phase2_attach_sync_report_exists(self) -> None:
        md = VFX / "phase2-attach-sync-report.md"
        self.assertTrue(md.is_file(), "run build_vfx_anchor_catalog.py")
        body = md.read_text(encoding="utf-8")
        self.assertIn("Single mechanism", body)
        self.assertIn("Total launch rows with any column or resolved-anchor delta", body)
        self.assertIn("phase2-attach-sync-baseline.sha", body)
        self.assertNotIn("skill-effect-placement-launch-index", body)

    def test_fineage_launch_attach_mismatch_count_is_zero(self) -> None:
        md = VFX / "fineage-launch-mismatch.md"
        body = md.read_text(encoding="utf-8")
        import re

        m = re.search(r"Attach enum mismatches:\s*\*\*(\d+)\*\*", body)
        self.assertIsNotNone(m, "attach mismatch count line missing")
        assert m is not None
        self.assertEqual(int(m.group(1)), 0, body)

    def test_fineage_launch_has_zero_placement_only_gaps(self) -> None:
        md = VFX / "fineage-launch-mismatch.md"
        body = md.read_text(encoding="utf-8")
        import re

        m = re.search(r"Placement keys missing from launch table:\s*\*\*(\d+)\*\*", body)
        self.assertIsNotNone(m, body)
        assert m is not None
        self.assertEqual(int(m.group(1)), 0, body)

    def test_former_missing_placement_groups_present_in_launch_tsv(self) -> None:
        launch_keys: set[tuple[int, str, str]] = set()
        for line in LAUNCH_TSV.read_text(encoding="utf-8").splitlines():
            if line.startswith("#") or not line.strip() or line.startswith("skill_id"):
                continue
            cols = line.split("\t")
            if len(cols) < 3:
                continue
            effect = cols[2].strip()
            if not effect.lower().startswith("lineageeffect."):
                effect = f"LineageEffect.{effect}"
            launch_keys.add((int(cols[0]), cols[1].strip(), effect))
        missing = [g for g in FORMER_MISSING_PLACEMENT_GROUPS if g not in launch_keys]
        self.assertEqual([], missing, "launch table still missing groups: " + repr(missing))

    def test_launch_groups_cover_every_placement_effect_class(self) -> None:
        header = PLACEMENT.read_text(encoding="utf-8").splitlines()[0].split("\t")
        idx = {n: i for i, n in enumerate(header)}
        placement_groups: set[tuple[int, str, str]] = set()
        for line in PLACEMENT.read_text(encoding="utf-8").splitlines()[1:]:
            if not line.strip():
                continue
            cols = line.split("\t")
            effect = cols[idx["effect_class"]].strip()
            if not effect:
                continue
            phase = PHASE_TO_LAUNCH.get(cols[idx["phase"]], cols[idx["phase"]])
            placement_groups.add((int(cols[idx["skill_id"]]), phase, f"LineageEffect.{effect}"))

        launch_groups: set[tuple[int, str, str]] = set()
        for line in LAUNCH_TSV.read_text(encoding="utf-8").splitlines():
            if line.startswith("#") or not line.strip() or line.startswith("skill_id"):
                continue
            cols = line.split("\t")
            if len(cols) < 3:
                continue
            effect = cols[2].strip()
            if not effect.lower().startswith("lineageeffect."):
                effect = f"LineageEffect.{effect}"
            launch_groups.add((int(cols[0]), cols[1].strip(), effect))

        gaps = sorted(placement_groups - launch_groups)
        self.assertEqual([], gaps, f"{len(gaps)} placement groups absent from launch table")


if __name__ == "__main__":
    unittest.main()