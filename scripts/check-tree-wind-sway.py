#!/usr/bin/env python3
"""Guard the tree shader family against the invented vertex sway coming back.

The original client sways a StaticMesh by turning the whole actor (FWind::Sway, gated by
UStaticMesh.bSwayObject), implemented once in L2StaticMeshSwaySystem. #2000/#2007 had added a
shader-side crown displacement with an authored 2.5 degree lean and a "cycles per minute"
reading of Frequency; none of that is original, so the tree shaders must carry no wind or
sway term at all. Every shipped speaking_tree_t material must stay on the L2/World/Tree* family,
and the leaf render state still comes from the material props.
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

# Tokens of the removed shader-side sway. None may come back in the tree family.
FORBIDDEN = ["L2_TreeSwayWorld", "_SwayAmplitude", "_SwaySpeed", "_L2WindDirection", "_L2WindVector"]


def fail(messages: list[str]) -> int:
    for message in messages:
        print("tree-wind-sway: " + message, file=sys.stderr)
    return 1


def check_no_shader_sway(path: Path) -> list[str]:
    text = path.read_text(encoding="utf-8")
    problems = []
    for token in FORBIDDEN:
        if token in text:
            problems.append(path.name + " still has the invented vertex sway (" + token + "); "
                            "trees sway through L2StaticMeshSwaySystem only")
    if path.suffix == ".shader" and "#include \"L2TreeCommon.hlsl\"" not in text:
        problems.append(path.name + " does not include L2TreeCommon.hlsl")
    return problems


def check_leaf_state() -> list[str]:
    text = LEAF.read_text(encoding="utf-8")
    problems = []
    if "Blend [_SrcBlend] [_DstBlend]" not in text:
        problems.append(LEAF.name + " must take its blend from the material (Shader.OutputBlending)")
    if "Blend SrcAlpha OneMinusSrcAlpha" in text:
        problems.append(LEAF.name + " hardcodes a blend pair")
    if "clip(a - _Cutoff - 1e-5)" not in text:
        problems.append(LEAF.name + " must make AlphaFunc GREATER strict (alpha == ref is discarded)")
    # #2010: the original leaf shader is AlphaTest + ZWrite=true, and TreatAsTwoSided
    # lights the backface. A hard-coded `ZWrite Off` (or a missing normal flip) renders
    # the crown as flat cardboard, so guard the mechanism instead of the old constant.
    if "ZWrite [_ZWrite]" not in text:
        problems.append(LEAF.name + " must take ZWrite from the material, not a constant")
    if "_L2TreatAsTwoSided" not in text:
        problems.append(LEAF.name + " lost TreatAsTwoSided backface lighting")
    if "FRONT_FACE_SEMANTIC" not in text:
        problems.append(LEAF.name + " cannot tell a backface without FRONT_FACE_SEMANTIC")
    return problems


def check_materials() -> list[str]:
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
            problems.append(str(rel) + " left the L2/World/Tree* family")
    return problems


def main(argv: list[str]) -> int:
    problems: list[str] = []
    for path in (COMMON, LEAF, BARK):
        problems += check_no_shader_sway(path)
    problems += check_leaf_state()
    problems += check_materials()
    if problems:
        return fail(problems)
    print("tree-wind-sway: no shader-side sway; " + str(len(list(TREE_MATERIALS.glob("*.mat")))) + " tree materials on the family")
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
