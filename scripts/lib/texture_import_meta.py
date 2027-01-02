"""PNG import meta helpers shared by audit texture gap importers."""
from __future__ import annotations

import importlib.util
import re
from pathlib import Path

_ALPHA_USAGE_RE = re.compile(r"^(\s*alphaUsage: )\d+", re.MULTILINE)
_ALPHA_IS_TRANSPARENCY_RE = re.compile(r"^(\s*alphaIsTransparency: )\d+", re.MULTILINE)

_TRANSPARENCY_STEM_HINTS = ("deco", "sign", "adena", "_2sm", "_spm", "win", "tent", "flag")

_PNG_ALPHA = None


def _png_alpha_fn():
    global _PNG_ALPHA
    if _PNG_ALPHA is None:
        repo = Path(__file__).resolve().parents[2]
        spec = importlib.util.spec_from_file_location(
            "check_texture_alpha_import", repo / "scripts" / "check-texture-alpha-import.py"
        )
        mod = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(mod)
        _PNG_ALPHA = mod._png_alpha
    return _PNG_ALPHA


def png_has_cutout_alpha(png_path: Path) -> bool:
    """True when the PNG has an alpha channel with any texel below retail cutout threshold."""
    stats = _png_alpha_fn()(png_path.read_bytes())
    if stats is None:
        return False
    below, _total, lo = stats
    if below == -1:
        return lo < 250
    return below > 0


def stem_prefers_alpha_is_transparency(stem: str) -> bool:
    low = stem.lower()
    return any(hint in low for hint in _TRANSPARENCY_STEM_HINTS)


def apply_png_alpha_import_flags(meta_text: str, png_path: Path) -> str:
    """Set alphaUsage / alphaIsTransparency from PNG content and texture stem."""
    if not png_has_cutout_alpha(png_path):
        meta_text = _ALPHA_USAGE_RE.sub(r"\g<1>0", meta_text, count=1)
        meta_text = _ALPHA_IS_TRANSPARENCY_RE.sub(r"\g<1>0", meta_text, count=1)
        return meta_text
    meta_text = _ALPHA_USAGE_RE.sub(r"\g<1>1", meta_text, count=1)
    transparency = 1 if stem_prefers_alpha_is_transparency(png_path.stem) else 0
    meta_text = _ALPHA_IS_TRANSPARENCY_RE.sub(rf"\g<1>{transparency}", meta_text, count=1)
    return meta_text