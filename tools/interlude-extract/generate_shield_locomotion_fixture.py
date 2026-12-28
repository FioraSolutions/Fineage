#!/usr/bin/env python3
"""Extract retail Shield_L_Bone keys from UKX; convert via wait_1HS alignment (Unity import space)."""
from __future__ import annotations

import json
import math
import re
import subprocess
import sys
from pathlib import Path

from shield_anim_yaml import (
    BONE,
    convert_retail_shield_to_unity,
    qnorm,
    unity_wait_quat_from_clip_text,
)

CLIENT = Path.home() / "Downloads/L2_Interlude_Client/Lineage II"
JAVA = Path.home() / "Tools/Cruma/Cruma.app/Contents/runtime/Contents/Home/bin/java"
CRUMA_JAR = Path.home() / "Tools/Cruma/Cruma.app/Contents/app/cruma.jar"
REPO_ROOT = Path(__file__).resolve().parents[2]
ANIM_ROOT = REPO_ROOT / "l2-unity/Assets/Resources/Data/Animations"
OUT = REPO_ROOT / "l2-unity/Assets/Tests/EditMode/Fixtures/shield-locomotion-retail-unity.json"
CLASS_DIR = Path("/tmp/fineage-2844-classes")
TOOL_DIR = Path(__file__).resolve().parent

PKG = {
    "Fighter": "Fighter.ukx",
    "Elf": "Elf.ukx",
    "DarkElf": "DarkElf.ukx",
    "Dwarf": "Dwarf.ukx",
    "Orc": "Orc.ukx",
    "Magic": "Magic.ukx",
}

BODIES = [
    ("Fighter", "MFighter"),
    ("Fighter", "FFighter"),
    ("Elf", "MElf"),
    ("Elf", "FElf"),
    ("DarkElf", "MDarkElf"),
    ("DarkElf", "FDarkElf"),
    ("Dwarf", "MDwarf"),
    ("Dwarf", "FDwarf"),
    ("Orc", "MOrc"),
    ("Orc", "FOrc"),
    ("Orc", "MShaman"),
    ("Orc", "FShaman"),
    ("Magic", "MMagic"),
    ("Magic", "FMagic"),
]



def pkg_for(fam: str, race: str) -> str:
    if race in ("MShaman", "FShaman"):
        return "Shaman.ukx"
    return PKG[fam]


def compile_java() -> None:
    CLASS_DIR.mkdir(parents=True, exist_ok=True)
    cp = f"{CRUMA_JAR}:{CLASS_DIR}"
    sources = [TOOL_DIR / "ExportPackageProperties.java", TOOL_DIR / "ExtractShieldQuats.java"]
    subprocess.run(
        ["javac", "--release", "25", "-proc:none", "-cp", cp, "-d", str(CLASS_DIR), *(str(s) for s in sources)],
        check=True,
    )


def cruma(fam: str, race: str, seq: str):
    cp = f"{CLASS_DIR}:{CRUMA_JAR}"
    cmd = [
        str(JAVA),
        "--enable-native-access=ALL-UNNAMED",
        "-cp",
        cp,
        "ExtractShieldQuats",
        str(CLIENT),
        pkg_for(fam, race),
        f"{race}_anim",
        seq,
    ]
    p = subprocess.run(cmd, capture_output=True, text=True)
    if p.returncode != 0:
        return None
    keys = []
    for line in p.stdout.splitlines():
        if line.strip().startswith("q["):
            nums = [float(x) for x in re.findall(r"-?\d+\.\d+", line)]
            if len(nums) >= 5:
                keys.append({"t": nums[-5], "x": nums[-4], "y": nums[-3], "z": nums[-2], "w": nums[-1]})
    return keys


def angle_deg(a, b):
    d = abs(sum(a[k] * b[k] for k in "xyzw"))
    return math.degrees(math.acos(min(1, d))) * 2


def find_wait_clip(fam: str, race: str):
    d = ANIM_ROOT / fam / race / "Clips"
    hits = [
        p
        for p in d.glob("*.anim")
        if re.search(r"wait_1HS", p.name, re.I) and race in p.name and "atkwait" not in p.name.lower()
    ]
    if not hits:
        hits = [p for p in d.glob("*.anim") if re.search(r"wait_1HS", p.name, re.I) and race in p.name]
    return sorted(hits, key=lambda p: ("atkwait" in p.name.lower(), p.name))[0] if hits else None


def find_gait_clip(fam: str, race: str, gait: str):
    d = ANIM_ROOT / fam / race / "Clips"
    hits = [p for p in d.glob("*.anim") if re.search(rf"{gait}_1HS", p.name, re.I) and race in p.name]
    return hits[0] if hits else None




def main() -> int:
    if not CLIENT.is_dir():
        print("Missing Interlude client at", CLIENT, file=sys.stderr)
        return 1
    compile_java()
    out = {
        "policyEpoch": 4,
        "retailLocomotionCycleFrames": 20,
        "bodies": [],
    }
    for fam, race in BODIES:
        entry = {"family": fam, "race": race, "ukx": pkg_for(fam, race)}
        rw = cruma(fam, race, f"Wait_1HS_{race}")
        if not rw:
            out["bodies"].append({**entry, "error": "no retail wait"})
            continue
        wclip = find_wait_clip(fam, race)
        if not wclip:
            out["bodies"].append({**entry, "error": "no unity wait clip"})
            continue
        wait_text = wclip.read_text(encoding="utf-8", errors="replace")
        uw = unity_wait_quat_from_clip_text(wait_text)
        if not uw:
            out["bodies"].append({**entry, "error": "no unity wait shield rotation"})
            continue
        retail_wait = qnorm(rw[0])
        unity_wait_converted = convert_retail_shield_to_unity(retail_wait)
        entry["waitClip"] = wclip.name
        entry["retailWait"] = retail_wait
        entry["unityWait"] = uw
        entry["unityWaitFromRetail"] = unity_wait_converted
        entry["convertedWaitVsUnityWaitAngleDeg"] = round(angle_deg(unity_wait_converted, uw), 4)
        entry["gaits"] = {}
        for gait in ("walk", "run"):
            seq = f"{gait.capitalize()}_1HS_{race}"
            rk = cruma(fam, race, seq)
            clip = find_gait_clip(fam, race, gait)
            if not rk:
                entry["gaits"][gait] = {"missing": True, "seq": seq, "reason": "no_retail"}
                continue
            if not clip:
                entry["gaits"][gait] = {"missing": True, "seq": seq, "reason": "no_clip"}
                continue
            ukeys = [convert_retail_shield_to_unity(k) for k in rk]
            entry["gaits"][gait] = {
                "clip": clip.name,
                "assetPath": "Assets/Resources/Data/Animations/"
                + f"{fam}/{race}/Clips/"
                + clip.name,
                "retailKeyCount": len(rk),
                "retailKeys": [qnorm(k) for k in rk],
                "retailFrameTimes": [k["t"] for k in rk],
                "unityKeys": ukeys,
                "retailVsWaitAngleDeg": round(angle_deg(qnorm(rk[0]), retail_wait), 4),
                "unityVsWaitAngleDeg": round(angle_deg(ukeys[0], uw), 4),
            }
        out["bodies"].append(entry)

    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text(json.dumps(out, indent=2))
    print("Wrote", OUT, "bodies", len(out["bodies"]))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())