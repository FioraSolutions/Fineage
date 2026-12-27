#!/usr/bin/env python3
"""Patch committed walk/run 1HS .anim Shield_L_Bone editor curves to retail fixture (offline batch)."""
from __future__ import annotations

import json
import re
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
FIXTURE = REPO / "l2-unity/Assets/Tests/EditMode/Fixtures/shield-locomotion-retail-unity.json"
BONE = "Shield_L_Bone"
KEYFRAME = """      - serializedVersion: 3
        time: {time}
        value: {value}
        inSlope: 0
        outSlope: 0
        tangentMode: 0
        weightedMode: 0
        inWeight: 0.33333334
        outWeight: 0.33333334
"""

QUAT_KEY = """      - serializedVersion: 3
        time: {time}
        value: {{x: {x}, y: {y}, z: {z}, w: {w}}}
        inSlope: {{x: 0, y: 0, z: 0, w: 0}}
        outSlope: {{x: 0, y: 0, z: 0, w: 0}}
        tangentMode: 0
        weightedMode: 0
        inWeight: {{x: 0.33333334, y: 0.33333334, z: 0.33333334, w: 0.33333334}}
        outWeight: {{x: 0.33333334, y: 0.33333334, z: 0.33333334, w: 0.33333334}}
"""

EDITOR_CURVE = """  - serializedVersion: 2
    curve:
      serializedVersion: 2
      m_Curve:
{keys}      m_PreInfinity: 2
      m_PostInfinity: 2
      m_RotationOrder: 4
    attribute: m_LocalRotation.{comp}
    path: {path}
    classID: 4
    script: {{fileID: 0}}
    flags: 0
"""


def load_fixture():
    return json.loads(FIXTURE.read_text())


def clip_stop_time(text: str) -> float:
    m = re.search(r"m_StopTime:\s*([0-9.]+)", text)
    return float(m.group(1)) if m else 1.0


def build_key_times(clip_end: float, hold: dict) -> list[tuple[float, dict]]:
    ukeys = hold["unityKeys"]
    if len(ukeys) == 1:
        return [(0.0, ukeys[0])]
    frame_times = hold.get("retailFrameTimes") or list(range(len(ukeys)))
    max_frame = frame_times[-1] if frame_times else len(ukeys) - 1
    if max_frame < 1e-5:
        max_frame = len(ukeys) - 1
    out = []
    for i, q in enumerate(ukeys):
        frame = frame_times[i] if i < len(frame_times) else i
        t = clip_end * (frame / max_frame)
        out.append((t, q))
    return out


def replace_native_shield_quat(text: str, path: str, keyframes: list[tuple[float, dict]]) -> str:
    curves = ""
    for t, q in keyframes:
        curves += QUAT_KEY.format(time=t, x=q["x"], y=q["y"], z=q["z"], w=q["w"])
    pat = (
        rf"(  - curve:\n      serializedVersion: 2\n      m_Curve:\n)"
        rf"((?:      - serializedVersion: 3\n.*?\n)*?)"
        rf"(      m_PreInfinity: 2\n      m_PostInfinity: 2\n      m_RotationOrder: 4\n)"
        rf"    path: {re.escape(path)}\n"
    )
    new_text, n = re.subn(pat, r"\1" + curves + r"\3    path: " + path + "\n", text, count=1, flags=re.DOTALL)
    if n != 1:
        raise RuntimeError(f"could not patch native rotation for {path}")
    return new_text


def ensure_editor_shield_curves(text: str, path: str, keyframes: list[tuple[float, dict]]) -> str:
    for comp in "xyzw":
        pat = rf"attribute: m_LocalRotation\.{comp}\n    path: {re.escape(path)}\n"
        if re.search(pat, text):
            text = replace_shield_curve_block(text, comp, path, keyframes)
        else:
            keys = ""
            for t, q in keyframes:
                keys += KEYFRAME.format(time=t, value=q[comp])
            block = EDITOR_CURVE.format(comp=comp, path=path, keys=keys)
            text = text.replace("  m_EulerEditorCurves:", block + "  m_EulerEditorCurves:", 1)
    return text


def replace_shield_curve_block(text: str, comp: str, path: str, keyframes: list[tuple[float, dict]]) -> str:
    pat = (
        rf"(  - serializedVersion: 2\n    curve:\n      serializedVersion: 2\n      m_Curve:\n)"
        rf"((?:      - serializedVersion: 3\n.*?\n)*?)"
        rf"(      m_PreInfinity: 2\n      m_PostInfinity: 2\n      m_RotationOrder: 4\n)"
        rf"    attribute: m_LocalRotation\.{comp}\n    path: {re.escape(path)}\n"
    )
    curves = ""
    for t, q in keyframes:
        curves += KEYFRAME.format(time=t, value=q[comp])
    repl = r"\1" + curves + r"\3"
    new_text, n = re.subn(pat, repl, text, count=1, flags=re.DOTALL)
    if n != 1:
        raise RuntimeError(f"could not patch m_LocalRotation.{comp} for {path}")
    return new_text


def patch_clip(asset_rel: str, hold: dict) -> bool:
    full = REPO / "l2-unity" / asset_rel
    if not full.is_file():
        print("missing clip", full)
        return False
    text = full.read_text(encoding="utf-8", errors="replace")
    m_path = re.search(rf"path: (.*{re.escape(BONE)})", text)
    if not m_path:
        print("no bone path in", full)
        return False
    bone_path = m_path.group(1)
    stop = clip_stop_time(text)
    keyframes = build_key_times(stop, hold)
    text = replace_native_shield_quat(text, bone_path, keyframes)
    text = ensure_editor_shield_curves(text, bone_path, keyframes)
    full.write_text(text, encoding="utf-8")
    return True


def main() -> int:
    data = load_fixture()
    changed = 0
    for body in data["bodies"]:
        if "error" in body:
            continue
        for gait, hold in body.get("gaits", {}).items():
            if hold.get("missing"):
                continue
            ap = hold["assetPath"]
            if patch_clip(ap, hold):
                changed += 1
                print("patched", ap, gait, hold["retailKeyCount"], "keys")
    print("changed", changed)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())