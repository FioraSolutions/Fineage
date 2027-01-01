"""Parse Unity .anim YAML for Shield_L_Bone without catastrophic regex backtracking."""
from __future__ import annotations

import hashlib
import math
import re
from pathlib import Path

BONE = "Shield_L_Bone"
ROT_ATTR_PREFIX = "    attribute: m_LocalRotation."
CURVE_TRAILER_LINES = (
    "      m_PreInfinity: 2",
    "      m_PostInfinity: 2",
    "      m_RotationOrder: 4",
)


def count_curve_trailers(text: str) -> dict[str, int]:
    lines = text.splitlines()
    return {
        "m_PreInfinity": sum(1 for line in lines if line == CURVE_TRAILER_LINES[0]),
        "m_PostInfinity": sum(1 for line in lines if line == CURVE_TRAILER_LINES[1]),
        "m_RotationOrder": sum(1 for line in lines if line == CURVE_TRAILER_LINES[2]),
    }


def find_shield_bone_path(text: str) -> str | None:
    for line in text.splitlines():
        if line.startswith("    path: ") and line.rstrip().endswith("/" + BONE):
            return line[len("    path: ") :].strip()
    return None


def _editor_curve_block_before_marker(text: str, marker: str, lookback: int = 12000) -> str | None:
    idx = text.find(marker)
    if idx < 0:
        return None
    chunk = text[max(0, idx - lookback) : idx]
    start = chunk.rfind("  - serializedVersion: 2\n    curve:")
    if start < 0:
        return None
    return chunk[start:]


def _native_shield_quat_keys(text: str, bone_path: str) -> list[tuple[float, dict[str, float]]] | None:
    lines = text.splitlines()
    i = 0
    while i < len(lines):
        if lines[i] != "  - curve:":
            i += 1
            continue
        j = i + 1
        path_val = None
        while j < len(lines):
            if lines[j].startswith("    path: "):
                path_val = lines[j][len("    path: ") :].strip()
                break
            if lines[j] == "  - curve:" or lines[j].startswith("  m_Compressed:"):
                break
            j += 1
        if path_val == bone_path:
            curve_start = None
            for k in range(i, min(j + 80, len(lines))):
                if lines[k] == "      m_Curve:":
                    curve_start = k + 1
                    break
            if curve_start is None:
                return None
            keys: list[tuple[float, dict[str, float]]] = []
            pat = re.compile(
                r"        time: ([0-9.]+)\n"
                r"        value: \{x: ([^,]+), y: ([^,]+), z: ([^,]+), w: ([^}]+)\}"
            )
            block = "\n".join(lines[curve_start : min(curve_start + 500, len(lines))])
            for m in pat.finditer(block):
                t = float(m.group(1))
                q = {
                    "x": float(m.group(2)),
                    "y": float(m.group(3)),
                    "z": float(m.group(4)),
                    "w": float(m.group(5)),
                }
                keys.append((t, qnorm(q)))
            return keys if keys else None
        i += 1
    return None


def sample_shield_quat_at(text: str, bone_path: str, time: float) -> dict[str, float] | None:
    has_editor = any(
        f"{ROT_ATTR_PREFIX}{comp}\n    path: {bone_path}\n" in text for comp in "xyzw"
    )
    if has_editor:
        wc = {}
        for c in "xyzw":
            v = editor_float_value_at(text, bone_path, c, time)
            if v is None:
                return _eval_native_shield_quat_at(text, bone_path, time)
            wc[c] = v
        return qnorm(wc)
    return _eval_native_shield_quat_at(text, bone_path, time)


def _eval_native_shield_quat_at(text: str, bone_path: str, time: float) -> dict[str, float] | None:
    keys = _native_shield_quat_keys(text, bone_path)
    if not keys:
        return None
    if time <= keys[0][0]:
        return keys[0][1]
    for i in range(1, len(keys)):
        if time <= keys[i][0]:
            t0, q0 = keys[i - 1]
            t1, q1 = keys[i]
            u = (time - t0) / (t1 - t0) if t1 > t0 else 0.0
            return qnorm({c: q0[c] + (q1[c] - q0[c]) * u for c in "xyzw"})
    return keys[-1][1]


def editor_float_value_at(text: str, bone_path: str, comp: str, time: float = 0.0) -> float | None:
    marker = f"{ROT_ATTR_PREFIX}{comp}\n    path: {bone_path}\n"
    block = _editor_curve_block_before_marker(text, marker)
    if not block:
        return None
    curve_start = block.find("      m_Curve:\n")
    if curve_start < 0:
        return None
    keys_text = block[curve_start:]
    time_pat = re.compile(
        rf"      - serializedVersion: 3\n        time: ({re.escape(str(time)) if time == int(time) else '[0-9.]+'})\n        value: ([^\n]+)"
    )
    if time == 0.0:
        time_pat = re.compile(r"      - serializedVersion: 3\n        time: 0\n        value: ([^\n]+)")
        m = time_pat.search(keys_text)
        return float(m.group(1)) if m else None
    m = re.search(rf"        time: {time}\n        value: ([^\n]+)", keys_text)
    return float(m.group(1)) if m else None


def unity_wait_quat_from_clip_text(text: str) -> dict[str, float] | None:
    path = find_shield_bone_path(text)
    if not path:
        return None
    wc = {}
    for comp in "xyzw":
        v = editor_float_value_at(text, path, comp, 0.0)
        if v is None:
            return None
        wc[comp] = v
    return qnorm(wc)


def qnorm(q: dict[str, float]) -> dict[str, float]:
    n = math.sqrt(sum(q[k] * q[k] for k in "xyzw")) or 1.0
    return {k: q[k] / n for k in "xyzw"}


def qmul(a: dict[str, float], b: dict[str, float]) -> dict[str, float]:
  ax, ay, az, aw = a["x"], a["y"], a["z"], a["w"]
  bx, by, bz, bw = b["x"], b["y"], b["z"], b["w"]
  return qnorm(
      {
          "x": aw * bx + ax * bw + ay * bz - az * by,
          "y": aw * by - ax * bz + ay * bw + az * bx,
          "z": aw * bz + ax * by - ay * bx + az * bw,
          "w": aw * bw - ax * bx - ay * by - az * bz,
      }
  )


def qconj(q: dict[str, float]) -> dict[str, float]:
    return {"x": -q["x"], "y": -q["y"], "z": -q["z"], "w": q["w"]}


RETAIL_LOCOMOTION_CYCLE_FRAMES = 20


def convert_retail_shield_to_unity(
    retail_local: dict[str, float],
    retail_wait: dict[str, float] | None = None,
    unity_wait: dict[str, float] | None = None,
) -> dict[str, float]:
    """UKX local → Unity clip local: (x, y, -z, w), normalized (L2AnimClipPipeline.ConvertRetailShieldLocalToUnity)."""
    q = qnorm(retail_local)
    return qnorm({"x": q["x"], "y": q["y"], "z": -q["z"], "w": q["w"]})


def _strip_native_rotation_blocks(text: str, bone_path: str) -> str:
    lines = text.splitlines(keepends=True)
    out: list[str] = []
    i = 0
    while i < len(lines):
        if lines[i] == "  - curve:\n":
            j = i + 1
            path_line = None
            while j < len(lines):
                if lines[j].startswith("    path: "):
                    path_line = lines[j].strip()
                    break
                if lines[j].startswith("  - curve:") or lines[j].startswith("  m_Compressed:"):
                    break
                j += 1
            if path_line == f"path: {bone_path}":
                i = j + 1
                continue
        out.append(lines[i])
        i += 1
    return "".join(out)


def _strip_editor_rotation_blocks(text: str, bone_path: str) -> str:
    marker_path = f"    path: {bone_path}\n"
    lines = text.splitlines(keepends=True)
    out: list[str] = []
    i = 0
    while i < len(lines):
        if lines[i].startswith(ROT_ATTR_PREFIX) and i + 1 < len(lines) and lines[i + 1] == marker_path:
            # walk back to block start
            k = len(out) - 1
            while k >= 0 and out[k] != "  - serializedVersion: 2\n":
                k -= 1
            if k >= 0:
                del out[k:]
            i += 2
            while i < len(lines) and not lines[i].startswith("  - serializedVersion: 2\n") and lines[i] != "  m_EulerEditorCurves:\n":
                i += 1
            continue
        out.append(lines[i])
        i += 1
    return "".join(out)


def digest_excluding_shield_rotation(text: str) -> str:
    path = find_shield_bone_path(text)
    if not path:
        return hashlib.sha256(text.encode("utf-8")).hexdigest()
    stripped = _strip_native_rotation_blocks(text, path)
    stripped = _strip_editor_rotation_blocks(stripped, path)
    return hashlib.sha256(stripped.encode("utf-8")).hexdigest()


def digest_file(path: Path) -> str:
    return digest_excluding_shield_rotation(path.read_text(encoding="utf-8", errors="replace"))