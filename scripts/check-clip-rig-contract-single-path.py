#!/usr/bin/env python3
"""One rig-contract path for character clip importers (issue #2065, follow-up to #2072).

Every editor tool that builds a standalone character AnimationClip from a PSA/FBX take
(`new AnimationClip` in l2-unity/Assets/Editor) must run it through the shared rig-contract step
`L2AnimClipPipeline.ConformToRigContract` (L2AnimClipPipeline.MeterScale.cs): positions x bone-length
factor against the race's committed rig, skeleton-root (.ao/.mo) x100 scale carrier -> 1, reject on
mismatch. A tool that copies curves raw and writes them can bring back the giant-pawn bug.

Also banned: private copies of the meter helpers inside importers, and silent fallbacks that invent a
unit factor when the reference clip is missing.

The rig migration (L2MeterMigration, FIN-24 d) converts the committed clips with a known factor instead of a
measured one, but it writes through the same shared `L2AnimClipPipeline.ApplyMeterFactor`; it must not carry its
own curve scaler or skeleton-root detector again. The private-helper ban and the `IsSkeletonRootPath` rule
therefore cover every editor file, not only the clip builders.
"""

from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
EDITOR = ROOT / "l2-unity" / "Assets" / "Editor"
PIPELINE = "L2AnimClipPipeline.MeterScale.cs"

NEW_CLIP = re.compile(r"\bnew\s+AnimationClip\s*[({]")
CONFORM = re.compile(r"\bL2AnimClipPipeline\.ConformToRigContract\s*\(")
WRITE = re.compile(r"\bAssetDatabase\.CreateAsset\s*\(|\bEditorUtility\.CopySerialized\s*\(")

PRIVATE_METER_COPY = re.compile(
    r"\bstatic\s+[\w?<>\[\]]+\s+(MeterPositionFactor|BoneLengthRatio|UnitScaleCurve|Scaled|VerifyBoneLength|CalfCheck|"
    r"ToMeter|MeterFactor|IsSkeletonRootPath|BoneOffset)\s*\("
)
SILENT_FACTOR_FALLBACK = re.compile(r"return\s+(100f?|190f?|1\.9f)\s*;")

# `IsSkeletonRootPath` is the pipeline's; any other call or definition must be qualified.
UNQUALIFIED_ROOT_PATH = re.compile(r"(?<!L2AnimClipPipeline\.)\bIsSkeletonRootPath\s*\(")
APPLY_FACTOR = re.compile(r"\bL2AnimClipPipeline\.ApplyMeterFactor\s*\(")
# Editor tools that rewrite committed clips with a known factor: must go through ApplyMeterFactor.
MIGRATION_TOOLS = ("L2MeterMigration.cs",)

# Not character skeleton clips: tests build throwaway clips in memory.
SKIP_DIRS = ("EditModeTests",)


def code(line: str) -> str:
    stripped = line.lstrip()
    if stripped.startswith("//") or stripped.startswith("*") or stripped.startswith("///"):
        return ""
    if "//" in line:
        line = line[: line.index("//")]
    return line


def main() -> int:
    errors: list[str] = []
    checked = 0
    migration_seen: set[str] = set()
    for path in sorted(EDITOR.rglob("*.cs")):
        rel = path.relative_to(EDITOR).as_posix()
        if any(part in SKIP_DIRS for part in path.relative_to(EDITOR).parts[:-1]):
            continue
        lines = [code(l) for l in path.read_text(encoding="utf-8-sig", errors="replace").splitlines()]
        text = "\n".join(lines)
        builds_clip = bool(NEW_CLIP.search(text))
        is_pipeline = path.name.startswith("L2AnimClipPipeline.")
        if path.name in MIGRATION_TOOLS:
            migration_seen.add(path.name)
            if not APPLY_FACTOR.search(text):
                errors.append(
                    f"{rel}: rewrites committed clips but never calls L2AnimClipPipeline.ApplyMeterFactor "
                    "(the shared position-factor + skeleton-root-scale writer)"
                )
        if not is_pipeline:
            for n, c in enumerate(lines, 1):
                if PRIVATE_METER_COPY.search(c):
                    errors.append(f"{rel}:{n}: private copy of a meter-contract helper; use L2AnimClipPipeline.MeterScale: {c.strip()}")
                if UNQUALIFIED_ROOT_PATH.search(c):
                    errors.append(f"{rel}:{n}: own IsSkeletonRootPath; use L2AnimClipPipeline.IsSkeletonRootPath: {c.strip()}")
        if path.name != PIPELINE and builds_clip:
            for n, c in enumerate(lines, 1):
                if SILENT_FACTOR_FALLBACK.search(c) and "factor" in text.lower():
                    errors.append(f"{rel}:{n}: silent fallback unit factor; a missing rig reference must be an error: {c.strip()}")
        if not builds_clip:
            continue
        if not WRITE.search(text):
            continue
        checked += 1
        if not CONFORM.search(text):
            errors.append(
                f"{rel}: builds a standalone AnimationClip but never calls L2AnimClipPipeline.ConformToRigContract "
                "(issue #2065: raw PSA/FBX curves can carry the .ao x100 scale carrier)"
            )

    if checked == 0:
        errors.append("no clip-building editor tool found; the guard is looking at the wrong place")
    for tool in MIGRATION_TOOLS:
        if tool not in migration_seen:
            errors.append(f"{tool}: migration tool not found under Assets/Editor; the guard is looking at the wrong place")

    if errors:
        print("check-clip-rig-contract-single-path: FAIL")
        for e in errors:
            print("  " + e)
        return 1
    print(f"check-clip-rig-contract-single-path: OK ({checked} clip-building tools)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
