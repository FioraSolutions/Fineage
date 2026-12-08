#!/usr/bin/env python3
"""Every opaque-range L2 shader keeps the passes URP's depth prepass needs.

URP renders queue <= 2500 with a DepthOnly prepass (Forward+ / depth priming) and, for SSAO
and decals, a DepthNormals prepass; the colour pass then runs with ZTest Equal against that
depth. A shader in the opaque range that has a colour pass but no DepthOnly/DepthNormals
pass writes no depth, so every one of its pixels fails ZTest Equal and the mesh vanishes
(bald tree crowns, 2026-12-08). Rules, per .shader under l2-unity/Assets (Editor-only
tooling shaders under Assets/Editor excluded):

1. Queue tag Geometry/AlphaTest (or no Queue tag with a forward pass) + a UniversalForward(Only)
   pass  =>  must declare DepthOnly and DepthNormals or DepthNormalsOnly.
2. A shader that clips through a shared `L2_*CutoutAlpha(` helper must call it in its forward,
   DepthOnly and DepthNormals pass (one alpha definition, no per-pass copies).
"""
from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
ASSETS = ROOT / "l2-unity" / "Assets"

OPAQUE_QUEUES = {"background", "geometry", "alphatest"}
FORWARD_MODES = {"universalforward", "universalforwardonly"}
DEPTH_NORMALS_MODES = {"depthnormals", "depthnormalsonly"}


def split_passes(text: str) -> list[str]:
    starts = [m.start() for m in re.finditer(r"^\s*Pass\b", text, re.M)]
    return [text[s:(starts[i + 1] if i + 1 < len(starts) else len(text))] for i, s in enumerate(starts)]


def light_mode(pass_text: str) -> str:
    m = re.search(r'"LightMode"\s*=\s*"([^"]+)"', pass_text)
    return m.group(1).lower() if m else ""


def queue_of(text: str) -> str | None:
    m = re.search(r'"Queue"\s*=\s*"([A-Za-z]+)(?:[+-]\d+)?"', text)
    return m.group(1).lower() if m else None


def check_text(label: str, text: str) -> list[str]:
    problems: list[str] = []
    passes = split_passes(text)
    modes = [light_mode(p) for p in passes]
    queue = queue_of(text)
    has_forward = any(m in FORWARD_MODES for m in modes)
    if has_forward and (queue is None or queue in OPAQUE_QUEUES):
        if "depthonly" not in modes:
            problems.append(f"{label}: opaque-range shader has no DepthOnly pass (vanishes under depth priming)")
        if not any(m in DEPTH_NORMALS_MODES for m in modes):
            problems.append(f"{label}: opaque-range shader has no DepthNormals/DepthNormalsOnly pass (vanishes under SSAO prepass)")
    helpers = set(re.findall(r"\b(L2_\w*CutoutAlpha)\s*\(", text))
    for helper in sorted(helpers):
        wanted = [m for m in modes if m in FORWARD_MODES or m == "depthonly" or m in DEPTH_NORMALS_MODES]
        for mode, pass_text in zip(modes, passes):
            if mode in wanted and not re.search(r"\b" + helper + r"\s*\(", pass_text):
                problems.append(f"{label}: pass {mode} does not call the shared {helper}() alpha clip")
    return problems


def scan() -> list[str]:
    problems: list[str] = []
    count = 0
    for path in sorted(ASSETS.rglob("*.shader")):
        rel = path.relative_to(ROOT).as_posix()
        if "/Assets/Editor/" in "/" + rel:
            continue
        text = path.read_text(encoding="utf-8", errors="replace")
        if not re.search(r'Shader\s+"L2/', text):
            continue
        count += 1
        problems += check_text(rel, text)
    if not problems:
        print(f"shader-depth-passes: {count} L2 shaders checked")
    return problems


GOOD = '''Shader "L2/Test/Good" { SubShader { Tags { "Queue" = "AlphaTest" }
Pass { Tags { "LightMode" = "UniversalForwardOnly" } HLSLPROGRAM float a = L2_XCutoutAlpha(t, v); ENDHLSL }
Pass { Tags { "LightMode" = "DepthOnly" } HLSLPROGRAM L2_XCutoutAlpha(t, v); ENDHLSL }
Pass { Tags { "LightMode" = "DepthNormalsOnly" } HLSLPROGRAM L2_XCutoutAlpha(t, v); ENDHLSL } } }'''
NO_DEPTH = '''Shader "L2/Test/Bald" { SubShader { Tags { "Queue" = "AlphaTest" }
Pass { Tags { "LightMode" = "UniversalForwardOnly" } HLSLPROGRAM clip(a); ENDHLSL } } }'''
TRANSPARENT = '''Shader "L2/Test/Fx" { SubShader { Tags { "Queue" = "Transparent" }
Pass { Tags { "LightMode" = "UniversalForward" } HLSLPROGRAM ENDHLSL } } }'''
COPY = GOOD.replace("DepthOnly\" } HLSLPROGRAM L2_XCutoutAlpha(t, v);", "DepthOnly\" } HLSLPROGRAM clip(a);")


def self_test() -> int:
    assert not check_text("good", GOOD), check_text("good", GOOD)
    assert len(check_text("bald", NO_DEPTH)) == 2
    assert not check_text("fx", TRANSPARENT)
    assert any("shared" in p for p in check_text("copy", COPY))
    print("shader-depth-passes: self-test ok")
    return 0


def main(argv: list[str]) -> int:
    if "--self-test" in argv:
        return self_test()
    problems = scan()
    if problems:
        print("shader-depth-passes FAILED:\n  " + "\n  ".join(problems), file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
