#!/usr/bin/env python3
"""Render PartyWnd for original-vs-Fineage PR screenshots.

Composites the extracted xdat layout and retail UTX the same way as
``render_trade_pr_shots.py``, crops to a two-member ``ResizeWnd`` height, and
paints runtime faces (class icon, leader star, gauge fills, HUD names).

Usage: render_party_pr_shots.py <out-dir>
"""

from __future__ import annotations

import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools/ui-extract"))

from PIL import Image, ImageDraw  # noqa: E402

from interlude_layout import ANCHORS, _reading_order, axis_size_relative, compile_docs  # noqa: E402

import render_trade_pr_shots as trade  # noqa: E402

DOCS = ROOT / "l2-unity/docs/ui-original"

ROW_HEIGHT_PX = 46
MEMBER_COUNT = 2
WINDOW_WIDTH_PX = 176
PLAYER_NAME_LEFT_PX = 18  # InterludePartyPlayerNameLayout.PlayerNameLeftPx
FRAME = "Data/UI/Frame/Interlude/"
LEADER_TEXTURE = "Data/UI/Party/Interlude/Party_Interlude_LeaderIcon"
CLASS_TEXTURE = "Data/UI/Party/Interlude/Party_Interlude_StyleIcon1_1"


def _index_parent(window: dict, child_index: int) -> int:
    parent_name = window["controls"][child_index]["parent"]
    for index in range(child_index - 1, -1, -1):
        if window["controls"][index]["name"] == parent_name:
            return index
    raise KeyError(f"parent '{parent_name}' for control index {child_index}")


def resolve_indexed_parent_space(
    window: dict,
) -> dict[int, tuple[float, float, float, float]]:
    """Parent-relative geometry keyed by control index (safe for repeated control names)."""
    controls = window["controls"]
    local: dict[int, tuple[float, float, float, float]] = {}
    siblings_by_parent: dict[int, dict[str, int]] = {}

    for index, control in enumerate(controls):
        if index == 0:
            local[index] = (0.0, 0.0, float(control["width"]), float(control["height"]))
            continue

        parent_index = _index_parent(window, index)
        parent_left, parent_top, parent_w, parent_h = local[parent_index]
        width = axis_size_relative(control, parent_w, width_axis=True)
        height = axis_size_relative(control, parent_h, width_axis=False)
        parent_w = float(parent_w)
        parent_h = float(parent_h)
        ref = (0.0, 0.0, parent_w, parent_h)
        relative = control.get("relativeTo") or ""
        if relative:
            ref_name = relative.split(".")[-1] if "." in relative else relative
            ref_index = siblings_by_parent.get(parent_index, {}).get(ref_name)
            if ref_index is None:
                raise ValueError(f"{window['name']} control '{control['name']}' relativeTo unresolved")
            ref_left, ref_top, ref_w, ref_h = local[ref_index]
            ref = (ref_left, ref_top, ref_w, ref_h)

        anchor_parent_name, anchor_this_name = _reading_order(control["anchorParent"], control["anchorThis"])
        this_point = ANCHORS[anchor_this_name]
        parent_point = ANCHORS[anchor_parent_name]
        anchor_x = ref[0] + parent_point[0] * ref[2] + float(control["x"])
        anchor_y = ref[1] + parent_point[1] * ref[3] + float(control["y"])
        used_w = float(width or 0.0)
        used_h = float(height or 0.0)
        left = anchor_x - this_point[0] * used_w
        top = anchor_y - this_point[1] * used_h
        width_f = float(width or 0.0)
        height_f = float(height or 0.0)
        local[index] = (left, top, width_f, height_f)
        siblings_by_parent.setdefault(parent_index, {})[control["name"]] = index

    return local


def build_path_index(window: dict) -> tuple[dict[str, tuple[float, float, float, float]], dict[int, str]]:
    controls = window["controls"]
    win_rect: dict[int, tuple[float, float, float, float]] = {}
    paths: dict[int, str] = {}
    local = resolve_indexed_parent_space(window)

    for index, control in enumerate(controls):
        left, top, width, height = local[index]
        if index == 0:
            win_rect[index] = (0.0, 0.0, width, height)
            paths[index] = control["name"]
            continue
        parent_index = _index_parent(window, index)
        parent_left, parent_top, _, _ = win_rect[parent_index]
        win_rect[index] = (parent_left + left, parent_top + top, width, height)
        parent_path = paths[parent_index]
        leaf = control["name"]
        paths[index] = f"{parent_path}/{leaf}" if parent_index > 0 else leaf

    by_path = {paths[index]: win_rect[index] for index in paths}
    return by_path, paths


def row_index_from_path(path: str) -> int | None:
    marker = "PartyStatusWnd"
    position = path.find(marker)
    if position < 0:
        return None
    suffix = path[position + len(marker) :]
    digits = ""
    for character in suffix:
        if character.isdigit():
            digits += character
        else:
            break
    return int(digits) if digits else None


def paint_vertical_rail(canvas: Image.Image) -> None:
    height = canvas.height
    top_cap = trade.load(FRAME + "FrameBackRight").crop((12, 0, 16, 4))
    bottom_cap = trade.load(FRAME + "FrameBackLeft").crop((0, 0, 4, 4))
    mid_src = trade.load(FRAME + "FrameBackMid").crop((0, 0, 16, 20))
    body_h = max(1, height - 8)
    body = mid_src.resize((12, body_h), Image.Resampling.NEAREST)
    trade.paste_cropped(canvas, top_cap.resize((12, 4), Image.Resampling.NEAREST), 0, 0, 12, 4)
    trade.paste_cropped(canvas, body, 0, 4, 12, body_h)
    trade.paste_cropped(canvas, bottom_cap.resize((12, 4), Image.Resampling.NEAREST), 0, height - 4, 12, 4)


def find_control(window: dict, name: str, parent: str) -> dict:
    return next(item for item in window["controls"] if item["name"] == name and item["parent"] == parent)


def paint_resource_bar(
    canvas: Image.Image,
    control: dict,
    left: float,
    top: float,
    width: float,
    height: float,
    ratio: float,
) -> None:
    back_path = control.get("textureBack") or ""
    fore_path = control.get("texture") or ""
    if back_path:
        back = trade.load(back_path)
        back_fit = back.resize((max(1, int(width)), max(1, int(height))), Image.Resampling.NEAREST)
        trade.paste_cropped(canvas, back_fit, int(left), int(top), int(width), int(height))
    if fore_path and ratio > 0:
        fore = trade.load(fore_path)
        fill_w = max(1, int(width * ratio))
        fore_fit = fore.resize((fill_w, max(1, int(height))), Image.Resampling.NEAREST)
        trade.paste_cropped(canvas, fore_fit, int(left), int(top), fill_w, int(height))


def should_paint_control(control: dict) -> bool:
    if control["type"] in ("NameCtrl", "StatusIconCtrl"):
        return False
    return True


def paint_window_base(
    canvas: Image.Image,
    window: dict,
    by_path: dict[str, tuple[float, float, float, float]],
    paths: dict[int, str],
    *,
    bar_ratio: float,
) -> None:
    crop_height = canvas.height
    for index, control in enumerate(window["controls"]):
        if not control["parent"]:
            continue
        path = paths[index]
        row = row_index_from_path(path)
        if row is not None and row >= MEMBER_COUNT:
            continue
        if path not in by_path:
            continue
        left, top, width, height = by_path[path]
        if height <= 0 or width <= 0 or top >= crop_height:
            continue
        if not should_paint_control(control):
            continue
        if control["type"] == "BarCtrl":
            paint_resource_bar(canvas, control, left, top, width, height, bar_ratio)
            continue
        trade.paint_control(canvas, control, left, top, width, height)

    paint_vertical_rail(canvas)


def paint_party_overlay(
    canvas: Image.Image,
    window: dict,
    by_path: dict[str, tuple[float, float, float, float]],
) -> None:
    font = trade.R._font(9)
    draw = ImageDraw.Draw(canvas)
    member_names = ("member0", "member1")
    leader_row = 1
    bar_ratios = ((0.82, 0.76, 0.91), (0.65, 0.48, 0.88))

    for row in range(MEMBER_COUNT):
        parent = f"PartyStatusWnd{row}"
        class_path = f"{parent}/ClassIcon"
        left, top, width, height = by_path[class_path]
        trade.paste_cropped(canvas, trade.load(CLASS_TEXTURE), int(left), int(top), int(width), int(height))

        cp, hp, mp = bar_ratios[row]
        for bar_name, ratio in (("barCP", cp), ("barHP", hp), ("barMP", mp)):
            path = f"{parent}/{bar_name}"
            control = find_control(window, bar_name, parent)
            rect = by_path[path]
            paint_resource_bar(canvas, control, *rect, ratio)

        name = member_names[row]
        name_top = row * ROW_HEIGHT_PX + 8
        draw.text((PLAYER_NAME_LEFT_PX, name_top + 1), name, fill=(220, 220, 220, 255), font=font)

        if row == leader_row:
            text_w = font.getbbox(name)[2] - font.getbbox(name)[0]
            trade.paste_cropped(
                canvas,
                trade.load(LEADER_TEXTURE),
                int(PLAYER_NAME_LEFT_PX + text_w + 1),
                name_top,
                11,
                11,
            )


def party(out: Path) -> None:
    document = compile_docs(DOCS, DOCS / "textures-map.json")
    window = next(item for item in document["windows"] if item["name"] == "PartyWnd")
    by_path, paths = build_path_index(window)
    height = ROW_HEIGHT_PX * MEMBER_COUNT

    original = Image.new("RGBA", (WINDOW_WIDTH_PX, height), (0, 0, 0, 0))
    paint_window_base(original, window, by_path, paths, bar_ratio=1.0)

    fineage = original.copy()
    paint_party_overlay(fineage, window, by_path)

    original.save(out / "PartyWnd-original.png")
    fineage.save(out / "PartyWnd-fineage.png")
    trade.side_by_side(
        original,
        fineage,
        out / "PartyWnd-original-vs-fineage.png",
        ("Original Interlude PartyWnd (2 members)", "Fineage PartyWnd (2 members)"),
    )


def main() -> int:
    if len(sys.argv) != 2:
        raise SystemExit(__doc__)
    out = Path(sys.argv[1])
    out.mkdir(parents=True, exist_ok=True)
    party(out)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())