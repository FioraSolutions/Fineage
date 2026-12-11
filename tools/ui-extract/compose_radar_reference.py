#!/usr/bin/env python3
"""Compose the Interlude radar reference: original textures at the original geometry.

This is NOT a retail-client screenshot. It is a deterministic composite of the radar textures that
are committed in the repo, placed by the extracted original geometry, so a reviewer can see what the
compass is supposed to look like and what went missing when `radar_back` was dropped from the part
list. The Fineage panel has to come from a playtest.

Geometry (docs/ui-original/RadarMapWnd.json + docs/ui-original/quests.md section 4):

    RadarContainerWnd          102x102
    radar_back                 100x100 quad at (1,1)
    radar_arrow                100x100 quad at (1,1)
    radar_n                     16x16  at (43,3)     (rim at 40 px from the centre)
    radar_myself                16x16  at (43,43)    (centre)
    radar_target                 8x8   at (87,47)    (rim at 40 px, east)

Draw order back to front: radar_back, radar_arrow, radar_n, radar_myself, radar_target
(engine.dll UCanvas::{DrawRadarBack, DrawRadarTarget, DrawRadarEtc}).

The two 128x128 disc textures are drawn on the 100x100 quads, so they are resampled to 100 px, the
way the engine and the HUD both stretch them.

Output: one PNG with two panels side by side -- left the full compass, right the same parts without
`radar_back` (the pre-fix Fineage state), over a neutral mid-grey so the disc edge is visible.

Usage: compose_radar_reference.py [--out PATH] [--scale N]
Stdlib only: the PNG decoder/encoder is `zlib` + `struct` here, so no pip package is needed.
"""

from __future__ import annotations

import argparse
import struct
import sys
import zlib
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
RADAR = ROOT / "l2-unity/Assets/Resources/Data/UI/Map/Radar"
DEFAULT_OUT = ROOT / "l2-unity/docs/ui-original/shots/Radar-original-vs-fineage.png"

CONTAINER = 102
DISC_QUAD = 100
RIM_RADIUS = DISC_QUAD * 0.5 - 16 * 0.5 - 2  # 40
BACKGROUND = (128, 128, 128, 255)  # neutral mid-grey: a lilac sky would hide the disc edge
GAP = 12
GAP_RGBA = (36, 36, 36, 255)

# (name, size, left, top) in draw order back to front.
PARTS = [
    ("radar_back", DISC_QUAD, 1, 1),
    ("radar_arrow", DISC_QUAD, 1, 1),
    ("radar_n", 16, (CONTAINER - 16) // 2, int((CONTAINER - 16) * 0.5 - RIM_RADIUS)),
    ("radar_myself", 16, (CONTAINER - 16) // 2, (CONTAINER - 16) // 2),
    ("radar_target", 8, int(CONTAINER * 0.5 + RIM_RADIUS - 8 * 0.5), int(CONTAINER * 0.5 - 8 * 0.5)),
]


def decode_png(path: Path) -> tuple[int, int, bytearray]:
    """Decode an 8-bit RGBA, non-interlaced PNG into a flat RGBA bytearray (stdlib only)."""
    data = path.read_bytes()
    if data[:8] != b"\x89PNG\r\n\x1a\n":
        raise SystemExit(f"{path}: not a PNG")
    pos = 8
    idat = bytearray()
    width = height = 0
    color_type = bit_depth = interlace = -1
    while pos < len(data):
        length = struct.unpack(">I", data[pos : pos + 4])[0]
        chunk = data[pos + 4 : pos + 8]
        payload = data[pos + 8 : pos + 8 + length]
        pos += 12 + length
        if chunk == b"IHDR":
            width, height, bit_depth, color_type, _, _, interlace = struct.unpack(">IIBBBBB", payload)
        elif chunk == b"IDAT":
            idat += payload
        elif chunk == b"IEND":
            break
    if bit_depth != 8 or color_type != 6 or interlace != 0:
        raise SystemExit(
            f"{path}: expected 8-bit RGBA non-interlaced, got depth={bit_depth} "
            f"color={color_type} interlace={interlace}"
        )

    raw = zlib.decompress(bytes(idat))
    stride = width * 4
    out = bytearray(width * height * 4)
    prev = bytearray(stride)
    offset = 0
    for y in range(height):
        filter_type = raw[offset]
        offset += 1
        line = bytearray(raw[offset : offset + stride])
        offset += stride
        if filter_type == 1:
            for i in range(4, stride):
                line[i] = (line[i] + line[i - 4]) & 0xFF
        elif filter_type == 2:
            for i in range(stride):
                line[i] = (line[i] + prev[i]) & 0xFF
        elif filter_type == 3:
            for i in range(stride):
                left = line[i - 4] if i >= 4 else 0
                line[i] = (line[i] + ((left + prev[i]) >> 1)) & 0xFF
        elif filter_type == 4:
            for i in range(stride):
                a = line[i - 4] if i >= 4 else 0
                b = prev[i]
                c = prev[i - 4] if i >= 4 else 0
                p = a + b - c
                pa, pb, pc = abs(p - a), abs(p - b), abs(p - c)
                pred = a if (pa <= pb and pa <= pc) else (b if pb <= pc else c)
                line[i] = (line[i] + pred) & 0xFF
        elif filter_type != 0:
            raise SystemExit(f"{path}: unsupported PNG filter {filter_type}")
        out[y * stride : (y + 1) * stride] = line
        prev = line
    return width, height, out


def encode_png(path: Path, width: int, height: int, rgba: bytearray) -> None:
    """Write an 8-bit RGBA PNG with filter 0 scanlines (stdlib only)."""
    stride = width * 4
    raw = bytearray()
    for y in range(height):
        raw.append(0)
        raw += rgba[y * stride : (y + 1) * stride]

    def chunk(tag: bytes, payload: bytes) -> bytes:
        return (
            struct.pack(">I", len(payload))
            + tag
            + payload
            + struct.pack(">I", zlib.crc32(tag + payload) & 0xFFFFFFFF)
        )

    png = b"\x89PNG\r\n\x1a\n"
    png += chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0))
    png += chunk(b"IDAT", zlib.compress(bytes(raw), 9))
    png += chunk(b"IEND", b"")
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(png)


def sample_bilinear(rgba: bytearray, width: int, height: int, u: float, v: float) -> tuple[float, float, float, float]:
    """Sample straight-alpha RGBA at a normalised UV in [0,1]; UV 0 is the top-left pixel edge."""
    x = min(max(u, 0.0), 1.0) * width - 0.5
    y = min(max(v, 0.0), 1.0) * height - 0.5
    x0 = int(x // 1)
    y0 = int(y // 1)
    fx = x - x0
    fy = y - y0
    sum_alpha = 0.0
    sum_rgb = [0.0, 0.0, 0.0]
    for dy in (0, 1):
        for dx in (0, 1):
            sx = min(max(x0 + dx, 0), width - 1)
            sy = min(max(y0 + dy, 0), height - 1)
            weight = (fx if dx else 1.0 - fx) * (fy if dy else 1.0 - fy)
            base = (sy * width + sx) * 4
            # Weight colour by alpha so transparent pixels do not bleed a dark fringe.
            alpha = rgba[base + 3]
            sum_rgb[0] += rgba[base] * alpha * weight
            sum_rgb[1] += rgba[base + 1] * alpha * weight
            sum_rgb[2] += rgba[base + 2] * alpha * weight
            sum_alpha += alpha * weight
    if sum_alpha <= 0.0:
        return (0.0, 0.0, 0.0, 0.0)
    return (sum_rgb[0] / sum_alpha, sum_rgb[1] / sum_alpha, sum_rgb[2] / sum_alpha, sum_alpha / 255.0)


def over(dst: list[float], src: tuple[float, float, float, float]) -> None:
    """Straight-alpha 'source over destination' on an RGBA float quadruple."""
    sr, sg, sb, sa = src
    dr, dg, db, da = dst
    out_a = sa + da * (1.0 - sa)
    if out_a <= 0.0:
        dst[:] = [0.0, 0.0, 0.0, 0.0]
        return
    dst[0] = (sr * sa + dr * da * (1.0 - sa)) / out_a
    dst[1] = (sg * sa + dg * da * (1.0 - sa)) / out_a
    dst[2] = (sb * sa + db * da * (1.0 - sa)) / out_a
    dst[3] = out_a


def compose_panel(textures: dict[str, tuple[int, int, bytearray]], include_back: bool) -> list[float]:
    """Composite the radar parts on a 102x102 canvas; returns straight-alpha RGBA floats."""
    pixels = [0.0] * (CONTAINER * CONTAINER * 4)
    for i in range(CONTAINER * CONTAINER):
        pixels[i * 4] = float(BACKGROUND[0])
        pixels[i * 4 + 1] = float(BACKGROUND[1])
        pixels[i * 4 + 2] = float(BACKGROUND[2])
        pixels[i * 4 + 3] = 1.0
    for name, size, left, top in PARTS:
        if name == "radar_back" and not include_back:
            continue
        width, height, rgba = textures[name]
        for y in range(top, top + size):
            if not 0 <= y < CONTAINER:
                continue
            v = (y - top + 0.5) / size
            for x in range(left, left + size):
                if not 0 <= x < CONTAINER:
                    continue
                u = (x - left + 0.5) / size
                base = (y * CONTAINER + x) * 4
                dst = pixels[base : base + 4]
                over(dst, sample_bilinear(rgba, width, height, u, v))
                pixels[base : base + 4] = dst
    return pixels


def render(panels: list[list[float]], scale: int) -> tuple[int, int, bytearray]:
    width = CONTAINER * len(panels) + GAP * (len(panels) - 1)
    height = CONTAINER
    out = bytearray(width * height * 4)
    for y in range(height):
        for x in range(width):
            base = (y * width + x) * 4
            index = x // (CONTAINER + GAP)
            x_in_panel = x - index * (CONTAINER + GAP)
            if x_in_panel >= CONTAINER:
                colour = GAP_RGBA
            else:
                panel = panels[index]
                colour_base = (y * CONTAINER + x_in_panel) * 4
                pixel = panel[colour_base : colour_base + 4]
                alpha = pixel[3]
                colour = (
                    int(round(pixel[0] * alpha + BACKGROUND[0] * (1.0 - alpha))),
                    int(round(pixel[1] * alpha + BACKGROUND[1] * (1.0 - alpha))),
                    int(round(pixel[2] * alpha + BACKGROUND[2] * (1.0 - alpha))),
                    255,
                )
            out[base : base + 4] = bytes(colour)

    if scale > 1:
        scaled = bytearray(width * scale * height * scale * 4)
        for y in range(height * scale):
            for x in range(width * scale):
                src = ((y // scale) * width + (x // scale)) * 4
                dst = (y * width * scale + x) * 4
                scaled[dst : dst + 4] = out[src : src + 4]
        out = scaled
        width *= scale
        height *= scale
    return width, height, out


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out", type=Path, default=DEFAULT_OUT, help=f"output PNG (default: {DEFAULT_OUT})")
    parser.add_argument("--scale", type=int, default=4, help="integer upscale for review (default: 4, nearest)")
    args = parser.parse_args()

    textures: dict[str, tuple[int, int, bytearray]] = {}
    for name, _, _, _ in PARTS:
        path = RADAR / f"{name}.png"
        if not path.is_file():
            raise SystemExit(f"missing original radar texture: {path}")
        textures[name] = decode_png(path)

    with_back = compose_panel(textures, include_back=True)
    without_back = compose_panel(textures, include_back=False)
    width, height, rgba = render([with_back, without_back], max(1, args.scale))
    encode_png(args.out, width, height, rgba)
    print(f"wrote {args.out} ({width}x{height}, left = radar_back + parts, right = parts only)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
