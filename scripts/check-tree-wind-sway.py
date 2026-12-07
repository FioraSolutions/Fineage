#!/usr/bin/env python3
"""Fail CI when the shared tree sway path is dropped or a tree material stops swaying.

Regression 997480fe24 moved every tree material off the foliage shader onto a static
modulate shader and the crowns froze. The fix lives in the shared tree family, so the
guard is structural: the header must keep one wind entry point, both shaders must
displace through it, and every shipped speaking_tree_t material must stay on that
family with the original UStaticMesh.Frequency.

Run with --fix to re-apply the stored amplitude/frequency to the shipped materials.
"""
from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
WORLD = ROOT / "l2-unity/Assets/Resources/Data/Shaders/World"
COMMON = WORLD / "L2TreeCommon.hlsl"
LEAF = WORLD / "L2TreeLeafModulate2X.shader"
BARK = WORLD / "L2TreeModulate2X.shader"
TREE_MATERIALS = ROOT / "l2-unity/Assets/Resources/Data/Textures/speaking_tree_t/Materials"

WIND_GLOBAL = "_L2WindDirection"
SWAY_FN = "L2_TreeSwayWorld"
REQUIRED_HEADER = ["_SwayAmplitude", "_SwaySpeed"]

FREQUENCY = 15.0
# One sway for the whole tree actor: the original rotates AActor, so bark travels with the
# crown. A planted trunk under a moving crown is the "extra static trunk" artefact.
LEAF_AMPLITUDE = 2.5
BARK_AMPLITUDE = 2.5


def fail(messages: list[str]) -> int:
    for message in messages:
        print("tree-wind-sway: " + message, file=sys.stderr)
    return 1


def check_header() -> list[str]:
    text = COMMON.read_text(encoding="utf-8")
    problems = []
    if WIND_GLOBAL not in text:
        problems.append(COMMON.name + " no longer declares " + WIND_GLOBAL)
    if SWAY_FN + "(" not in text:
        problems.append(COMMON.name + " lost " + SWAY_FN)
    for name in REQUIRED_HEADER:
        if name not in text:
            problems.append(COMMON.name + " lost " + name)
    return problems


def check_shader(path: Path) -> list[str]:
    text = path.read_text(encoding="utf-8")
    problems = []
    if "#include \"L2TreeCommon.hlsl\"" not in text:
        problems.append(path.name + " does not include L2TreeCommon.hlsl")
    if SWAY_FN + "(" not in text:
        problems.append(path.name + " does not displace through " + SWAY_FN)
    if "GetVertexPositionInputs(IN.positionOS.xyz)" in text:
        problems.append(path.name + " transforms the raw object position, so the sway is invisible")
    return problems


def check_leaf_state() -> list[str]:
    text = LEAF.read_text(encoding="utf-8")
    problems = []
    if "SrcAlpha OneMinusSrcAlpha" not in text:
        problems.append(LEAF.name + " lost the original SrcAlpha/InvSrcAlpha blend")
    # Every speaking_tree_t leaf dumps ZWrite=false and renders transparent. #2010 read
    # that as ZWrite=true, moved the crown to AlphaTest and wrote depth; the alpha-0 half
    # of each quad then punched opaque rectangles into the depth buffer and the crown
    # rendered as square plates. Guard the render state, not the dump's ZWrite line.
    if "ZWrite Off" not in text:
        problems.append(LEAF.name + " must keep ZWrite Off; a depth-writing crown renders as square plates")
    if '"Queue" = "Transparent"' not in text:
        problems.append(LEAF.name + " belongs in the Transparent queue, not AlphaTest")
    if "_L2TreatAsTwoSided" not in text:
        problems.append(LEAF.name + " lost TreatAsTwoSided backface lighting")
    if "FRONT_FACE_SEMANTIC" not in text:
        problems.append(LEAF.name + " cannot tell a backface without FRONT_FACE_SEMANTIC")
    if "1e-5" not in text:
        problems.append(LEAF.name + " must make AlphaTest GREATER strict (clip keeps alpha 0)")
    return problems


def set_float(block: str, name: str, value: float) -> tuple[str, bool]:
    pattern = re.compile(r"(- " + re.escape(name) + r": )([-0-9.eE+]+)")
    match = pattern.search(block)
    text = "%.4g" % value
    if match:
        return block[: match.start()] + match.group(1) + text + block[match.end():], True

    floats = re.search(r"(\n(\s*)m_Floats:\n)((?:\s*- [^\n]*\n)*)", block)
    if not floats:
        return block, False
    indent = floats.group(2)
    if not indent:
        indent = "    "
    body = floats.group(3)
    lines = [line for line in body.splitlines(keepends=True)]
    entry = indent + "- " + name + ": " + text + "\n"
    lines.append(entry)
    lines.sort(key=lambda line: line.strip())
    rebuilt = floats.group(1) + "".join(lines)
    return block[: floats.start()] + rebuilt + block[floats.end():], True


def check_materials(fix: bool) -> list[str]:
    problems = []
    if not TREE_MATERIALS.is_dir():
        return [str(TREE_MATERIALS) + " is missing"]
    for mat in sorted(TREE_MATERIALS.glob("*.mat")):
        text = mat.read_text(encoding="utf-8", errors="replace")
        rel = mat.relative_to(ROOT)
        shader = re.search(r"m_Shader: \{fileID: \d+, guid: (\w+)", text)
        if not shader:
            problems.append(str(rel) + " has no shader reference")
            continue
        is_leaf = "leaf" in mat.stem.lower()
        want_guid = "c4d8a2e17b5f4c93a6e0d1f284b7590a" if is_leaf else "a9c3e7b14f8d42c0b6e15a94d2c78f01"
        if shader.group(1) != want_guid:
            problems.append(str(rel) + " left the L2/World/Tree* family (sway would freeze again)")
            continue

        amplitude = LEAF_AMPLITUDE if is_leaf else BARK_AMPLITUDE
        updated, found = set_float(text, "_SwayAmplitude", amplitude)
        updated, found_speed = set_float(updated, "_SwaySpeed", FREQUENCY)
        if not (found and found_speed):
            missing = "_SwayAmplitude" if not found else "_SwaySpeed"
            if fix:
                problems.append(str(rel) + " cannot be fixed: shader has no " + missing)
            else:
                problems.append(str(rel) + " has no " + missing + " (run --fix)")
            continue
        if updated != text:
            if fix:
                mat.write_text(updated, encoding="utf-8")
            else:
                problems.append(str(rel) + " has a stale sway amplitude/frequency (run --fix)")
    return problems


def main(argv: list[str]) -> int:
    fix = "--fix" in argv
    problems: list[str] = []
    problems += check_header()
    for shader in (LEAF, BARK):
        problems += check_shader(shader)
    problems += check_leaf_state()
    problems += check_materials(fix)
    if problems:
        return fail(problems)
    print("tree-wind-sway: shared sway path intact across " + str(len(list(TREE_MATERIALS.glob("*.mat")))) + " materials")
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
