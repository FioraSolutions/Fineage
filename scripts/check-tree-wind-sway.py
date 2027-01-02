#!/usr/bin/env python3
"""Guard retail tree materials against shader crown sway and stale imports (#2004).

Sway motion is actor-level (L2StaticMeshSwaySystem + ue2-staticmesh-sway.tsv). Tree shaders
must not displace vertices. Every material used on a swaying mesh slot must stay on the
L2/World/Tree* family with serialized _SwaySpeed matching retail Frequency (bark = 1.0).
"""
from __future__ import annotations

import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
LIB = ROOT / "scripts" / "lib"
if str(LIB) not in sys.path:
    sys.path.insert(0, str(LIB))

import tree_sway_materials as tsm  # noqa: E402

WORLD = ROOT / "l2-unity/Assets/Resources/Data/Shaders/World"
COMMON = WORLD / "L2TreeCommon.hlsl"
LEAF = WORLD / "L2TreeLeafModulate2X.shader"
BARK = WORLD / "L2TreeModulate2X.shader"

SCRIPTS = ROOT / "l2-unity/Assets/Scripts"
EDITOR = ROOT / "l2-unity/Assets/Editor"
# Shader-side crown displacement and C# wind uniforms must not return.
FORBIDDEN_SHADER = ["L2_TreeSwayWorld", "_L2WindDirection", "_L2WindVector", "_SwayAmplitude"]
FORBIDDEN_CSHARP = FORBIDDEN_SHADER + ["_SwaySpeed"]
CSHARP_ALLOW = {
    "L2StaticMeshSwayMaterialMetadata.cs",
    "TreeWindSwayEditModeTests.cs",
    "TreeSwayMaterialCoverageEditModeTests.cs",
}


def fail(messages: list[str]) -> int:
    for message in messages:
        print("tree-wind-sway: " + message, file=sys.stderr)
    return 1


def check_shaders_have_no_crown_sway() -> list[str]:
    problems = []
    for path in (COMMON, LEAF, BARK):
        text = path.read_text(encoding="utf-8", errors="replace")
        for token in FORBIDDEN_SHADER:
            if token in text:
                problems.append(path.name + " still carries invented shader sway (" + token + ")")
        if "L2_TreeSwayWorld" in text:
            problems.append(path.name + " must not displace vertices")
    return problems


def check_no_csharp_feeds_shader_sway() -> list[str]:
    problems = []
    for root in (SCRIPTS, EDITOR):
        for path in sorted(root.rglob("*.cs")):
            if path.name in CSHARP_ALLOW:
                continue
            text = path.read_text(encoding="utf-8", errors="replace")
            for token in FORBIDDEN_CSHARP:
                if token in text:
                    problems.append(
                        str(path.relative_to(ROOT))
                        + " feeds invented shader sway ("
                        + token
                        + "); trees sway through L2StaticMeshSwaySystem only"
                    )
    return problems


def check_leaf_state() -> list[str]:
    text = LEAF.read_text(encoding="utf-8")
    problems = []
    if "Blend [_SrcBlend] [_DstBlend]" not in text:
        problems.append(LEAF.name + " must take its blend from the material (Shader.OutputBlending)")
    if "Blend SrcAlpha OneMinusSrcAlpha" in text:
        problems.append(LEAF.name + " hardcodes a blend pair")
    if "clip(a - _Cutoff - 1e-5)" not in COMMON.read_text(encoding="utf-8"):
        problems.append(COMMON.name + " must make AlphaFunc GREATER strict (alpha == ref is discarded)")
    if text.count("L2_TreeLeafCutoutAlpha(") < 3:
        problems.append(LEAF.name + " forward, DepthOnly and DepthNormalsOnly must all use L2_TreeLeafCutoutAlpha")
    if "ZWrite [_ZWrite]" not in text:
        problems.append(LEAF.name + " must take ZWrite from the material, not a constant")
    if "_L2TreatAsTwoSided" not in text:
        problems.append(LEAF.name + " lost TreatAsTwoSided backface lighting")
    if "FRONT_FACE_SEMANTIC" not in text:
        problems.append(LEAF.name + " cannot tell a backface without FRONT_FACE_SEMANTIC")
    return problems


def check_sway_materials() -> list[str]:
    problems: list[str] = []
    try:
        expectations = tsm.load_slot_expectations(require_mat_on_disk=True)
    except SystemExit as ex:
        return [str(ex)]
    checked = 0
    for _key, exp in sorted(expectations.items()):
        mat_path = exp.mat_path
        if mat_path is None or not mat_path.is_file():
            continue
        checked += 1
        rel = mat_path.relative_to(ROOT)
        want_guid = tsm.shader_guid_for_family(exp.family)
        got_guid = tsm.read_mat_shader_guid(mat_path)
        if got_guid != want_guid:
            problems.append(f"{rel} shader guid {got_guid} expected {want_guid} ({exp.family})")
        got_speed = tsm.read_mat_sway_speed(mat_path)
        if got_speed is None:
            problems.append(f"{rel} missing serialized _SwaySpeed (want {exp.sway_speed})")
        elif abs(got_speed - exp.sway_speed) > 1e-3:
            problems.append(f"{rel} _SwaySpeed {got_speed} != retail {exp.sway_speed}")
    if checked == 0:
        problems.append("no sway materials resolved from slots + ue2-staticmesh-sway.tsv")
    return problems


def main(argv: list[str]) -> int:
    problems: list[str] = []
    problems += check_shaders_have_no_crown_sway()
    problems += check_no_csharp_feeds_shader_sway()
    problems += check_leaf_state()
    problems += check_sway_materials()
    if problems:
        return fail(problems)
    expectations = tsm.load_slot_expectations()
    print(
        "tree-wind-sway: no shader crown sway; "
        + str(len(expectations))
        + " sway materials on L2/World/Tree* with retail _SwaySpeed"
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))