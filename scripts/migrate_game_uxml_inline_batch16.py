#!/usr/bin/env python3
"""#3011 Batch 16: move inline style=\"...\" on Game/**/*.uxml into USS classes."""

from __future__ import annotations

import re
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
GAME_UI = REPO / "l2-unity/Assets/Resources/Data/UI/_Elements/Game"
L2_USS = REPO / "l2-unity/Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss"
OPTION_USS = GAME_UI / "OptionWnd.uss"

INLINE_STYLE_RE = re.compile(r'\sstyle="([^"]*)"')
OPEN_TAG_RE = re.compile(r"<(?:(\w+):)?(\w+)([^>]*)/?>")
NAME_ATTR_RE = re.compile(r'\bname="([^"]*)"')
CLASS_ATTR_RE = re.compile(r'\bclass="([^"]*)"')

def slug_from_rel(rel: str) -> str:
    stem = rel.replace("\\", "/")
    if stem.endswith(".uxml"):
        stem = stem[: -len(".uxml")]
    return "il-native-" + stem.replace("/", "-").lower()


def split_inline_style(style: str) -> list[str]:
    """Split inline style on ';' but not inside (...)."""
    parts: list[str] = []
    buf: list[str] = []
    depth = 0
    for ch in style:
        if ch == "(":
            depth += 1
        elif ch == ")":
            depth = max(0, depth - 1)
        if ch == ";" and depth == 0:
            chunk = "".join(buf).strip()
            if chunk:
                parts.append(chunk)
            buf = []
        else:
            buf.append(ch)
    tail = "".join(buf).strip()
    if tail:
        parts.append(tail)
    return parts


def style_to_uss_block(style: str) -> str:
    lines = []
    for part in split_inline_style(style):
        if ":" not in part:
            continue
        prop, val = part.split(":", 1)
        val = val.strip().replace("&apos;", "'")
        lines.append(f"    {prop.strip()}: {val};")
    return "\n".join(lines)


def migrate_file(path: Path, prefix: str) -> tuple[str, list[str], int]:
    text = path.read_text(encoding="utf-8")
    anon: dict[str, int] = {}
    uss_rules: list[str] = []
    count = 0

    while True:
        m = INLINE_STYLE_RE.search(text)
        if not m:
            break
        style = m.group(1)
        style_start = m.start()

        tag_start = text.rfind("<", 0, style_start)
        if tag_start < 0:
            raise RuntimeError(f"no open tag before style at {path}:{text.count(chr(10), 0, style_start)}")

        tag_end = text.find(">", style_start)
        if tag_end < 0:
            raise RuntimeError("unclosed tag")

        open_tag = text[tag_start : tag_end + 1]
        stripped_tag = open_tag.rstrip()
        is_self_closing = stripped_tag.endswith("/>")

        tag_name_m = re.match(r"<(?:(\w+):)?(\w+)", open_tag)
        tag = (tag_name_m.group(2) if tag_name_m else "element").lower()

        name_m = NAME_ATTR_RE.search(open_tag)
        if name_m:
            ident = re.sub(r"[^a-zA-Z0-9]+", "", name_m.group(1)).lower() or tag
        else:
            anon[tag] = anon.get(tag, 0) + 1
            ident = f"{tag}-{anon[tag]}"

        class_name = f"{prefix}-{ident}"
        uss_rules.append(f".{class_name} {{\n{style_to_uss_block(style)}\n}}")
        count += 1

        core = INLINE_STYLE_RE.sub("", open_tag, count=1).strip()
        if core.endswith("/>"):
            core = core[:-2].rstrip()
        elif core.endswith(">"):
            core = core[:-1].rstrip()

        if 'class="' in core:
            core = CLASS_ATTR_RE.sub(
                lambda cm: f'class="{cm.group(1)} {class_name}"', core, count=1
            )
        else:
            core = core + f' class="{class_name}"'

        new_open = core + (" />" if is_self_closing else ">")
        text = text[:tag_start] + new_open + text[tag_end + 1 :]

    return text, uss_rules, count


def main() -> int:
    l2_blocks: list[str] = []
    option_blocks: list[str] = []
    total = 0

    for path in sorted(GAME_UI.rglob("*.uxml")):
        rel = path.relative_to(GAME_UI).as_posix()
        if 'style="' not in path.read_text(encoding="utf-8"):
            continue

        prefix = slug_from_rel(rel)
        new_text, rules, n = migrate_file(path, prefix)
        if n == 0:
            continue
        path.write_text(new_text, encoding="utf-8")
        total += n
        block = f"/* #3011 Batch 16: {rel} */\n\n" + "\n\n".join(rules) + "\n"
        if rel == "OptionWnd.uxml":
            option_blocks.append(block)
        else:
            l2_blocks.append(block)
        print(f"{rel}: {n}")

    if l2_blocks:
        l2 = L2_USS.read_text(encoding="utf-8")
        if "/* #3011 Batch 16:" not in l2:
            L2_USS.write_text(
                l2.rstrip()
                + "\n\n/* #3011 Batch 16: final inline-only Game UXML */\n\n"
                + "\n\n".join(l2_blocks),
                encoding="utf-8",
            )

    if option_blocks:
        opt = OPTION_USS.read_text(encoding="utf-8")
        if "/* #3011 Batch 16:" not in opt:
            OPTION_USS.write_text(opt.rstrip() + "\n\n" + "\n\n".join(option_blocks), encoding="utf-8")

    print(f"Total: {total}")
    return 0


if __name__ == "__main__":
    sys.exit(main())