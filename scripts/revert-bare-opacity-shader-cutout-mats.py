#!/usr/bin/env python3
"""Strip mistaken AlphaTest from bare Texture mats that retail binds via Opacity Shader rows."""
from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
if str(ROOT / "scripts" / "lib") not in sys.path:
    sys.path.insert(0, str(ROOT / "scripts" / "lib"))

from world_texture_surface import (  # noqa: E402
    load_bare_texture_opacity_shader_pairs,
    load_committed_rows,
)

ALPHA_CLIP_RE = re.compile(r"^(\s*-\s*_AlphaClip:\s*)([0-9.eE+-]+)\s*$", re.MULTILINE)
QUEUE_RE = re.compile(r"^(\s*m_CustomRenderQueue:\s*)(-?\d+)\s*$", re.MULTILINE)
TAGMAP_CUTOUT_RE = re.compile(
    r"  stringTagMap:\n    RenderType: TransparentCutout",
    re.MULTILINE,
)


def revert_cutout(text: str) -> str:
    if "_ALPHATEST_ON" not in text and "m_CustomRenderQueue: 2450" not in text:
        return text
    text = ALPHA_CLIP_RE.sub(r"\g<1>0", text, count=1)
    text = QUEUE_RE.sub(r"\g<1>-1", text, count=1)
    text = text.replace("  - _ALPHATEST_ON\n", "")
    text = text.replace("  m_ValidKeywords:\n  - _ALPHATEST_ON", "  m_ValidKeywords: []")
    text = TAGMAP_CUTOUT_RE.sub("  stringTagMap:\n    RenderType: Opaque", text, count=1)
    return text


def main() -> int:
    pairs = load_bare_texture_opacity_shader_pairs()
    reverted = 0
    for pkg, name, mat_path in load_committed_rows():
        if (pkg, name) not in pairs or not mat_path.is_file():
            continue
        text = mat_path.read_text(encoding="utf-8")
        new_text = revert_cutout(text)
        if new_text == text:
            continue
        mat_path.write_text(new_text, encoding="utf-8")
        reverted += 1
        print("reverted cutout", mat_path.relative_to(ROOT / "l2-unity"))
    print(f"revert-bare-opacity-shader-cutout-mats: reverted={reverted}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())