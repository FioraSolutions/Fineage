#!/usr/bin/env python3
"""Guard: every shipped play tile draws the official L2 terrain shader.

The sun grid (#2015) and the L2TerrainLayerStack overlays only exist inside
``L2/World/TerrainBaseModulate2X``. That shader samples ``_L2TerrainIntensityMap``
and ``_L2TerrainAmbient`` written by L2EnvWorldLut.

The 41 play tiles were left on ``Shader Graphs/TerrainAlphamapDouble`` (a URP Lit
Shader Graph with no L2 lighting at all), so the whole world drew as one flat shade
while the terrain light work sat unreachable. The login lobby was on the correct
shader, which is why only the lobby looked lit.

This guard fails when a play-tile material stops referencing the official shader.
"""
from __future__ import annotations

import re
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parent.parent
MAPS = REPO / "l2-unity/Assets/Resources/Data/Maps"

# The HLSL family that actually consumes the terrain LUT. The Splat/Base alias is the
# same file (Shader "L2/World/TerrainBaseModulate2X").
OFFICIAL_SHADERS = {"TerrainBaseModulate2X", "TerrainModulate2X"}


def shader_name(shader_path: Path) -> str | None:
    for line in shader_path.read_text(encoding="utf-8", errors="ignore").splitlines():
        text = line.strip()
        if text.startswith("Shader "):
            match = re.search(r'"([^"]+)"', text)
            if match:
                return match.group(1).split("/")[-1]
    return None


def guid_to_path() -> dict[str, Path]:
    mapping: dict[str, Path] = {}
    for meta in (REPO / "l2-unity/Assets").rglob("*.shader.meta"):
        match = re.search(r"guid:\s*([0-9a-f]{32})", meta.read_text(encoding="utf-8", errors="ignore"))
        if match:
            mapping[match.group(1)] = Path(str(meta)[: -len(".meta")])
    return mapping


def main() -> int:
    guid_map = guid_to_path()
    problems: list[str] = []
    checked = 0

    for mat in sorted(MAPS.glob("*/*_Mat.mat")):
        tile = mat.parent.name
        if tile.startswith("l2_"):
            # Lobby / menu art is not a play tile; it ships its own lit look.
            continue
        text = mat.read_text(encoding="utf-8", errors="ignore")
        match = re.search(r"m_Shader:\s*\{fileID:\s*-?\d+,\s*guid:\s*([0-9a-f]{32})", text)
        if not match:
            problems.append(f"{mat.relative_to(REPO)}: no m_Shader guid")
            continue
        guid = match.group(1)
        path = guid_map.get(guid)
        if path is None:
            problems.append(f"{tile}: shader guid {guid} is not a .shader asset in the project")
            continue
        name = shader_name(path)
        if name not in OFFICIAL_SHADERS:
            problems.append(
                f"{tile}: terrain material draws {name or path.name}, not "
                f"L2/World/TerrainBaseModulate2X — the sun grid and layer overlays cannot reach it"
            )
            continue
        checked += 1

    if checked < 40:
        problems.append(
            f"only {checked} play tiles bound the official terrain shader (expected the full map set)"
        )

    if problems:
        print("terrain-shader-binding: FAIL")
        for problem in problems:
            print("  " + problem)
        return 1

    print(f"terrain-shader-binding: {checked} play tiles draw L2/World/TerrainBaseModulate2X")
    return 0


if __name__ == "__main__":
    sys.exit(main())
