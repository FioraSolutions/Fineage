#!/usr/bin/env python3
"""Every baked map tile's ground must sit on the ``Terrain`` physics layer.

The client finds the ground by layer name (``L2NameplateOcclusionMask``, ground picks, the lobby material
guard), so a tile that bakes on ``Default`` is invisible to a camera→head occlusion ray even though its
collider exists — that regression shipped in ``4f279f9010`` (#1987). The bake sets the layer now
(``L2TerrainLayerContract``); this guard keeps the committed prefabs honest and catches the next rebake.

Two asset families carry the ground:

* ``l2-unity/Assets/Resources/Data/Maps/<tile>/UnityTerrain/<tile>.prefab`` — the converted terrain mesh;
* ``l2-unity/Assets/Resources/Data/Maps/<tile>/<tile>.prefab`` — the runtime tile prefab the streaming loader
  actually instantiates (it holds the ground mesh + ``MeshCollider``/``Terrain``).

``--fix`` rewrites the root GameObject layer of those prefabs; the check exits 1 listing any tile still off
the layer.
"""

from __future__ import annotations

import argparse
import re
import sys
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[1]
MAPS = REPO_ROOT / "l2-unity/Assets/Resources/Data/Maps"
TAG_MANAGER = REPO_ROOT / "l2-unity/ProjectSettings/TagManager.asset"
GROUND_CLASSES = ("MeshCollider:", "TerrainCollider:", "Terrain:")

ROOT_GO = re.compile(r"^--- !u!1 &(-?\d+)\nGameObject:\n(?P<body>.*?)(?=^--- |\Z)", re.MULTILINE | re.DOTALL)


def terrain_layer_index() -> int:
    text = TAG_MANAGER.read_text(encoding="utf-8")
    match = re.search(r"^  layers:\n(?P<body>(?:  - .*\n)+)", text, re.MULTILINE)
    if not match:
        raise SystemExit("check-terrain-layer-contract: TagManager.asset has no layers list")
    layers = [line[4:].strip() for line in match.group("body").splitlines()]
    if "Terrain" not in layers:
        raise SystemExit("check-terrain-layer-contract: Physics layer 'Terrain' is missing from TagManager.asset")
    return layers.index("Terrain")


def ground_prefabs() -> list[Path]:
    found: list[Path] = []
    for prefab in sorted(MAPS.glob("*/*.prefab")):
        tile = prefab.parent.name
        # Interlude world tiles are XX_YY. l2_lobby is the lobby map, not a baked terrain tile.
        if prefab.stem != tile or not re.fullmatch(r"\d+_\d+", tile):
            continue
        text = prefab.read_text(encoding="utf-8")
        if any(cls in text for cls in GROUND_CLASSES):
            found.append(prefab)
    return found


def root_layer(text: str) -> tuple[int, int] | None:
    """(file order, layer) of the prefab's root GameObject — the one no Transform lists as a child."""
    child_ids = set(re.findall(r"^--- !u!4 &(-?\d+)", text, re.MULTILINE))
    parents = re.findall(r"^  m_Father: \{fileID: (-?\d+)\}", text, re.MULTILINE)
    roots = child_ids - set(parents)
    for match in ROOT_GO.finditer(text):
        body = match.group("body")
        if not body.lstrip().startswith("m_ObjectHideFlags"):
            continue
        layer = re.search(r"^  m_Layer: (\d+)$", body, re.MULTILINE)
        if layer is None:
            continue
        # A root transform is the one whose own fileID is in roots and whose m_GameObject points here.
        if match.group(1) in {str(i) for i in roots} or len(roots) == 0:
            return int(layer.group(1)), match.start("body") + layer.start()
    # Fallback: the prefab's first GameObject is the root.
    first = ROOT_GO.search(text)
    if first is None:
        return None
    layer = re.search(r"^  m_Layer: (\d+)$", first.group("body"), re.MULTILINE)
    if layer is None:
        return None
    return int(layer.group(1)), first.start("body") + layer.start()


def set_layer(text: str, offset: int, layer: int) -> str:
    line_start = text.rfind("\n", 0, offset) + 1
    line_end = text.index("\n", offset)
    line = text[line_start:line_end]
    if not re.fullmatch(r"\s*m_Layer: \d+", line):
        raise SystemExit(f"check-terrain-layer-contract: unexpected layer line {line!r}")
    lead = line[: len(line) - len(line.lstrip())]
    return text[:line_start] + f"{lead}m_Layer: {layer}" + text[line_end:]


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--fix", action="store_true", help="rewrite off-layer prefabs instead of failing")
    args = parser.parse_args()

    want = terrain_layer_index()
    prefabs = ground_prefabs()
    if not prefabs:
        print("check-terrain-layer-contract: no ground prefabs found", file=sys.stderr)
        return 1

    bad: list[tuple[Path, int]] = []
    for prefab in prefabs:
        text = prefab.read_text(encoding="utf-8")
        found = root_layer(text)
        if found is None:
            print(f"check-terrain-layer-contract: {prefab.relative_to(REPO_ROOT)}: no root GameObject layer",
                  file=sys.stderr)
            return 1
        layer, offset = found
        if layer == want:
            continue
        if args.fix:
            prefab.write_text(set_layer(text, offset, want), encoding="utf-8")
            print(f"check-terrain-layer-contract: fixed {prefab.relative_to(REPO_ROOT)} layer {layer} -> {want}")
            continue
        bad.append((prefab, layer))

    if bad:
        for prefab, layer in bad:
            print(f"check-terrain-layer-contract: {prefab.relative_to(REPO_ROOT)} is on layer {layer}, "
                  f"expected {want} (Terrain)", file=sys.stderr)
        print(f"check-terrain-layer-contract: {len(bad)} of {len(prefabs)} ground prefabs are off the Terrain layer; "
              f"run with --fix or rebake the tiles", file=sys.stderr)
        return 1

    print(f"check-terrain-layer-contract: {len(prefabs)} ground prefabs on layer {want} (Terrain)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
