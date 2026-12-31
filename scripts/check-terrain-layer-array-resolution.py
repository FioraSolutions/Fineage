#!/usr/bin/env python3
"""Committed terrain _Layer.asset width/height must cover max overlay diffuse source size.

Shrink-only allowlist: tiles already wrong on disk before the #2818 rebake PR may stay listed
until rebaked; any NEW tile with a shrunk array fails CI immediately.
"""

from __future__ import annotations

import re
import struct
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
MAPS = ROOT / "l2-unity" / "Assets" / "Resources" / "Data" / "Maps"
TEX_ROOT = ROOT / "l2-unity" / "Assets" / "Resources" / "Data" / "Textures"
DUMP_GLOB = "Meta/TerrainInfo0.txt"
LAYER_GLOB = "*_Layer.asset"

# Pre-rebake committed tiles known to bake _Layers at slot-0 size (empty in follow-up rebake PR).
SHRINK_ONLY_ALLOWLIST = frozenset(
    {
        "17_21",
        "17_22",
        "19_13",
        "19_21",
        "20_17",
        "21_19",
        "22_21",
        "23_20",
        "23_21",
        "l2_lobby",
    }
)

OVERLAY_RE = re.compile(
    r"Layers\((\d+)\)=\((?:.*?)Texture=Texture'([^']+)'",
)
WIDTH_RE = re.compile(r"^  m_Width: (\d+)\s*$", re.MULTILINE)
HEIGHT_RE = re.compile(r"^  m_Height: (\d+)\s*$", re.MULTILINE)


def png_size(path: Path) -> tuple[int, int] | None:
    data = path.read_bytes()
    if data[:8] != b"\x89PNG\r\n\x1a\n":
        return None
    if data[12:16] != b"IHDR":
        return None
    w, h = struct.unpack(">II", data[16:24])
    return w, h


def overlay_stem(ref: str) -> str:
    return ref.split(".")[-1]


def find_png(stem: str) -> Path | None:
    want = stem.lower()
    for path in TEX_ROOT.rglob("*.png"):
        if path.stem.lower() == want:
            return path
    return None


def max_overlay_extent(tile: str) -> tuple[int, int] | None:
    dump = MAPS / tile / DUMP_GLOB
    if not dump.is_file():
        return None
    max_w = max_h = 0
    for line in dump.read_text(encoding="utf-8", errors="replace").splitlines():
        m = OVERLAY_RE.search(line)
        if not m or m.group(1) == "0":
            continue
        stem = overlay_stem(m.group(2))
        png = find_png(stem)
        if png is None:
            print(f"check-terrain-layer-array-resolution: {tile}: missing PNG for overlay {stem}", file=sys.stderr)
            return None
        wh = png_size(png)
        if wh is None:
            print(f"check-terrain-layer-array-resolution: {tile}: unreadable PNG {png}", file=sys.stderr)
            return None
        max_w = max(max_w, wh[0])
        max_h = max(max_h, wh[1])
    return max_w, max_h


def layer_asset_size(path: Path) -> tuple[int, int] | None:
    text = path.read_text(encoding="utf-8", errors="replace")[:4096]
    wm = WIDTH_RE.search(text)
    hm = HEIGHT_RE.search(text)
    if not wm or not hm:
        return None
    return int(wm.group(1)), int(hm.group(1))


def check_maps() -> list[str]:
    errors: list[str] = []
    for tile_dir in sorted(MAPS.iterdir()):
        if not tile_dir.is_dir():
            continue
        tile = tile_dir.name
        layer_files = list(tile_dir.glob(LAYER_GLOB))
        if not layer_files:
            continue
        layer_path = layer_files[0]
        committed = layer_asset_size(layer_path)
        if committed is None:
            errors.append(f"{layer_path.relative_to(ROOT)}: could not read m_Width/m_Height")
            continue
        required = max_overlay_extent(tile)
        if required is None:
            continue
        req_w, req_h = required
        if req_w <= 0 and req_h <= 0:
            continue
        com_w, com_h = committed
        if com_w >= req_w and com_h >= req_h:
            continue
        if tile in SHRINK_ONLY_ALLOWLIST:
            continue
        errors.append(
            f"{tile}: _Layer.asset is {com_w}x{com_h} but overlay PNGs require at least {req_w}x{req_h} "
            f"({layer_path.relative_to(ROOT)})"
        )
    return errors


def self_test() -> int:
    assert "17_21" in SHRINK_ONLY_ALLOWLIST
    sample = "  m_Width: 256\n  m_Height: 512\n"
    assert WIDTH_RE.search(sample) and HEIGHT_RE.search(sample)
    print("check-terrain-layer-array-resolution: self-test OK")
    return 0


def main() -> int:
    if "--self-test" in sys.argv:
        return self_test()
    errors = check_maps()
    if errors:
        print("check-terrain-layer-array-resolution: FAIL")
        for e in errors:
            print("  " + e)
        return 1
    print("check-terrain-layer-array-resolution: OK")
    return 0


if __name__ == "__main__":
    sys.exit(main())