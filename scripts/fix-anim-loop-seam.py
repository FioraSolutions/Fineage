#!/usr/bin/env python3
"""Close UE→Unity loop seams on standalone .anim YAML (native m_RotationCurves / m_PositionCurves).

Matches L2AnimClipPipeline.CloseLoopSeam native-curve policy for batch use without Unity.
"""
from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
_SCRIPTS = ROOT / "scripts"
if str(_SCRIPTS) not in sys.path:
    sys.path.insert(0, str(_SCRIPTS))
ANIM_ROOT = ROOT / "l2-unity" / "Assets" / "Resources" / "Data" / "Animations"
DT_DEFAULT = 1.0 / 24.0
TIME_TOL = 1e-5
VAL_TOL = 1e-4


def read_sample_rate(text: str) -> float:
    m = re.search(r"m_SampleRate: (\d+)", text)
    return 1.0 / float(m.group(1)) if m else DT_DEFAULT


def vec4_from_block(block: str, field: str) -> tuple[float, float, float, float]:
    pat = rf"{field}: {{x: ([^,]+), y: ([^,]+), z: ([^,]+), w: ([^}}]+)}}"
    m = re.search(pat, block)
    if not m:
        return (0.0, 0.0, 0.0, 1.0)
    return tuple(float(x.strip()) for x in m.groups())


def vec3_from_block(block: str, field: str) -> tuple[float, float, float]:
    pat = rf"{field}: {{x: ([^,]+), y: ([^,]+), z: ([^}}]+)}}"
    m = re.search(pat, block)
    if not m:
        return (0.0, 0.0, 0.0)
    return tuple(float(x.strip()) for x in m.groups())


def quat_dot(a: tuple[float, float, float, float], b: tuple[float, float, float, float]) -> float:
    return a[0] * b[0] + a[1] * b[1] + a[2] * b[2] + a[3] * b[3]


def seam_closed_key_blocks(key_blocks: list[str], dt: float, rotation: bool) -> bool:
    if len(key_blocks) < 2:
        return True
    first = key_blocks[0]
    prev = key_blocks[-2]
    last = key_blocks[-1]
    t_last = float(re.search(r"time: ([\d.]+)", last).group(1))
    t_prev = float(re.search(r"time: ([\d.]+)", prev).group(1))
    if abs(t_last - t_prev - dt) <= TIME_TOL:
        if rotation:
            q0 = vec4_from_block(first, "value")
            q1 = vec4_from_block(last, "value")
            if quat_dot(q0, q1) > 1.0 - VAL_TOL:
                return True
        else:
            v0 = vec3_from_block(first, "value")
            v1 = vec3_from_block(last, "value")
            if sum((a - b) ** 2 for a, b in zip(v0, v1)) <= VAL_TOL * VAL_TOL:
                return True
    if rotation:
        q0 = vec4_from_block(first, "value")
        q1 = vec4_from_block(last, "value")
        return quat_dot(q0, q1) > 1.0 - VAL_TOL
    v0 = vec3_from_block(first, "value")
    v1 = vec3_from_block(last, "value")
    return sum((a - b) ** 2 for a, b in zip(v0, v1)) <= VAL_TOL * VAL_TOL


def append_seam_key(key_blocks: list[str], dt: float, rotation: bool) -> list[str]:
    if seam_closed_key_blocks(key_blocks, dt, rotation):
        return key_blocks
    first = key_blocks[0]
    last = key_blocks[-1]
    t_end = float(re.search(r"time: ([\d.]+)", last).group(1))
    t_new = t_end + dt
    new_key = re.sub(
        r"time: [\d.]+",
        f"time: {t_new}",
        first,
        count=1,
    )
    if rotation:
        q0 = vec4_from_block(first, "value")
        q1 = vec4_from_block(last, "value")
        if quat_dot(q0, q1) < 0:
            q0 = (-q0[0], -q0[1], -q0[2], -q0[3])
            rep = f"value: {{x: {q0[0]}, y: {q0[1]}, z: {q0[2]}, w: {q0[3]}}}"
            new_key = re.sub(
                r"value: \{x: [^}]+\}",
                rep,
                new_key,
                count=1,
            )
    new_key = re.sub(
        r"(inSlope|outSlope): \{x: [^}]+\}",
        r"\1: {x: 0, y: 0, z: 0, w: 0}",
        new_key,
    )
    new_key = re.sub(r"tangentMode: \d+", "tangentMode: 0", new_key)
    new_key = re.sub(r"weightedMode: \d+", "weightedMode: 0", new_key)
    return key_blocks + [new_key]


def patch_curve_block(curve_block: str, dt: float, rotation: bool) -> tuple[str, bool]:
    m_curve = re.search(r"m_Curve:\n(.*?)(?=      m_PreInfinity:)", curve_block, re.DOTALL)
    if not m_curve:
        return curve_block, False
    prefix = curve_block[: m_curve.start(1)]
    keys_blob = m_curve.group(1)
    key_parts = keys_blob.split("      - serializedVersion: 3\n")
    key_blocks = [p for p in key_parts if p.strip()]
    new_keys = append_seam_key(key_blocks, dt, rotation)
    if new_keys == key_blocks:
        return curve_block, False
    rebuilt = "      - serializedVersion: 3\n".join(new_keys)
    if rebuilt and not rebuilt.startswith("      - serializedVersion: 3"):
        rebuilt = "      - serializedVersion: 3\n" + rebuilt
    suffix = curve_block[m_curve.end(1) :]
    return prefix + rebuilt + suffix, True


def patch_section(text: str, section: str, rotation: bool, dt: float) -> tuple[str, int]:
    idx = text.find(section + ":")
    if idx < 0:
        return text, 0
    end = text.find("\n  m_", idx + len(section))
    if end < 0:
        end = len(text)
    head = text[:idx]
    sec = text[idx:end]
    tail = text[end:]
    parts = sec.split("  - curve:")
    if len(parts) <= 1:
        return text, 0
    out = [parts[0]]
    changed = 0
    for part in parts[1:]:
        block = "  - curve:" + part
        new_block, did = patch_curve_block(block, dt, rotation)
        if did:
            changed += 1
        out.append(new_block[len("  - curve:") :])
    new_sec = "  - curve:".join(out)
    return head + new_sec + tail, changed


def float_keys_animated(block: str) -> bool:
    vals = [float(m.group(1)) for m in re.finditer(r"^\s+value: ([\d.eE+-]+)\s*$", block, re.M)]
    if len(vals) <= 1:
        return False
    v0 = vals[0]
    tol = 1e-6
    return any(abs(v - v0) > tol for v in vals[1:])


def strip_editor_child_bone_translations(text: str) -> tuple[str, int]:
    m = re.search(r"\n  m_EditorCurves:\n", text)
    if not m:
        return text, 0
    start = m.end()
    end = text.find("\n  m_EulerEditorCurves:", start)
    if end < 0:
        end = text.find("\n  m_HasGenericRootTransform:", start)
    if end < 0:
        end = len(text)
    head = text[: m.end()]
    sec = text[start:end]
    tail = text[end:]
    entries = re.split(r"(?=  - serializedVersion: 2\n)", sec)
    strip_paths: set[str] = set()
    for entry in entries:
        if "m_LocalPosition" not in entry:
            continue
        pm = re.search(r"path: ([^\n]+)", entry)
        if not pm:
            continue
        path = pm.group(1).replace("\\", "/")
        if "/bip01/" not in path or path.endswith("/bip01"):
            continue
        if float_keys_animated(entry):
            strip_paths.add(path)
    if not strip_paths:
        return text, 0
    removed = 0
    kept: list[str] = []
    for entry in entries:
        if not entry:
            continue
        pm = re.search(r"path: ([^\n]+)", entry)
        am = re.search(r"attribute: m_LocalPosition\.", entry)
        if pm and am:
            path = pm.group(1).replace("\\", "/")
            if path in strip_paths:
                removed += 1
                continue
        kept.append(entry)
    return head + "".join(kept) + tail, removed


def position_keys_animated(part: str) -> bool:
    vals = re.findall(
        r"value: \{x: ([^,]+), y: ([^,]+), z: ([^}]+)\}",
        part,
    )
    if len(vals) <= 1:
        return False
    v0 = tuple(float(x.strip()) for x in vals[0])
    tol = 1e-6
    for v in vals[1:]:
        vt = tuple(float(x.strip()) for x in v)
        if sum((a - b) ** 2 for a, b in zip(v0, vt)) > tol * tol:
            return True
    return False


def strip_child_bone_translations(text: str) -> tuple[str, int]:
    idx = text.find("\n  m_PositionCurves:")
    if idx >= 0:
        idx += 1
    else:
        idx = text.find("m_PositionCurves:")
    if idx < 0:
        return text, 0
    end = text.find("\n  m_RotationCurves:", idx)
    if end < 0:
        end = text.find("\n  m_ScaleCurves:", idx)
    if end < 0:
        end = len(text)
    head, sec, tail = text[:idx], text[idx:end], text[end:]
    parts = sec.split("  - curve:")
    if len(parts) <= 1:
        return text, 0
    out = [parts[0]]
    removed = 0
    for part in parts[1:]:
        pm = re.search(r"path: ([^\n]+)", part)
        path = pm.group(1).replace("\\", "/") if pm else ""
        if (
            "/bip01/" in path
            and not path.endswith("/bip01")
            and position_keys_animated(part)
        ):
            removed += 1
            continue
        out.append(part)
    if removed == 0:
        return text, 0
    return head + "  - curve:".join(out) + tail, removed


def should_loop_clip(name: str) -> bool:
    n = name.lower()
    if ".ao_" in n:
        n = n.split(".ao_", 1)[1]
    if "spwait" in n or "social" in n or "atk01" in n:
        return False
    if "death" in n and "deathwait" not in n and "atkwait" not in n:
        return False
    return any(x in n for x in ("wait", "walk", "run", "swim"))


def process_file(path: Path) -> tuple[bool, int]:
    text = path.read_text(encoding="utf-8", errors="replace")
    name = path.stem
    dt = read_sample_rate(text)
    total = 0
    text, n = strip_child_bone_translations(text)
    total += n
    text, n = strip_editor_child_bone_translations(text)
    total += n
    if not should_loop_clip(name):
        if total == 0:
            return False, 0
        path.write_text(text, encoding="utf-8")
        return True, total
    text, n = patch_section(text, "m_RotationCurves", True, dt)
    total += n
    text, n = patch_section(text, "m_PositionCurves", False, dt)
    total += n
    text, n = patch_section(text, "m_ScaleCurves", False, dt)
    total += n
    from anim_clip_editor_sync import (
        close_editor_float_loop_seams,
        sync_editor_curves_from_native,
    )

    text, n = sync_editor_curves_from_native(text)
    total += n
    text, n = close_editor_float_loop_seams(text, dt)
    total += n
    if total == 0:
        return False, 0
    max_time = max(float(t) for t in re.findall(r"time: ([\d.]+)", text[: text.find("m_FloatCurves:")]))
    text = re.sub(r"m_StopTime: [\d.]+", f"m_StopTime: {max_time}", text, count=1)
    path.write_text(text, encoding="utf-8")
    return True, total


def main(argv: list[str]) -> int:
    folder = ANIM_ROOT
    if len(argv) > 1:
        folder = Path(argv[1])
    changed_files = 0
    curves = 0
    for path in sorted(folder.rglob("*.anim")):
        rel = path.relative_to(ROOT)
        if "Fighter/MFighter/Clips" not in str(rel).replace("\\", "/"):
            continue
        touched, n = process_file(path)
        if touched:
            changed_files += 1
            curves += n
            print(f"patched {rel} curves={n}")
    print(f"loop-seam batch: files={changed_files} curvePatches={curves}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv))