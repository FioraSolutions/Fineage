"""Shared actor material classification tables and heuristics (#2335 / #2499).

Single source of truth for TSV paths and Python-side lookups that must stay aligned with
``L2ActorMaterialSetup`` in C#. ``scripts/check-l2-actor-material-setup-parity.py`` asserts the
relative paths match the C# constants and golden vectors for ``naming_implies_cutout``.
"""
from __future__ import annotations

from pathlib import Path

REPO = Path(__file__).resolve().parents[2]

OPAQUE_SPECULAR_SHADER_TABLE_RELATIVE = "Data/Meta/Materials/ue2-shader-opaque-specular.tsv"
MASKED_TEXTURE_TABLE_RELATIVE = "Data/Meta/Materials/ue2-texture-masked.tsv"
ARMOR_CUTOUT_TABLE_RELATIVE = "Data/Meta/Materials/ue2-actor-armor-cutout.tsv"

OPAQUE_SPECULAR_SHADER_TABLE = REPO / "l2-unity/Assets/StreamingAssets" / OPAQUE_SPECULAR_SHADER_TABLE_RELATIVE
MASKED_TEXTURE_TABLE = REPO / "l2-unity/Assets/StreamingAssets" / MASKED_TEXTURE_TABLE_RELATIVE
ARMOR_CUTOUT_TABLE = REPO / "l2-unity/Assets/StreamingAssets" / ARMOR_CUTOUT_TABLE_RELATIVE


def naming_implies_cutout(name: str) -> bool:
    """L2ActorMaterialSetup.NamingImpliesCutout."""
    n = name.lower()
    return (
        n.endswith(("_t01", "_t02", "_t03"))
        or "_t00_h" in n
        or "_m00_ah" in n
        or "_m00_bh" in n
        or n.endswith(("_ah", "_bh"))
        or "_wand" in n
        or "_wing" in n
    )


def _shader_names_from_tsv(table_path: Path, *, label: str) -> set[str]:
    if not table_path.is_file():
        raise FileNotFoundError(f"{label}: material table missing: {table_path}")
    names: set[str] = set()
    for line in table_path.read_text(encoding="utf-8").splitlines():
        cells = line.split("\t")
        if len(cells) >= 2 and cells[0] != "package":
            names.add(cells[1].strip())
    if not names:
        raise ValueError(f"{label}: material table has no shader rows: {table_path}")
    return names


_OPAQUE_SPECULAR_SHADERS: set[str] | None = None


def original_opaque_specular_shader(name: str) -> bool:
    """L2ActorMaterialSetup.IsOriginalOpaqueSpecularShader: opaque UE2 Shader with SpecularityMask (#2499)."""
    global _OPAQUE_SPECULAR_SHADERS
    if _OPAQUE_SPECULAR_SHADERS is None:
        _OPAQUE_SPECULAR_SHADERS = {
            n.lower() for n in _shader_names_from_tsv(OPAQUE_SPECULAR_SHADER_TABLE, label="opaque specular shader")
        }
    return name.lower() in _OPAQUE_SPECULAR_SHADERS


def original_texture_masked(name: str) -> bool:
    """L2ActorMaterialSetup.IsOriginalMaskedTexture: plain UE2 Texture with bMasked."""
    if not MASKED_TEXTURE_TABLE.is_file():
        return False
    low = name.lower()
    for line in MASKED_TEXTURE_TABLE.read_text(encoding="utf-8").splitlines()[1:]:
        cells = line.split("\t")
        if len(cells) >= 2 and cells[1].strip().lower() == low:
            return True
    return False


def reset_caches_for_tests() -> None:
    global _OPAQUE_SPECULAR_SHADERS
    _OPAQUE_SPECULAR_SHADERS = None