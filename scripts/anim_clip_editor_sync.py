#!/usr/bin/env python3
"""Keep m_EditorCurves float channels aligned with native rotation/position curves."""
from __future__ import annotations

import re
from typing import Iterable

TIME_TOL = 1e-5
VAL_TOL = 1e-4
KEY_HDR = "      - serializedVersion: 3\n"


def read_dt(text: str) -> float:
    m = re.search(r"m_SampleRate: (\d+)", text)
    return 1.0 / float(m.group(1)) if m else 1.0 / 24.0


def _quat_from_block(block: str) -> tuple[float, float, float, float]:
    m = re.search(
        r"value: \{x: ([^,]+), y: ([^,]+), z: ([^,]+), w: ([^}]+)\}",  # noqa: W605
        block,
    )
    if not m:
        return (0.0, 0.0, 0.0, 1.0)
    return tuple(float(x.strip()) for x in m.groups())


def _vec3_from_block(block: str) -> tuple[float, float, float]:
    m = re.search(r"value: \{x: ([^,]+), y: ([^,]+), z: ([^}]+)\}", block)
    if not m:
        return (0.0, 0.0, 0.0)
    return tuple(float(x.strip()) for x in m.groups())


def _slope_vec4(block: str, field: str) -> tuple[float, float, float, float]:
    pat = (
        re.escape(field)
        + r": \{x: ([^,]+), y: ([^,]+), z: ([^,]+), w: ([^}]+)\}"
    )
    m = re.search(pat, block)
    if not m:
        return (0.0, 0.0, 0.0, 0.0)
    return tuple(float(x.strip()) for x in m.groups())


def _slope_vec3(block: str, field: str) -> tuple[float, float, float]:
    pat = re.escape(field) + r": \{x: ([^,]+), y: ([^,]+), z: ([^}]+)\}"
    m = re.search(pat, block)
    if not m:
        return (0.0, 0.0, 0.0)
    return tuple(float(x.strip()) for x in m.groups())


def _parse_native_curve_keys(blob: str, rotation: bool) -> list[dict]:
    out: list[dict] = []
    for kb in blob.split(KEY_HDR):
        if not kb.strip():
            continue
        tm = re.search(r"time: ([\d.]+)", kb)
        if not tm:
            continue
        t = float(tm.group(1))
        if rotation:
            out.append(
                {
                    "time": t,
                    "value": _quat_from_block(kb),
                    "in": _slope_vec4(kb, "inSlope"),
                    "out": _slope_vec4(kb, "outSlope"),
                }
            )
        else:
            out.append(
                {
                    "time": t,
                    "value": _vec3_from_block(kb),
                    "in": _slope_vec3(kb, "inSlope"),
                    "out": _slope_vec3(kb, "outSlope"),
                }
            )
    return out


def _collect_native_curves(text: str, section: str, rotation: bool) -> dict[str, list[dict]]:
    idx = text.find(section + ":")
    if idx < 0:
        return {}
    end = text.find("\n  m_", idx + len(section))
    if end < 0:
        end = len(text)
    sec = text[idx:end]
    best: dict[str, list[dict]] = {}
    for part in sec.split("  - curve:")[1:]:
        pm = re.search(r"path: ([^\n]+)", part)
        if not pm:
            continue
        path = pm.group(1).strip()
        mc = re.search(r"m_Curve:\n(.*?)(?=      m_PreInfinity:)", part, re.DOTALL)
        if not mc:
            continue
        keys = _parse_native_curve_keys(mc.group(1), rotation=rotation)
        if not keys:
            continue
        if path not in best or len(keys) > len(best[path]):
            best[path] = keys
    return best


def _float_key_line(
    time: float,
    value: float,
    in_slope: float,
    out_slope: float,
    template: str | None,
) -> str:
    in_w = out_w = "0"
    if template:
        im = re.search(r"inWeight: ([\d.]+)", template)
        om = re.search(r"outWeight: ([\d.]+)", template)
        if im:
            in_w = im.group(1)
        if om:
            out_w = om.group(1)
    return (
        f"{KEY_HDR}"
        f"        time: {time}\n"
        f"        value: {value}\n"
        f"        inSlope: {in_slope}\n"
        f"        outSlope: {out_slope}\n"
        f"        tangentMode: 0\n"
        f"        weightedMode: 0\n"
        f"        inWeight: {in_w}\n"
        f"        outWeight: {out_w}\n"
    )


def _curve_blob_from_keys(key_lines: Iterable[str]) -> str:
    lines = list(key_lines)
    blob = "".join(lines)
    if not blob.startswith(KEY_HDR):
        blob = KEY_HDR + blob
    return (
        "    curve:\n"
        "      serializedVersion: 2\n"
        f"      m_Curve:\n{blob}"
        "      m_PreInfinity: 2\n"
        "      m_PostInfinity: 2\n"
        "      m_RotationOrder: 4\n"
    )


def _float_curve_seam_closed(values: list[float], times: list[float], dt: float) -> bool:
    if len(times) < 2:
        return True
    if abs(times[-1] - times[-2] - dt) > TIME_TOL:
        return False
    return abs(values[-1] - values[0]) <= VAL_TOL


def _append_scalar_seam(
    times: list[float],
    values: list[float],
    in_slopes: list[float],
    out_slopes: list[float],
    dt: float,
    seam_value: float,
) -> None:
    if _float_curve_seam_closed(values, times, dt):
        return
    times.append(times[-1] + dt)
    values.append(seam_value)
    in_slopes.append(0.0)
    out_slopes.append(0.0)


def _template_key(entry: str) -> str | None:
    mc = re.search(r"m_Curve:\n(.*?)(?=      m_PreInfinity:)", entry, re.DOTALL)
    if not mc:
        return None
    parts = [p for p in mc.group(1).split(KEY_HDR) if p.strip()]
    return KEY_HDR + parts[0] if parts else None


def _replace_curve_in_entry(entry: str, key_lines: list[str]) -> str:
    cb = _curve_blob_from_keys(key_lines)
    # Replace only the curve blob; keep attribute/path/classID (Unity binds via attribute+path).
    m = re.search(
        r"    curve:\n.*?(?=\n    (?:attribute|classID):)",
        entry,
        re.DOTALL,
    )
    if not m:
        return entry
    return entry[: m.start()] + cb.rstrip("\n") + entry[m.end() :]


def _rotation_axis_keys(
    native: list[dict],
    axis_index: int,
    dt: float,
    flip: bool,
    template: str | None,
) -> list[str]:
    times = [k["time"] for k in native]
    values = [k["value"][axis_index] for k in native]
    ins = [k["in"][axis_index] for k in native]
    outs = [k["out"][axis_index] for k in native]
    seam_v = -values[0] if flip else values[0]
    _append_scalar_seam(times, values, ins, outs, dt, seam_v)
    return [
        _float_key_line(times[i], values[i], ins[i], outs[i], template)
        for i in range(len(times))
    ]


def sync_editor_curves_from_native(text: str) -> tuple[str, int]:
    rot_native = _collect_native_curves(text, "m_RotationCurves", rotation=True)
    pos_native = _collect_native_curves(text, "m_PositionCurves", rotation=False)
    if not rot_native and not pos_native:
        return text, 0

    m = re.search(r"\n  m_EditorCurves:\n", text)
    if not m:
        return text, 0
    end = text.find("\n  m_EulerEditorCurves:", m.end())
    if end < 0:
        end = text.find("\n  m_HasGenericRootTransform:", m.end())
    if end < 0:
        end = len(text)

    head = text[: m.start() + 1]
    sec = text[m.start() + 1 : end]
    tail = text[end:]
    entries = re.split(r"(?=  - serializedVersion: 2\n)", sec)
    if len(entries) <= 1:
        return text, 0

    dt = read_dt(text)
    flip_cache: dict[str, bool] = {}
    axis_map = {
        "m_LocalRotation.x": 0,
        "m_LocalRotation.y": 1,
        "m_LocalRotation.z": 2,
        "m_LocalRotation.w": 3,
        "m_LocalPosition.x": 0,
        "m_LocalPosition.y": 1,
        "m_LocalPosition.z": 2,
    }

    changed = 0
    out_entries: list[str] = [entries[0]]
    for entry in entries[1:]:
        pm = re.search(r"path: ([^\n]+)", entry)
        am = re.search(r"attribute: (m_Local[^\n]+)", entry)
        if not pm or not am:
            out_entries.append(entry)
            continue
        path = pm.group(1).strip()
        attr = am.group(1).strip()
        ai = axis_map.get(attr)
        if ai is None:
            out_entries.append(entry)
            continue

        if attr.startswith("m_LocalRotation.") and path in rot_native:
            native = rot_native[path]
            if path not in flip_cache:
                flip_cache[path] = sum(
                    native[0]["value"][j] * native[-1]["value"][j] for j in range(4)
                ) < 0.0
            key_lines = _rotation_axis_keys(
                native, ai, dt, flip_cache[path], _template_key(entry)
            )
            out_entries.append(_replace_curve_in_entry(entry, key_lines))
            changed += 1
            continue

        if attr.startswith("m_LocalPosition.") and path in pos_native:
            native = pos_native[path]
            times = [k["time"] for k in native]
            values = [k["value"][ai] for k in native]
            ins = [k["in"][ai] for k in native]
            outs = [k["out"][ai] for k in native]
            _append_scalar_seam(times, values, ins, outs, dt, values[0])
            key_lines = [
                _float_key_line(times[i], values[i], ins[i], outs[i], _template_key(entry))
                for i in range(len(times))
            ]
            out_entries.append(_replace_curve_in_entry(entry, key_lines))
            changed += 1
            continue

        out_entries.append(entry)

    if changed == 0:
        return text, 0
    return head + "".join(out_entries) + tail, changed


def close_editor_float_loop_seams(text: str, dt: float | None = None) -> tuple[str, int]:
    if dt is None:
        dt = read_dt(text)
    m = re.search(r"\n  m_EditorCurves:\n", text)
    if not m:
        return text, 0
    start = m.end()
    end = text.find("\n  m_EulerEditorCurves:", start)
    if end < 0:
        end = text.find("\n  m_HasGenericRootTransform:", start)
    if end < 0:
        end = len(text)

    head = text[: m.start() + 1]
    sec = text[m.start() + 1 : end]
    tail = text[end:]
    entries = re.split(r"(?=  - serializedVersion: 2\n)", sec)
    flip: dict[str, bool] = {}
    for entry in entries[1:]:
        pm = re.search(r"path: ([^\n]+)", entry)
        if not pm or "m_LocalRotation." not in entry:
            continue
        path = pm.group(1).strip()
        if path in flip:
            continue
        keys = re.findall(r"time: ([\d.]+)\n\s+value: ([\d.eE+-]+)", entry)
        if len(keys) < 1:
            continue
        dot = 0.0
        for e2 in entries[1:]:
            p2 = re.search(r"path: ([^\n]+)", e2)
            if not p2 or p2.group(1).strip() != path or "m_LocalRotation." not in e2:
                continue
            k2 = re.findall(r"time: ([\d.]+)\n\s+value: ([\d.eE+-]+)", e2)
            if k2:
                dot += float(k2[0][1]) * float(k2[-1][1])
        flip[path] = dot < 0.0

    changed = 0
    out: list[str] = [entries[0]]
    for entry in entries[1:]:
        keys = re.findall(r"time: ([\d.]+)\n\s+value: ([\d.eE+-]+)", entry)
        if len(keys) < 2:
            out.append(entry)
            continue
        times = [float(k[0]) for k in keys]
        values = [float(k[1]) for k in keys]
        if _float_curve_seam_closed(values, times, dt):
            out.append(entry)
            continue
        am = re.search(r"attribute: (m_LocalRotation\.[xyzw])", entry)
        pm = re.search(r"path: ([^\n]+)", entry)
        seam_v = values[0]
        if am and pm and flip.get(pm.group(1).strip(), False):
            seam_v = -seam_v
        mc = re.search(r"(m_Curve:\n)(.*?)(?=      m_PreInfinity:)", entry, re.DOTALL)
        if not mc:
            out.append(entry)
            continue
        parts = [p for p in mc.group(2).split(KEY_HDR) if p.strip()]
        template = KEY_HDR + parts[0] if parts else None
        new_blob = mc.group(2).rstrip() + _float_key_line(times[-1] + dt, seam_v, 0.0, 0.0, template)
        out.append(entry[: mc.start(2)] + new_blob + entry[mc.end(2) :])
        changed += 1

    if changed == 0:
        return text, 0
    return head + "".join(out) + tail, changed


def sync_animation_clip_stop_time(text: str) -> tuple[str, int]:
    """Extend m_StopTime through the loop-seam bridge frame on editor float curves."""
    times: list[float] = []
    bound = text.find("m_FloatCurves:")
    if bound > 0:
        times.extend(float(t) for t in re.findall(r"time: ([\d.]+)", text[:bound]))
    m = re.search(r"\n  m_EditorCurves:\n", text)
    if m:
        end = text.find("\n  m_EulerEditorCurves:", m.end())
        if end < 0:
            end = len(text)
        times.extend(float(t) for t in re.findall(r"time: ([\d.]+)", text[m.end() : end]))
    if not times:
        return text, 0
    max_time = max(times)
    stop_m = re.search(r"m_StopTime: ([\d.]+)", text)
    if not stop_m:
        return text, 0
    old = float(stop_m.group(1))
    if abs(old - max_time) <= TIME_TOL:
        return text, 0
    return re.sub(r"m_StopTime: [\d.]+", f"m_StopTime: {max_time}", text, count=1), 1


def postprocess_reduced_player_clip_yaml(text: str) -> tuple[str, int]:
    """After keyreduce: resync editor floats from native, then close loop seams."""
    import importlib.util
    from pathlib import Path

    spec = importlib.util.spec_from_file_location(
        "fix_anim_loop_seam",
        Path(__file__).with_name("fix-anim-loop-seam.py"),
    )
    loop = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    spec.loader.exec_module(loop)

    dt = read_dt(text)
    changed = 0
    text, n = sync_editor_curves_from_native(text)
    changed += n
    text, n = close_editor_float_loop_seams(text, dt)
    changed += n
    for section, rot in (
        ("m_RotationCurves", True),
        ("m_PositionCurves", False),
        ("m_ScaleCurves", False),
    ):
        text, n = loop.patch_section(text, section, rot, dt)
        changed += n
    text, n = sync_animation_clip_stop_time(text)
    changed += n
    return text, changed


def needs_loop_seam_close_yaml(text: str, seam_closed_native) -> bool:
    """Unity L2AnimClipPipeline.NeedsLoopSeamClose equivalent for committed YAML."""
    dt = read_dt(text)
    stop_m = re.search(r"m_StopTime: ([\d.]+)", text)
    stop_time = float(stop_m.group(1)) if stop_m else None
    for section, rot in (
        ("m_RotationCurves", True),
        ("m_PositionCurves", False),
        ("m_ScaleCurves", False),
    ):
        idx = text.find(section + ":")
        if idx < 0:
            continue
        end = text.find("\n  m_", idx + len(section))
        sec = text[idx:end]
        for part in sec.split("  - curve:")[1:]:
            mc = re.search(r"m_Curve:\n(.*?)(?=      m_PreInfinity:)", part, re.DOTALL)
            if not mc:
                continue
            key_blocks = [p for p in mc.group(1).split(KEY_HDR) if p.strip()]
            if len(key_blocks) >= 2 and not seam_closed_native(key_blocks, dt, rot):
                return True

    m = re.search(r"\n  m_EditorCurves:\n", text)
    if not m:
        return False
    end = text.find("\n  m_EulerEditorCurves:", m.end())
    sec = text[m.end() : end]
    for entry in sec.split("  - serializedVersion: 2\n")[1:]:
        keys = re.findall(r"time: ([\d.]+)\n\s+value: ([\d.eE+-]+)", entry)
        if stop_time is not None:
            keys = [(t, v) for t, v in keys if float(t) <= stop_time + TIME_TOL]
        if len(keys) < 2:
            continue
        times = [float(k[0]) for k in keys]
        values = [float(k[1]) for k in keys]
        if not _float_curve_seam_closed(values, times, dt):
            return True
    return False