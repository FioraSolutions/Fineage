#!/usr/bin/env python3
"""Audit (and with --fix repair) the per-race player AnimatorOverrideControllers.

Player_Basic.controller has one state per Interlude locomotion sequence (wait_1HS, atkwait_2HS, walk_pole, run_bow ...).
Every race override must bind each state to the clip of the SAME sequence in that race's Clips folder
(state wait_1HS -> <Race>_*.ao_wait_1HS_<Race>), the way the original Pawn.GetWaitAnimName()/GetAtkWaitAnimName()
([CurWeaponType]) picks its take. A state bound to another weapon's clip makes the pawn hold the wrong stance:
all 14 races had wait_1HS bound to wait_Hand, so a 1H weapon idled in the bare-hand (combat-looking) pose.

Exit 1 when a locomotion state is bound to another sequence's clip or to nothing although the race has the clip.
"""
from __future__ import annotations

import argparse
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ANIMS = ROOT / "l2-unity" / "Assets" / "Resources" / "Data" / "Animations"
TEMPLATE = ANIMS / "Animator" / "_Template" / "Player_Basic.controller"
OVERRIDES = ANIMS / "Animator" / "Player"
FAMILIES = ("wait", "atkwait", "walk", "run")

CLIP_PAIR = re.compile(
    r"(  - m_OriginalClip: \{fileID: 7400000, guid: (?P<orig>\w+), type: 2\}\n"
    r"    m_OverrideClip: \{fileID: (?P<fid>\d+)(?:, guid: (?P<over>\w+), type: 2)?\})"
)


def guid_of(meta: Path) -> str:
    m = re.search(r"guid: (\w+)", meta.read_text())
    return m.group(1) if m else ""


def clip_index() -> dict[str, str]:
    index = {}
    for meta in ANIMS.glob("**/*.anim.meta"):
        index[guid_of(meta)] = meta.name[: -len(".anim.meta")]
    return index


def template_states() -> dict[str, str]:
    states = {}
    for doc in re.split(r"\n--- ", TEMPLATE.read_text()):
        name = re.search(r"m_Name: (\S+)", doc)
        motion = re.search(r"m_Motion: \{fileID: 7400000, guid: (\w+)", doc)
        if name and motion and name.group(1).split("_")[0].lower() in FAMILIES and "_" in name.group(1):
            states[name.group(1)] = motion.group(1)
    return states


def tail(clip_name: str, race: str) -> str:
    m = re.search(r"\.ao_(.+)_" + re.escape(race) + r"$", clip_name, re.I)
    return (m.group(1) if m else clip_name).lower()


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--fix", action="store_true")
    args = ap.parse_args()

    names = clip_index()
    by_race_tail: dict[str, dict[str, str]] = {}
    for guid, name in names.items():
        m = re.match(r"^(\w+?)_[mM]\d+\w*\.ao_(.+)$", name)
        if not m:
            continue
        race = m.group(1)
        by_race_tail.setdefault(race, {})[tail(name, race)] = guid

    states = template_states()
    problems = 0
    for oc in sorted(OVERRIDES.glob("*.overrideController")):
        race = oc.name.split(".")[0]
        text = oc.read_text()
        pairs = {m.group("orig"): m for m in CLIP_PAIR.finditer(text)}
        for state, orig in sorted(states.items()):
            want = state.lower()
            pair = pairs.get(orig)
            have = names.get(pair.group("over"), "") if pair and pair.group("over") else ""
            if have and tail(have, race) == want:
                continue
            target = by_race_tail.get(race, {}).get(want)
            if pair is None or target is None:
                if target is not None:
                    print(f"{race}: {state} has no override entry although {want} exists", file=sys.stderr)
                    problems += 1
                continue
            problems += 1
            print(f"{race}: {state} bound to '{have or 'nothing'}' instead of sequence '{want}'")
            if args.fix:
                new = pair.group(1).replace(
                    pair.group(0).split("m_OverrideClip: ")[1],
                    "{fileID: 7400000, guid: " + target + ", type: 2}",
                )
                text = text.replace(pair.group(1), new, 1)
        if args.fix:
            oc.write_text(text)
    if args.fix:
        print(f"fixed {problems} binding(s)")
        return 0
    print(f"{problems} wrong locomotion binding(s)")
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
