"""Python mirror of L2AlphaTestReferenceIndex (Editor) for CI and .meta batch updates."""

from __future__ import annotations

import re
from functools import lru_cache
from pathlib import Path

from asset_import_policy import L2_UNITY, REPO_ROOT

TEXTURE_INDEX = (
    L2_UNITY / "Assets/StreamingAssets/Data/Meta/Materials/ue2-texture-index.tsv"
)
TEXTURES_ROOT = L2_UNITY / "Assets/Resources/Data/Textures"

_PROP_LINE = re.compile(r"^(\w+) = (.*)$", re.MULTILINE)
_TEXTURE_REF = re.compile(r"^Texture'([^']+)'$")


def short_name(reference: str) -> str:
    if not reference:
        return reference
    dot = reference.rfind(".")
    return reference[dot + 1 :] if dot >= 0 else reference


def preserves_coverage(reference: float) -> bool:
    return reference > 0.0


@lru_cache(maxsize=1)
def _load() -> tuple[dict[str, float], dict[str, str]]:
    by_texture: dict[str, float] = {}
    key_by_asset: dict[str, str] = {}

    if not TEXTURE_INDEX.is_file():
        raise FileNotFoundError(f"[AlphaRef] texture index missing: {TEXTURE_INDEX}")

    lines = TEXTURE_INDEX.read_text(encoding="utf-8").splitlines()
    for line in lines[1:]:
        cells = line.split("\t")
        if len(cells) < 3 or not cells[0]:
            continue
        asset_key = ("Assets/Resources/" + cells[2]).lower()
        key_by_asset[asset_key] = cells[0]

    if not TEXTURES_ROOT.is_dir():
        raise FileNotFoundError(f"[AlphaRef] textures folder missing: {TEXTURES_ROOT}")

    for file in TEXTURES_ROOT.rglob("*.props.txt"):
        fields: dict[str, str] = {}
        for m in _PROP_LINE.finditer(file.read_text(encoding="utf-8")):
            fields[m.group(1)] = m.group(2).strip()
        if fields.get("AlphaTest") != "true":
            continue
        ref_text = fields.get("AlphaRef")
        if not ref_text or not ref_text.isdigit():
            continue
        reference = int(ref_text) / 255.0
        for slot in ("Diffuse", "Opacity"):
            value = fields.get(slot)
            if not value:
                continue
            tm = _TEXTURE_REF.match(value)
            if not tm:
                continue
            key = short_name(tm.group(1)).lower()
            existing = by_texture.get(key)
            if existing is not None and abs(existing - reference) > 1e-6:
                continue
            by_texture[key] = reference

    return by_texture, key_by_asset


def try_get(asset_path: str) -> float | None:
    """Unity asset path (Assets/.../name.png) -> AlphaRef/255, or None when no cutout material uses it."""
    by_texture, key_by_asset = _load()
    if not asset_path:
        return None
    without_ext = asset_path.replace("\\", "/")
    if without_ext.lower().endswith(".png"):
        without_ext = without_ext[:-4]
    without_ext = without_ext.lower()
    short = key_by_asset.get(without_ext)
    if short is None:
        return None
    return by_texture.get(short.lower())


def iter_cutout_texture_asset_paths() -> list[tuple[str, float]]:
    """(Assets/Resources/.../name.png, AlphaRef/255) for every indexed cutout texture."""
    by_texture, _key_by_asset = _load()
    out: list[tuple[str, float]] = []
    lines = TEXTURE_INDEX.read_text(encoding="utf-8").splitlines()
    for line in lines[1:]:
        cells = line.split("\t")
        if len(cells) < 3 or not cells[0]:
            continue
        ref = by_texture.get(cells[0].lower())
        if ref is None:
            continue
        out.append((f"Assets/Resources/{cells[2]}.png", ref))
    return out


def invalidate_cache() -> None:
    _load.cache_clear()