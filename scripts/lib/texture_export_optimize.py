"""Downscale and recompress umodel-exported PNG/TGA before they land in Unity Assets.

Boss and world .utx packages (Valakas / LineageMonstersTex2, godard_valakas_t, …) often
decode to multi‑megabyte RGBA PNGs at 2048–4096 px. Unity ImportPolicy already caps GPU
import at 2048 for character/world textures; shrinking at import time keeps git/LFS and
export trees within normal sizes without a second quality pass in the Editor.

Used by tools/interlude/import_race_armor.py, tools/interlude/optimize_umodel_textures.py,
and CI dimension checks (#2418).
"""

from __future__ import annotations

import os
import shutil
import subprocess
from dataclasses import dataclass
from pathlib import Path

# Matches world-character / world-map ImportPolicy Standalone maxTextureSize.
DEFAULT_MAX_EDGE = 2048

# GitHub blocks pushes with files >= 100 MiB; stay well below for export trees.
DEFAULT_MAX_FILE_BYTES = 95 * 1024 * 1024

IMAGE_EXTENSIONS = {".png", ".tga", ".tif", ".tiff", ".bmp"}


@dataclass(frozen=True)
class OptimizeResult:
    path: Path
    changed: bool
    before_bytes: int
    after_bytes: int
    before_size: tuple[int, int]
    after_size: tuple[int, int]


def fit_max_edge(width: int, height: int, max_edge: int) -> tuple[int, int]:
    """Return (width, height) scaled down so max(w, h) <= max_edge (no upscale)."""
    if max_edge <= 0:
        raise ValueError("max_edge must be positive")
    m = max(width, height)
    if m <= max_edge:
        return width, height
    scale = max_edge / m
    return max(1, int(round(width * scale))), max(1, int(round(height * scale)))


def _open_image(path: Path):
    from PIL import Image  # noqa: PLC0415

    return Image.open(path)


def optimize_image_in_memory(image, *, max_edge: int = DEFAULT_MAX_EDGE):
    """Return a PIL Image (RGBA) downscaled when needed."""
    from PIL import Image  # noqa: PLC0415

    if image.mode in ("RGB", "L"):
        pass
    elif image.mode == "RGBA":
        alpha_min, _ = image.getchannel("A").getextrema()
        if alpha_min == 255:
            image = image.convert("RGB")
    elif image.mode == "LA":
        alpha_min, _ = image.getchannel("A").getextrema()
        if alpha_min == 255:
            image = image.convert("L")
    else:
        rgba = image.convert("RGBA")
        alpha_min, _ = rgba.getchannel("A").getextrema()
        image = rgba.convert("RGB") if alpha_min == 255 else rgba
    target = fit_max_edge(image.width, image.height, max_edge)
    if target == (image.width, image.height):
        return image
    return image.resize(target, Image.Resampling.LANCZOS)


def _magick_to_png(src: Path, dst: Path) -> None:
    subprocess.run(["magick", str(src), str(dst)], check=True)


def optimize_image_file(
    path: Path,
    *,
    max_edge: int = DEFAULT_MAX_EDGE,
    png_compress_level: int = 6,
    in_place: bool = True,
) -> OptimizeResult:
    """Downscale and re-save PNG (or convert TGA→PNG). Returns before/after stats."""
    path = path.resolve()
    if path.suffix.lower() not in IMAGE_EXTENSIONS:
        raise ValueError(f"not a supported image: {path}")

    before_bytes = path.stat().st_size if path.is_file() else 0

    work = path
    if path.suffix.lower() != ".png":
        tmp_png = path.with_suffix(".png")
        if shutil.which("magick"):
            _magick_to_png(path, tmp_png)
        else:
            with _open_image(path) as im:
                im.convert("RGBA").save(tmp_png)
        if in_place:
            path.unlink(missing_ok=True)
            work = tmp_png
        else:
            work = tmp_png

    with _open_image(work) as im:
        before_size = (im.width, im.height)
        out = optimize_image_in_memory(im, max_edge=max_edge)
        after_size = (out.width, out.height)
        changed = after_size != before_size or path.suffix.lower() != ".png"
        dest = path if in_place and path.suffix.lower() == ".png" else work
        if path.suffix.lower() != ".png" and in_place:
            dest = path.with_suffix(".png")
        out.save(dest, format="PNG", optimize=True, compress_level=png_compress_level)
    after_bytes = dest.stat().st_size
    return OptimizeResult(
        path=dest,
        changed=changed or before_bytes != after_bytes,
        before_bytes=before_bytes,
        after_bytes=after_bytes,
        before_size=before_size,
        after_size=after_size,
    )


def walk_optimize(
    root: Path,
    *,
    max_edge: int = DEFAULT_MAX_EDGE,
    extensions: set[str] | None = None,
) -> list[OptimizeResult]:
    """Optimize every image under root (in place)."""
    root = root.resolve()
    ext = extensions or IMAGE_EXTENSIONS
    results: list[OptimizeResult] = []
    for path in sorted(root.rglob("*")):
        if path.is_file() and path.suffix.lower() in ext:
            results.append(optimize_image_file(path, max_edge=max_edge))
    return results


def env_max_edge() -> int:
    raw = os.environ.get("FINEAGE_TEXTURE_MAX_EDGE", "").strip()
    if not raw:
        return DEFAULT_MAX_EDGE
    return int(raw)


def image_dimensions(path: Path) -> tuple[int, int] | None:
    try:
        with _open_image(path) as im:
            return im.width, im.height
    except OSError:
        return None