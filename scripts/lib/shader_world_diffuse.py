"""Shared helpers for world Shader *_mask / *_side diffuse texture resolution."""
from __future__ import annotations

import re
from pathlib import Path

DIFFUSE_TEXTURE_RE = re.compile(
    r"^Diffuse\s*=\s*Texture'([^']+)'", re.MULTILINE | re.IGNORECASE
)


def diffuse_texture_reference(props_text: str) -> str | None:
    m = DIFFUSE_TEXTURE_RE.search(props_text)
    return m.group(1) if m else None


def diffuse_short_name(reference: str) -> str:
    return reference.rsplit(".", 1)[-1]


def is_mask_or_side_shader_stem(stem: str) -> bool:
    low = stem.lower()
    return low.endswith("_mask") or low.endswith("_side")


def iter_world_shader_mask_side_props(textures_root: Path) -> list[Path]:
    out: list[Path] = []
    shader_dir_name = "Shader"
    for shader_dir in textures_root.glob(f"*/{shader_dir_name}"):
        if not shader_dir.is_dir():
            continue
        for path in sorted(shader_dir.glob("*.props.txt")):
            stem = path.name[: -len(".props.txt")]
            if is_mask_or_side_shader_stem(stem):
                out.append(path)
    return out