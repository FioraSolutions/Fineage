#!/usr/bin/env python3
"""Patch walk/run 1HS .anim Shield_L_Bone rotation only (native + editor curves)."""
from __future__ import annotations

import json
import re
import sys
from pathlib import Path

from shield_anim_yaml import (
    BONE,
    RETAIL_LOCOMOTION_CYCLE_FRAMES,
    _strip_editor_rotation_blocks,
    find_shield_bone_path,
)

REPO = Path(__file__).resolve().parents[2]
FIXTURE = REPO / "l2-unity/Assets/Tests/EditMode/Fixtures/shield-locomotion-retail-unity.json"

FLOAT_KEY = """      - serializedVersion: 3
        time: {time}
        value: {value}
        inSlope: {in_slope}
        outSlope: {out_slope}
        tangentMode: 0
        weightedMode: 0
        inWeight: 0.33333334
        outWeight: 0.33333334
"""

CURVE_TRAILER = (
    "      m_PreInfinity: 2\n"
    "      m_PostInfinity: 2\n"
    "      m_RotationOrder: 4\n"
)

QUAT_KEY = """      - serializedVersion: 3
        time: {time}
        value: {{x: {x}, y: {y}, z: {z}, w: {w}}}
        inSlope: {{x: {inx}, y: {iny}, z: {inz}, w: {inw}}}
        outSlope: {{x: {outx}, y: {outy}, z: {outz}, w: {outw}}}
        tangentMode: 0
        weightedMode: 0
        inWeight: {{x: 0.33333334, y: 0.33333334, z: 0.33333334, w: 0.33333334}}
        outWeight: {{x: 0.33333334, y: 0.33333334, z: 0.33333334, w: 0.33333334}}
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
    cycle = RETAIL_LOCOMOTION_CYCLE_FRAMES
    out: list[tuple[float, dict]] = []
    for i, q in enumerate(ukeys):
        frame = frame_times[i] if i < len(frame_times) else i
        t = clip_end * (frame / cycle)
        out.append((t, q))
    out.append((clip_end, ukeys[0]))
    return out


def _linear_slopes(keyframes: list[tuple[float, dict]], comp: str) -> list[tuple[float, float]]:
    slopes: list[tuple[float, float]] = []
    for i, (t, q) in enumerate(keyframes):
        v = q[comp]
        if i > 0:
            t0, q0 = keyframes[i - 1]
            in_s = (v - q0[comp]) / (t - t0) if abs(t - t0) > 1e-9 else 0.0
        else:
            in_s = 0.0
        if i + 1 < len(keyframes):
            t1, q1 = keyframes[i + 1]
            out_s = (q1[comp] - v) / (t1 - t) if abs(t1 - t) > 1e-9 else 0.0
        else:
            out_s = 0.0
        slopes.append((in_s, out_s))
    return slopes


def build_float_keys(keyframes: list[tuple[float, dict]], comp: str) -> str:
    slopes = _linear_slopes(keyframes, comp)
    blob = ""
    for i, (t, q) in enumerate(keyframes):
        in_s, out_s = slopes[i]
        blob += FLOAT_KEY.format(time=t, value=q[comp], in_slope=in_s, out_slope=out_s)
    return blob


def build_quat_keys(keyframes: list[tuple[float, dict]]) -> str:
    comp_slopes = {c: _linear_slopes(keyframes, c) for c in "xyzw"}
    blob = ""
    for i, (t, q) in enumerate(keyframes):
        ins = {c: comp_slopes[c][i][0] for c in "xyzw"}
        outs = {c: comp_slopes[c][i][1] for c in "xyzw"}
        blob += QUAT_KEY.format(
            time=t,
            x=q["x"],
            y=q["y"],
            z=q["z"],
            w=q["w"],
            inx=ins["x"],
            iny=ins["y"],
            inz=ins["z"],
            inw=ins["w"],
            outx=outs["x"],
            outy=outs["y"],
            outz=outs["z"],
            outw=outs["w"],
        )
    return blob


def replace_native_shield_quat(text: str, bone_path: str, keyframes: list[tuple[float, dict]]) -> str:
    lines = text.splitlines(keepends=True)
    out: list[str] = []
    i = 0
    replaced = False
    while i < len(lines):
        if lines[i] == "  - curve:\n":
            j = i + 1
            block_end = i + 1
            path_val = None
            while j < len(lines):
                if lines[j].startswith("    path: "):
                    path_val = lines[j][len("    path: ") :].strip()
                    block_end = j + 1
                    break
                if lines[j].startswith("  - curve:") or lines[j].startswith("  m_Compressed:"):
                    block_end = j
                    break
                j += 1
            block = lines[i:block_end]
            if not replaced and path_val == bone_path:
                curve_i = next((bi + 1 for bi, bl in enumerate(block) if bl == "      m_Curve:\n"), None)
                if curve_i is None:
                    raise RuntimeError(f"native shield curve missing m_Curve for {bone_path}")
                path_idx = next(bi for bi, bl in enumerate(block) if bl.startswith("    path: "))
                out.extend(block[:curve_i])
                out.append(build_quat_keys(keyframes))
                out.append(CURVE_TRAILER)
                out.extend(block[path_idx:])
                replaced = True
            else:
                out.extend(block)
            i = block_end
            continue
        out.append(lines[i])
        i += 1
    if not replaced:
        raise RuntimeError(f"could not patch native rotation for {bone_path}")
    return "".join(out)


def replace_editor_shield_curve(text: str, bone_path: str, comp: str, keyframes: list[tuple[float, dict]]) -> str:
    marker = f"    attribute: m_LocalRotation.{comp}\n    path: {bone_path}\n"
    idx = text.find(marker)
    if idx < 0:
        raise RuntimeError(f"could not find editor m_LocalRotation.{comp} for {bone_path}")
    chunk = text[:idx]
    start = chunk.rfind("  - serializedVersion: 2\n    curve:")
    if start < 0:
        raise RuntimeError(f"editor curve block start missing for {comp}")
    curve_start = text.find("      m_Curve:\n", start, idx) + len("      m_Curve:\n")
    trailer_start = text.find("      m_PreInfinity:", curve_start, idx)
    if trailer_start < 0:
        raise RuntimeError(f"editor curve trailers missing for m_LocalRotation.{comp}")
    pre = text[:curve_start]
    trailers = text[trailer_start:idx]
    post = text[idx:]
    return pre + build_float_keys(keyframes, comp) + trailers + post


def ensure_editor_shield_curves(text: str, bone_path: str, keyframes: list[tuple[float, dict]]) -> str:
    for comp in "xyzw":
        marker = f"    attribute: m_LocalRotation.{comp}\n    path: {bone_path}\n"
        if marker in text:
            text = replace_editor_shield_curve(text, bone_path, comp, keyframes)
        else:
            keys = build_float_keys(keyframes, comp)
            block = f"""  - serializedVersion: 2
    curve:
      serializedVersion: 2
      m_Curve:
{keys}      m_PreInfinity: 2
      m_PostInfinity: 2
      m_RotationOrder: 4
    attribute: m_LocalRotation.{comp}
    path: {bone_path}
    classID: 4
    script: {{fileID: 0}}
    flags: 0
"""
            text = text.replace("  m_EulerEditorCurves:", block + "  m_EulerEditorCurves:", 1)
    return text


def patch_clip(asset_rel: str, hold: dict) -> bool:
    full = REPO / "l2-unity" / asset_rel
    if not full.is_file():
        print("missing clip", full)
        return False
    text = full.read_text(encoding="utf-8", errors="replace")
    bone_path = find_shield_bone_path(text)
    if not bone_path:
        print("no bone path in", full)
        return False
    stop = clip_stop_time(text)
    keyframes = build_key_times(stop, hold)
    text = replace_native_shield_quat(text, bone_path, keyframes)
    text = _strip_editor_rotation_blocks(text, bone_path)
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