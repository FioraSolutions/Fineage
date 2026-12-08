#!/usr/bin/env python3
"""Render TradeWnd / DialogBox exactly as InterludeWindowLayout draws them.

Mirrors the C# draw rules (Stretch-of-full-texture = fit to control width, overflow cropped;
Normal = 1:1 stamp from the top-left; title chrome = FrameBack pieces) so a reviewer can compare
the retail xdat layout + retail UTX against the populated Fineage window.

Usage: render_trade_pr_shots.py <out-dir>
"""

from __future__ import annotations

import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools/ui-extract"))

from PIL import Image, ImageDraw  # noqa: E402

import render_window_layout as R  # noqa: E402

DOCS = ROOT / "l2-unity/docs/ui-original"
RES = ROOT / "l2-unity/Assets/Resources"

FRAME = "Data/UI/Frame/Interlude/"
TITLE_HEIGHT = 20


def load(path: str) -> Image.Image:
    return Image.open(RES / f"{path}.png").convert("RGBA")


def paste_cropped(canvas: Image.Image, sprite: Image.Image, left: int, top: int, w: int, h: int) -> None:
    """Composite `sprite` at (left, top) and clip it to the canvas — the UI Toolkit overflow clip."""
    layer = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    layer.alpha_composite(sprite, (max(0, left), max(0, top)))
    canvas.alpha_composite(layer)


def paint_control(canvas: Image.Image, control: dict, left: float, top: float, w: float, h: float) -> None:
    path = control.get("texture") or control.get("textureBack") or ""
    if not path:
        return
    sprite = load(path)
    tex_type = control.get("texType") or ""
    region_w = control.get("uvW") or sprite.width
    region_h = control.get("uvH") or sprite.height
    full = (control.get("uvU") or 0) == 0 and (control.get("uvV") or 0) == 0 and region_w == sprite.width and region_h == sprite.height

    if control["type"] == "Texture" and tex_type == "Stretch" and full:
        fit = w / sprite.width
        drawn = sprite.resize((max(1, int(sprite.width * fit)), max(1, int(sprite.height * fit))), Image.Resampling.LANCZOS)
        paste_cropped(canvas, drawn, int(left), int(top), int(w), int(h))
        return
    if control["type"] == "Texture" and tex_type == "Stretch":
        sx, sy = w / region_w, h / region_h
        crop = sprite.crop((int(control["uvU"]), int(control["uvV"]), int(control["uvU"] + region_w), int(control["uvV"] + region_h)))
        drawn = crop.resize((max(1, int(region_w * sx)), max(1, int(region_h * sy))), Image.Resampling.LANCZOS)
        paste_cropped(canvas, drawn, int(left), int(top), int(w), int(h))
        return
    # Normal / Button / everything else: 1:1 from the top-left, overflow clipped.
    paste_cropped(canvas, sprite, int(left), int(top), int(w), int(h))


def absolute_rects(window: dict) -> dict[str, tuple[float, float, float, float]]:
    rects = R.resolve_tree(window)
    out: dict[str, tuple[float, float, float, float]] = {}

    def walk(name: str) -> tuple[float, float, float, float]:
        if name in out:
            return out[name]
        control = next(item for item in window["controls"] if item["name"] == name)
        local = rects[name]
        rect = (local[0], local[1], local[2] or 0, local[3] or 0)
        if control["parent"]:
            parent = walk(control["parent"])
            rect = (parent[0] + rect[0], parent[1] + rect[1], rect[2], rect[3])
        out[name] = rect
        return rect

    for control in window["controls"]:
        walk(control["name"])
    return out


def render(window: dict) -> Image.Image:
    root = absolute_rects(window)[window["name"]]
    canvas = Image.new("RGBA", (int(root[2]), int(root[3])), (0, 0, 0, 0))
    rects = absolute_rects(window)
    for control in window["controls"]:
        if not control["parent"]:
            continue
        left, top, w, h = rects[control["name"]]
        if w <= 0 or h <= 0:
            continue
        if control["type"] == "ItemWindow":
            # Cells are stamped by InterludeItemGrid; the xdat list itself paints no face.
            continue
        paint_control(canvas, control, left, top, w, h)
    return canvas


def paint_title_chrome(canvas: Image.Image, title: str) -> None:
    width = canvas.width
    left = load(FRAME + "FrameBackLeft")
    mid = load(FRAME + "FrameBackMid")
    right = load(FRAME + "FrameBackRight")
    paste_cropped(canvas, left, 0, 0, 16, TITLE_HEIGHT)
    body = mid.resize((max(1, width - 32), TITLE_HEIGHT), Image.Resampling.LANCZOS)
    paste_cropped(canvas, body, 16, 0, width - 32, TITLE_HEIGHT)
    paste_cropped(canvas, right, width - 16, 0, 16, TITLE_HEIGHT)
    paste_cropped(canvas, load(FRAME + "FrameMiniBtn"), width - 36, 2, 16, 16)
    paste_cropped(canvas, load(FRAME + "FrameCloseBtn"), width - 19, 2, 16, 16)
    font = R._font(9)
    ImageDraw.Draw(canvas).text((22, 5), title, fill=(214, 214, 214, 255), font=font)


def cell_rect(window: dict, list_name: str, index: int) -> tuple[float, float, float, float]:
    control = next(item for item in window["controls"] if item["name"] == list_name)
    row, col = divmod(index, control["col"])
    rects = absolute_rects(window)
    left, top, _, _ = rects[list_name]
    cw, ch = control["iconWidth"], control["iconHeight"]
    return (
        left + col * (cw + control["gapX"]),
        top + row * (ch + control["gapY"]),
        cw,
        ch,
    )


def side_by_side(original: Image.Image, fineage: Image.Image, path: Path, label: tuple[str, str]) -> None:
    pad = 16
    width = original.width + fineage.width + pad * 3
    height = max(original.height, fineage.height) + pad * 2 + 18
    canvas = Image.new("RGBA", (width, height), (34, 34, 34, 255))
    canvas.alpha_composite(original, (pad, pad + 18))
    canvas.alpha_composite(fineage, (pad * 2 + original.width, pad + 18))
    draw = ImageDraw.Draw(canvas)
    font = R._font(11)
    draw.text((pad, 2), label[0], fill=(210, 210, 210, 255), font=font)
    draw.text((pad * 2 + original.width, 2), label[1], fill=(210, 210, 210, 255), font=font)
    canvas.save(path)
    print(path, canvas.size)


def paint_text(canvas: Image.Image, window: dict, name: str, text: str) -> None:
    """Draws the xdat TextBox text the way the layout pass places it (left-aligned at the rect)."""
    left, top, w, h = absolute_rects(window)[name]
    ImageDraw.Draw(canvas).text((left, top + 2), text, fill=(214, 214, 220, 255), font=R._font(9))


def trade(out: Path) -> None:
    document = R.compile_docs(DOCS, DOCS / "textures-map.json")
    window = next(w for w in document["windows"] if w["name"] == "TradeWnd")

    original = render(window)
    paint_title_chrome(original, "Exchange")
    paint_text(original, window, "TradeNameTextConst", "My Exchange List")

    fineage = original.copy()
    sword = load("Data/SysTextures/Icon/weapon_sword_breaker_i00")
    adena = load("Data/SysTextures/Icon/etc_adena_i00")
    for index, icon in enumerate((sword, adena, adena)):
        left, top, w, h = cell_rect(window, "InventoryList", index)
        fineage.alpha_composite(icon, (int(left), int(top)))
    left, top, w, h = cell_rect(window, "MyList", 0)
    fineage.alpha_composite(sword, (int(left), int(top)))
    left, top, w, h = cell_rect(window, "OtherList", 0)
    fineage.alpha_composite(adena, (int(left), int(top)))

    # Values TradeWnd.uc writes into the xdat controls.
    draw = ImageDraw.Draw(fineage)
    small, button = R._font(9), R._font(10)
    draw.text((12, 315), "Partner", fill=(214, 214, 220, 255), font=small)
    draw.text((181, 183), "62%", fill=(255, 255, 255, 255), font=small)
    draw.text((51 + 22, 442 + 6), "OK", fill=(214, 214, 214, 255), font=button)
    draw.text((131 + 12, 442 + 6), "Cancel", fill=(214, 214, 214, 255), font=button)

    original.save(out / "TradeWnd-original.png")
    fineage.save(out / "TradeWnd-fineage.png")
    side_by_side(original, fineage, out / "TradeWnd-original-vs-fineage.png",
                 ("Original Interlude TradeWnd", "Fineage TradeWnd"))


def dialog(out: Path) -> None:
    document = R.compile_docs(DOCS, DOCS / "textures-map.json")
    window = next(w for w in document["windows"] if w["name"] == "DialogBox")
    full = render(window)
    # Style 7 / 0..5 narrow the root to DialogBody, exactly like DialogBox.uc SetWindowSize.
    original = full.crop((0, 0, 306, 128))

    fineage = original.copy()
    # Style 7 shows the minibar progress track and its fill.
    progress = next(c for c in window["controls"] if c["name"] == "DialogProgress")
    left, top, w, h = absolute_rects(window)["DialogProgress"]
    track = Image.new("RGBA", (int(w), int(h)), (24, 24, 24, 220))
    fineage.alpha_composite(track, (int(left), int(top)))
    fill = load("Data/UI/Dialog/Interlude/Dialog_Interlude_minibar_time1").resize(
        (int(w * 0.6), int(h)), Image.Resampling.LANCZOS)
    fineage.alpha_composite(fill, (int(left), int(top)))

    draw = ImageDraw.Draw(fineage)
    small, button = R._font(9), R._font(10)
    draw.text((44, 12), "Partner has requested a trade.", fill=(214, 214, 214, 255), font=small)
    draw.text((44, 24), "Do you wish to continue?", fill=(214, 214, 214, 255), font=small)
    draw.text((-40 + 22, 100 + 6), "OK", fill=(214, 214, 214, 255), font=button)
    draw.text((40 + 12, 100 + 6), "Cancel", fill=(214, 214, 214, 255), font=button)

    original.save(out / "DialogBox-original.png")
    fineage.save(out / "DialogBox-fineage.png")
    side_by_side(original, fineage, out / "DialogBox-original-vs-fineage.png",
                 ("Original Interlude DialogBox (style 7)", "Fineage DialogBox (style 7)"))


def main() -> int:
    if len(sys.argv) != 2:
        raise SystemExit(__doc__)
    out = Path(sys.argv[1])
    out.mkdir(parents=True, exist_ok=True)
    trade(out)
    dialog(out)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
