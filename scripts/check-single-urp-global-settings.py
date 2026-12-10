#!/usr/bin/env python3
"""One URP Global Settings asset (#2126): exactly one asset, and GraphicsSettings points at it.

A second UniversalRenderPipelineGlobalSettings under Assets/Plugins/URP-WaterShaders was committed by
18e95cc2cb and GraphicsSettings was repointed to it. That copy carries ``m_EnableRenderGraph: 0``,
which URP reads as Compatibility Mode, and ``URPBuildDataValidator`` refuses to build the player:

    BuildFailedException: Please fix the following errors before building:
    - Compatibility Mode is enabled in Project Settings ...

Nothing needs a second Global Settings asset. The rule is: the project owns exactly one, it lives at
``Assets/Rendering/URP/UniversalRenderPipelineGlobalSettings.asset``, and ``ProjectSettings/GraphicsSettings.asset``
resolves to it. A duplicate is a second path for the same setting and silently wins over the intended one.

Escape hatch: none. If a package genuinely needs its own, this guard fails and the decision is recorded here
with the reason, instead of the file appearing quietly.
"""

from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "l2-unity" / "Assets"
GRAPHICS = ROOT / "l2-unity" / "ProjectSettings" / "GraphicsSettings.asset"

ASSET_NAME = "UniversalRenderPipelineGlobalSettings.asset"
CANONICAL = ASSETS / "Rendering" / "URP" / ASSET_NAME

# URP resolves the active Global Settings through this map key.
MAP_KEY = "UnityEngine.Rendering.Universal.UniversalRenderPipeline"
MAP_LINE = re.compile(
    rf"{re.escape(MAP_KEY)}:\s*\{{fileID:\s*\d+,\s*guid:\s*([0-9a-fA-F]+)"
)
META_GUID = re.compile(r"^guid:\s*([0-9a-fA-F]+)\s*$", re.MULTILINE)


def meta_guid(asset: Path) -> str | None:
    meta = asset.with_name(asset.name + ".meta")
    if not meta.is_file():
        return None
    m = META_GUID.search(meta.read_text(encoding="utf-8-sig", errors="replace"))
    return m.group(1).lower() if m else None


def main() -> int:
    errors: list[str] = []

    duplicates = sorted(p for p in ASSETS.rglob(ASSET_NAME) if p != CANONICAL)
    for path in duplicates:
        errors.append(
            f"{path.relative_to(ROOT).as_posix()}: a second URP Global Settings asset; "
            f"the project owns exactly one, at {CANONICAL.relative_to(ROOT).as_posix()}"
        )

    if not CANONICAL.is_file():
        errors.append(
            f"{CANONICAL.relative_to(ROOT).as_posix()}: the project URP Global Settings asset is missing"
        )

    if not GRAPHICS.is_file():
        errors.append(f"{GRAPHICS.relative_to(ROOT).as_posix()}: GraphicsSettings.asset is missing")
    elif CANONICAL.is_file():
        expected = meta_guid(CANONICAL)
        if expected is None:
            errors.append(
                f"{CANONICAL.relative_to(ROOT).as_posix()}: has no guid in its .meta, so GraphicsSettings cannot resolve it"
            )
        else:
            text = GRAPHICS.read_text(encoding="utf-8-sig", errors="replace")
            m = MAP_LINE.search(text)
            if m is None:
                errors.append(
                    f"{GRAPHICS.relative_to(ROOT).as_posix()}: has no {MAP_KEY} entry in "
                    "m_RenderPipelineGlobalSettingsMap"
                )
            else:
                actual = m.group(1).lower()
                if actual != expected:
                    errors.append(
                        f"{GRAPHICS.relative_to(ROOT).as_posix()}: {MAP_KEY} points at guid {actual}, "
                        f"not the project asset ({expected}); resolve the duplicate instead of repointing"
                    )

    if errors:
        print("check-single-urp-global-settings: FAIL")
        for e in errors:
            print("  " + e)
        return 1
    print("check-single-urp-global-settings: OK")
    return 0


if __name__ == "__main__":
    sys.exit(main())
