#!/usr/bin/env python3
"""Prove the SpAtk phase-name divergence over the FULL skill matrix.

Runs, for every skillgrp row with an AnimationCombo tag, every SpAtk phase in that
tag, all 6 weapon tokens and all 14 player body tokens, an offline replica of:

  * SkillAnimationResolver.ResolvePlayableCombatState   (play side)
  * AnimationManager.ResolveAwaitFinishName             (await side)
  * SkillAnimationDatabase.GetSpAtkCombatClip           (clip existence)

and reports where the two names disagree. The clip existence check is replicated
through InterludeAnimationClipResolver.TryLoadPlayerSpAtkCombat: LineageWarriorAnimAlias
→ AnimTween exact sequence → InterludeAnimResourceTake → Resources/...anim on disk.

Why an offline replica: EditMode cannot run here without a Unity editor session, and
the await resolver is a private method that needs a live controller + entity. This
script is reproducible and is cross-checked against the committed
Docs/skill-visual-audit/audit-table.tsv (SpAtk06 is playable_clip only for `hand`).

Usage:
    python3 scripts/skill-visual-audit/resolve-matrix.py [--tsv OUT.tsv] [--quiet]
        [--expect-baseline] [--fail-on-divergence]

Exit code is 0 unless `--expect-baseline` is given and the measured blast radius differs
from `Docs/SKILL_PHASE_NAME_MATRIX.md`, or `--fail-on-divergence` is given and any
finish-awaiting path still gets mismatched names (that mode is the pre-fix RED gate).
"""
from __future__ import annotations

import argparse
import csv
import json
import os
import sys
import xml.etree.ElementTree as ET
from collections import Counter, defaultdict

HERE = os.path.dirname(os.path.abspath(__file__))
CLIENT = os.path.abspath(os.path.join(HERE, "..", ".."))
ASSETS = os.path.join(CLIENT, "l2-unity", "Assets")
STREAMING = os.path.join(ASSETS, "StreamingAssets", "Data", "Meta")
RESOURCES = os.path.join(ASSETS, "Resources")
DOCS_REF = os.path.join(CLIENT, "l2-unity", "Docs", "interlude-ref")
SKILL_MATRIX = os.path.join(DOCS_REF, "skill-matrix.tsv")
SKILLGRP = os.path.join(DOCS_REF, "dats", "skillgrp.tsv")

WEAPONS = ["hand", "1HS", "2HS", "pole", "dual", "bow"]

# AnimationManager.SpAtk06HandState
SPATK06_HAND = "SpAtk06_hand"

# States present in the Player_Basic animator template (hasState → true).
ANIMATOR_STATES = {
    "SpAtk01_1HS", "SpAtk01_2HS", "SpAtk01_bow", "SpAtk01_pole",
    "SpAtk02_1HS", SPATK06_HAND,
}

# Pre-fix numbers measured on this branch, for --expect-baseline. They are the
# documented blast radius in Docs/SKILL_PHASE_NAME_MATRIX.md, not a target.
BASELINE_BROKEN_SKILLS = 63
BASELINE_BROKEN_SKILL_LEVELS = 672
BASELINE_BROKEN_RUNS = 47040
BASELINE_BROKEN_REACHABLE_SKILLS = 56
BASELINE_BROKEN_REACHABLE_SKILL_LEVELS = 644


def _load_race_profiles():
    """SkillAnimationDatabase.RaceProfiles.cs: FOLDER_*, mesh stem, alternate stem."""
    folder = {
        "FDarkElf": "Data/Animations/DarkElf/FDarkElf/Clips/",
        "MDarkElf": "Data/Animations/DarkElf/MDarkElf/Clips/",
        "FShaman": "Data/Animations/Orc/FShaman/Clips/",
        "MShaman": "Data/Animations/Orc/MShaman/Clips/",
        "FFighter": "Data/Animations/Fighter/FFighter/Clips/",
        "MFighter": "Data/Animations/Fighter/MFighter/Clips/",
        "FMagic": "Data/Animations/Magic/FMagic/Clips/",
        "MMagic": "Data/Animations/Magic/MMagic/Clips/",
        "FElf": "Data/Animations/Elf/FElf/Clips/",
        "MElf": "Data/Animations/Elf/MElf/Clips/",
        "FDwarf": "Data/Animations/Dwarf/FDwarf/Clips/",
        "MDwarf": "Data/Animations/Dwarf/MDwarf/Clips/",
        "FOrc": "Data/Animations/Orc/FOrc/Clips/",
        "MOrc": "Data/Animations/Orc/MOrc/Clips/",
    }
    table = [
        ("FDarkElf", "FDarkElf_m000_b", "FDarkElf_m001_b"),
        ("MDarkElf", "MDarkElf_m000_b", None),
        ("FShaman", "FShaman_m000_b", None),
        ("MShaman", "MShaman_m000_b", None),
        ("FFighter", "FFighter_m000_b", None),
        ("MFighter", "MFighter_m000_b", None),
        ("FMagic", "FMagic_m000_b", None),
        ("MMagic", "MMagic_M000_b", None),
        ("FElf", "FElf_m000_b", None),
        ("MElf", "MElf_m000_b", None),
        ("FDwarf", "FDwarf_m001_b", None),
        ("MDwarf", "MDwarf_m000_b", None),
        ("FOrc", "FOrc_m000_b", None),
        ("MOrc", "MOrc_m000_b", None),
    ]
    return {race: (folder[race], stem, alt) for race, stem, alt in table}


PROFILES = _load_race_profiles()


def _clear_combo(value: str) -> str:
    """SkillgrpTable.ClearCombo."""
    return value.replace("a,", "").replace("\\0", "").replace("AnimName", "")


def _load_combos():
    path = os.path.join(STREAMING, "AnimationCombo_Interlude.txt")
    combos = {}
    with open(path, encoding="utf-8-sig") as handle:
        lines = [line.rstrip("\n") for line in handle if line.strip()]
    for line in lines[1:]:
        cols = line.split("\t")
        if len(cols) < 4 or cols[0] in combos:
            continue
        combos[cols[0]] = [_clear_combo(cols[1]), _clear_combo(cols[2]), _clear_combo(cols[3])]
    return combos


def _load_alias():
    """LineageWarriorAnimAlias.tsv: (race, spAtkNumber, weaponToken) → take stem."""
    path = os.path.join(STREAMING, "LineageWarriorAnimAlias.tsv")
    alias = {}
    with open(path) as handle:
        for line in handle:
            if not line.strip() or line.startswith("#"):
                continue
            cols = line.rstrip("\n").split("\t")
            if len(cols) < 4:
                continue
            try:
                number = int(cols[1])
            except ValueError:
                continue
            alias[(cols[0].strip(), number, cols[2].strip().lower())] = cols[3].strip()
    return alias


def _load_anim_tween():
    """AnimTweenTable: meshAnim → {lowercase sequence → exact sequence}."""
    path = os.path.join(STREAMING, "AnimTween.txt")
    by_mesh = defaultdict(dict)
    with open(path, encoding="utf-8-sig") as handle:
        for line in handle:
            if not line.strip() or line.startswith("#") or line.startswith("package\t"):
                continue
            cols = line.rstrip("\n").split("\t")
            if len(cols) < 7 or not cols[1] or not cols[2]:
                continue
            by_mesh[cols[1]].setdefault(cols[2].lower(), cols[2])
    return by_mesh


def _load_take():
    path = os.path.join(STREAMING, "InterludeAnimResourceTake.tsv")
    take = {}
    with open(path, encoding="utf-8-sig") as handle:
        for line in handle:
            if not line.strip() or line.startswith("#"):
                continue
            cols = line.rstrip("\n").split("\t")
            if len(cols) < 3:
                continue
            take[(cols[0], cols[1])] = cols[2]
    return take


def _load_skillgrp():
    table = {}
    with open(SKILLGRP) as handle:
        for row in csv.DictReader(handle, delimiter="\t"):
            table[(int(row["skill_id"]), int(row["skill_level"]))] = row
    return table


def _load_skill_classes():
    """skill-matrix.tsv `classes` column (Mobius class ids)."""
    classes = {}
    if not os.path.isfile(SKILL_MATRIX):
        return classes
    with open(SKILL_MATRIX) as handle:
        for row in csv.DictReader(handle, delimiter="\t"):
            raw = (row.get("classes") or "").strip()
            if raw:
                classes[int(row["skill_id"])] = [int(x) for x in raw.split(",") if x.strip()]
    return classes


class Model:
    """Byte-for-byte replica of the three runtime lookups."""

    def __init__(self):
        self.combos = _load_combos()
        self.alias = _load_alias()
        self.anim_tween = _load_anim_tween()
        self.take = _load_take()
        self.skillgrp = _load_skillgrp()

    @staticmethod
    def build_query(number, weapon_token, race):
        """InterludeAnimationClipResolver.BuildPlayerSpAtkQuery."""
        weapon = (weapon_token or "hand").lstrip("_").lower()
        return "spatk%02d_%s_%s" % (number, weapon, race)

    def try_load_player_spatk(self, race, number, weapon_token):
        """InterludeAnimationClipResolver.TryLoadPlayerSpAtkCombat."""
        profile = PROFILES.get(race)
        if not profile:
            return False, "no race row in RaceClipTable"
        folder, stem, alternate = profile
        mesh_anim = race + "_anim"
        query = self.build_query(number, weapon_token, race)
        aliased = self.alias.get((race, number, (weapon_token or "").lower()))
        if aliased:
            query = aliased
        exact = self.anim_tween.get(mesh_anim, {}).get(query.lower())
        if exact is None:
            return False, "no AnimTween sequence mesh=%s query=%s" % (mesh_anim, query)
        take = self.take.get((mesh_anim, exact), exact)
        for body in ([stem] + ([alternate] if alternate else [])):
            candidate = os.path.join(RESOURCES, folder + body + ".ao_" + take + ".anim")
            if os.path.isfile(candidate):
                return True, "Resources/" + folder + body + ".ao_" + take
        return False, "no Resources clip " + folder + stem + ".ao_" + take

    def has_clip(self, state_name, race):
        """SkillAnimationDatabase.GetSpAtkCombatClip."""
        if not state_name or "SpAtk" not in state_name:
            return False, "not an SpAtk state"
        digit_at = state_name.find("SpAtk") + 5
        end = digit_at
        while end < len(state_name) and state_name[end].isdigit():
            end += 1
        if end == digit_at:
            return False, "no SpAtk index"
        number = int(state_name[digit_at:end])
        tail = state_name[end:]
        if tail.lower().startswith("animname"):
            tail = tail[len("AnimName"):]
        if tail.startswith("_"):
            tail = tail[1:]
        return self.try_load_player_spatk(race, number, tail.lower() or "hand")


def _spatk_index(state_name):
    if not state_name or not state_name.lower().startswith("spatk"):
        return -1
    index = 5
    while index < len(state_name) and state_name[index].isdigit():
        index += 1
    if index <= 5:
        return -1
    return int(state_name[5:index])


def resolve_playable(model, state_name, race):
    """SkillAnimationResolver.ResolvePlayableCombatState."""
    if not state_name or state_name in ANIMATOR_STATES:
        return state_name
    split = state_name.rfind("_")
    if split <= 0:
        return state_name
    if state_name.endswith("_hand"):
        return state_name
    if state_name.startswith("SpAtk06_"):
        found, _ = model.has_clip(SPATK06_HAND, race)
        if found:
            return SPATK06_HAND
    if _spatk_index(state_name) > 0:
        return state_name  # hit and miss both return the raw name
    one_hs = state_name[: split + 1] + "1HS"
    if one_hs != state_name and one_hs in ANIMATOR_STATES:
        return one_hs
    return state_name


def resolve_await(model, state_name, race):
    """AnimationManager.ResolveAwaitFinishName."""
    if state_name not in ANIMATOR_STATES and _spatk_index(state_name) > 0:
        split = state_name.rfind("_")
        if split > 0:
            found, _ = model.has_clip(state_name, race)
            if found:
                # Early return: skips the SpAtk06 → hand rewrite that the play side performs.
                return state_name
    return resolve_playable(model, state_name, race)


def phase_stems(model, skill_id, level):
    row = model.skillgrp.get((skill_id, level))
    if not row or not row["ani_char"]:
        return []
    stems = []
    for name in model.combos.get(row["ani_char"], []):
        token = name.strip()
        if not token or token.lower() == "none":
            continue
        if token.lower().startswith("spatk"):
            stems.append(token)
    return stems


def is_cast_style_combo(model, skill_id, level):
    """SetupDurationHelper.IsCastStyleCombo."""
    row = model.skillgrp.get((skill_id, level))
    if not row or not row["ani_char"]:
        return False
    prefixes = ("Cast", "MagicThrow", "MagicShot", "MagicNoTarget")
    for name in model.combos.get(row["ani_char"], []):
        token = name.strip()
        if token and token.lower() != "none" and token.startswith(prefixes):
            return True
    return False


# Mobius root classId → Interlude body token.
ROOT_RACE = {
    0: "MFighter", 10: "MMagic", 18: "FElf", 25: "FMagic",
    31: "MDarkElf", 38: "FShaman", 44: "MOrc", 49: "MShaman", 53: "MDwarf",
}


def load_reachable_bodies():
    """Skill id → set of body tokens that can actually own it.

    A skill's `classes` (skill-matrix.tsv) are Mobius class ids; each maps up to a
    root class whose race/sex is a player body token. Skills without a classes row
    or without the Mobius class list on disk get `None` (unknown reachability).
    """
    classes = _load_skill_classes()
    if not classes:
        return {}

    backend = os.path.abspath(os.path.join(CLIENT, "..", "Fineage-Backend"))
    path = os.path.join(
        backend, "ref/mobius-ct0-interlude/dist/game/data/stats/chars/classList.xml"
    )
    if not os.path.isfile(path):
        return {}

    nodes = {node.attrib["classId"]: node.attrib for node in ET.parse(path).getroot()}

    def root_of(class_id):
        current = str(class_id)
        while "parentClassId" in nodes.get(current, {}):
            current = nodes[current]["parentClassId"]
        return int(current)

    reachable = {}
    for skill_id, class_ids in classes.items():
        bodies = {ROOT_RACE.get(root_of(cid)) for cid in class_ids}
        bodies.discard(None)
        reachable[skill_id] = bodies
    return reachable


def load_target_types():
    """skill id → Mobius targetType (ONE / SELF / AURA / SERVITOR …)."""
    backend = os.path.abspath(os.path.join(CLIENT, "..", "Fineage-Backend"))
    path = os.path.join(backend, "data", "skills.json")
    if not os.path.isfile(path):
        return {}
    try:
        with open(path) as handle:
            payload = json.load(handle)
    except (OSError, ValueError):
        return {}
    return {
        int(entry["skillId"]): entry.get("targetType")
        for entry in payload.get("skills", [])
        if "skillId" in entry
    }


def _path_of(target_type, magic_path):
    if magic_path:
        return "magic ExecuteSkillOverride"
    if target_type == "SELF":
        return "physical self APPLY_SELF_SKILL"
    if target_type:
        return "physical target READY_TO_ACT"
    return "physical target READY_TO_ACT (targetType unknown)"


def run(model, out_path=None):
    target_types = load_target_types()
    reachable = load_reachable_bodies()
    rows = []
    for (skill_id, level) in sorted(model.skillgrp):
        stems = phase_stems(model, skill_id, level)
        if not stems:
            continue
        row = model.skillgrp[(skill_id, level)]
        magic_path = row["is_magic"] == "1" or is_cast_style_combo(model, skill_id, level)
        target_type = target_types.get(skill_id)
        bodies = reachable.get(skill_id)
        for stem in stems:
            for race in PROFILES:
                for weapon in WEAPONS:
                    state = "%s_%s" % (stem, weapon)
                    play = resolve_playable(model, state, race)
                    await_name = resolve_await(model, state, race)
                    path = _path_of(target_type, magic_path)
                    rows.append(
                        {
                            "skill": skill_id,
                            "level": level,
                            "tag": row["ani_char"],
                            "phase": stem,
                            "weapon": weapon,
                            "race": race,
                            "target": target_type or "UNKNOWN",
                            "path": path,
                            "awaits_finish": not magic_path,
                            # "?" when skillgrp has no class row or the Mobius class
                            # list is absent — reachability genuinely unknown.
                            "reachable": "?" if bodies is None else race in bodies,
                            "play_state": play,
                            "await_state": await_name,
                            "diverges": play != await_name,
                            "clip_ok": model.has_clip(state, race)[0],
                        }
                    )

    if out_path:
        with open(out_path, "w") as handle:
            handle.write(
                "skill\tlevel\ttag\tphase\tweapon\trace\ttarget\tpath\tawaits_finish\t"
                "reachable\tplay_state\tawait_state\tdiverges\tclip_ok\n"
            )
            for row in rows:
                handle.write(
                    "\t".join(str(row[key]) for key in (
                        "skill", "level", "tag", "phase", "weapon", "race", "target",
                        "path", "awaits_finish", "reachable", "play_state", "await_state",
                        "diverges", "clip_ok")) + "\n"
                )
    return rows


def summarize(rows):
    broken = [r for r in rows if r["diverges"] and r["awaits_finish"]]
    divergent = [r for r in rows if r["diverges"]]
    reachable_broken = [r for r in broken if r["reachable"] is True]
    unknown_broken = [r for r in broken if r["reachable"] == "?"]
    return {
        "runs": len(rows),
        "skills_with_phases": len({r["skill"] for r in rows}),
        "skill_levels": len({(r["skill"], r["level"]) for r in rows}),
        "divergent_runs": len(divergent),
        "divergent_skills": len({r["skill"] for r in divergent}),
        "divergent_skill_levels": len({(r["skill"], r["level"]) for r in divergent}),
        "broken_runs": len(broken),
        "broken_skills": len({r["skill"] for r in broken}),
        "broken_skill_levels": len({(r["skill"], r["level"]) for r in broken}),
        "broken_reachable_skills": len({r["skill"] for r in reachable_broken}),
        "broken_reachable_skill_levels": len(
            {(r["skill"], r["level"]) for r in reachable_broken}
        ),
        "broken_reachable_runs": len(reachable_broken),
        "broken_reachable_by_path": Counter(r["path"] for r in reachable_broken),
        "broken_reachable_by_target": Counter(r["target"] for r in reachable_broken),
        "broken_unknown_skills": len({r["skill"] for r in unknown_broken}),
        "broken_unknown_skill_levels": len({(r["skill"], r["level"]) for r in unknown_broken}),
        "broken_unknown_skill_ids": sorted({r["skill"] for r in unknown_broken}),
        "broken_by_path": Counter(r["path"] for r in broken),
        "divergent_weapons": sorted({r["weapon"] for r in divergent}),
        "phases": Counter(r["phase"] for r in divergent),
        "tags": Counter(r["tag"] for r in broken),
        "hand_divergent": len([r for r in divergent if r["weapon"] == "hand"]),
        "magic_path_only_skills": sorted(
            {r["skill"] for r in divergent if not r["awaits_finish"]}
        ),
    }


def main(argv=None):
    parser = argparse.ArgumentParser()
    parser.add_argument("--tsv", default=None, help="write the full matrix to this path")
    parser.add_argument("--quiet", action="store_true")
    parser.add_argument(
        "--expect-baseline",
        action="store_true",
        help="assert the documented pre-fix blast radius (63 skills / 672 levels / 47040 runs)",
    )
    parser.add_argument(
        "--fail-on-divergence",
        action="store_true",
        help="exit 1 while any phase name diverges on a path that awaits the finish event "
             "(the regression gate: RED before the fix, GREEN after)",
    )
    args = parser.parse_args(argv)

    model = Model()
    rows = run(model, args.tsv)
    summary = summarize(rows)

    if not args.quiet:
        print("runs:", summary["runs"])
        print("skills with SpAtk phases:", summary["skills_with_phases"])
        print("skill-levels:", summary["skill_levels"])
        print()
        print("divergent (play != await):")
        print("  runs:", summary["divergent_runs"])
        print("  skills:", summary["divergent_skills"])
        print("  skill-levels:", summary["divergent_skill_levels"])
        print("  phases:", dict(summary["phases"]))
        print("  weapons:", ",".join(summary["divergent_weapons"]))
        print("  hand divergent:", summary["hand_divergent"])
        print("  magic path only (not broken):", summary["magic_path_only_skills"])
        print()
        print("BROKEN (divergent on a path that waits for the finish event):")
        print("  runs:", summary["broken_runs"])
        print("  skills:", summary["broken_skills"])
        print("  skill-levels:", summary["broken_skill_levels"])
        print("  tags:", dict(summary["tags"]))
        for path, count in sorted(summary["broken_by_path"].items()):
            print("  %-45s %d" % (path, count))
        print()
        print("reachable via skillgrp classes → Mobius class tree:")
        print("  skills:", summary["broken_reachable_skills"])
        print("  skill-levels:", summary["broken_reachable_skill_levels"])
        print("  runs:", summary["broken_reachable_runs"])
        for path, count in sorted(summary["broken_reachable_by_path"].items()):
            print("  %-45s %d" % (path, count))
        print("  by target:", dict(summary["broken_reachable_by_target"]))
        print("reachability unknown (no skillgrp class row / no classList.xml):")
        print("  skills:", summary["broken_unknown_skills"], summary["broken_unknown_skill_ids"])
        print("  skill-levels:", summary["broken_unknown_skill_levels"])

    if args.fail_on_divergence and summary["broken_runs"]:
        sys.stderr.write(
            "FAIL: %d phase-name divergences on finish-awaiting paths "
            "(%d skills, %d skill-levels)\n"
            % (
                summary["broken_runs"],
                summary["broken_skills"],
                summary["broken_skill_levels"],
            )
        )
        return 1

    if not args.expect_baseline:
        return 0

    ok = (
        summary["broken_skills"] == BASELINE_BROKEN_SKILLS
        and summary["broken_skill_levels"] == BASELINE_BROKEN_SKILL_LEVELS
        and summary["broken_runs"] == BASELINE_BROKEN_RUNS
        and summary["broken_reachable_skills"] == BASELINE_BROKEN_REACHABLE_SKILLS
        and summary["broken_reachable_skill_levels"] == BASELINE_BROKEN_REACHABLE_SKILL_LEVELS
    )
    if not ok:
        sys.stderr.write(
            "baseline mismatch: broken skills %d/%d, skill-levels %d/%d, runs %d/%d, "
            "reachable skills %d/%d, reachable skill-levels %d/%d\n"
            % (
                summary["broken_skills"], BASELINE_BROKEN_SKILLS,
                summary["broken_skill_levels"], BASELINE_BROKEN_SKILL_LEVELS,
                summary["broken_runs"], BASELINE_BROKEN_RUNS,
                summary["broken_reachable_skills"], BASELINE_BROKEN_REACHABLE_SKILLS,
                summary["broken_reachable_skill_levels"], BASELINE_BROKEN_REACHABLE_SKILL_LEVELS,
            )
        )
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
