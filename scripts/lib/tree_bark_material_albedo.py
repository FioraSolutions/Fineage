"""Tree bark .mat files must reference the diffuse PNG by its current .meta guid.

Stale guid pairs (reimported textures without rebaked materials) sample Unity's default
white _BaseMap and show solid white trunks (#3555).
"""
from __future__ import annotations

import re
from dataclasses import dataclass
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
TEX_ROOT = REPO / "l2-unity/Assets/Resources/Data/Textures"
SM_ROOT = REPO / "l2-unity/Assets/Resources/Data/StaticMeshes"

BARK_SHADER_GUID = "a9c3e7b14f8d42c0b6e15a94d2c78f01"

META_GUID_RE = re.compile(r"^guid:\s*([0-9a-f]{32})\s*$", re.MULTILINE | re.IGNORECASE)
MAT_TEX_RE = re.compile(
    r"(- _(?:BaseMap|MainTex):\s*\n\s*m_Texture: )\{fileID: \d+, guid: ([0-9a-f]{32}), type: 3\}",
    re.MULTILINE | re.IGNORECASE,
)
TEX_SLOT_PATCH_RE = re.compile(
    r"(- _(?:BaseMap|MainTex):\s*\n\s*m_Texture: )\{fileID: [^}]+\}",
    re.MULTILINE,
)


@dataclass(frozen=True)
class BarkAlbedoMismatch:
    mat_path: Path
    material_name: str
    mat_guid: str | None
    png_guid: str | None
    png_path: Path | None


def png_guid(png: Path) -> str | None:
    meta = Path(str(png) + ".meta")
    if not meta.is_file():
        return None
    m = META_GUID_RE.search(meta.read_text(encoding="utf-8", errors="replace"))
    return m.group(1).lower() if m else None


def diffuse_png_for_mat(mat_path: Path) -> Path | None:
    """Bare UTexture stem matches material stem; diffuse lives in the texture package folder."""
    stem = mat_path.stem
    if mat_path.parent.name != "Materials":
        return None
    pkg_dir = mat_path.parent.parent
    if pkg_dir.parent.name != "Textures":
        return None
    direct = pkg_dir / f"{stem}.png"
    if direct.is_file():
        return direct
    lower = {p.name.lower(): p for p in pkg_dir.glob("*.png")}
    hit = lower.get(f"{stem}.png")
    return hit


def iter_texture_tree_bark_mats() -> list[Path]:
    """Every retail tree-trunk slot on sway meshes plus *bark* bare textures."""
    seen: set[Path] = set()
    out: list[Path] = []
    try:
        import tree_sway_materials as tsm  # noqa: WPS433

        for exp in tsm.load_slot_expectations().values():
            if exp.family != "tree_bark" or exp.mat_path is None:
                continue
            p = exp.mat_path.resolve()
            if p.is_file() and p not in seen:
                seen.add(p)
                out.append(p)
    except Exception:
        pass
    if TEX_ROOT.is_dir():
        for mat in TEX_ROOT.rglob("*.mat"):
            if mat.parent.name != "Materials" or "bark" not in mat.stem.lower():
                continue
            p = mat.resolve()
            if p not in seen:
                seen.add(p)
                out.append(p)
    return sorted(out)


def mat_base_map_guid(mat_path: Path) -> str | None:
    text = mat_path.read_text(encoding="utf-8", errors="replace")
    m = re.search(
        r"- _BaseMap:\s*\n\s*m_Texture: \{fileID: \d+, guid: ([0-9a-f]{32}), type: 3\}",
        text,
        re.IGNORECASE,
    )
    return m.group(1).lower() if m else None


def find_mismatches(mats: list[Path] | None = None) -> list[BarkAlbedoMismatch]:
    if mats is None:
        mats = iter_texture_tree_bark_mats()
    mismatches: list[BarkAlbedoMismatch] = []
    for mat in mats:
        png = diffuse_png_for_mat(mat)
        if png is None:
            continue
        want = png_guid(png)
        have = mat_base_map_guid(mat)
        if want is None:
            continue
        if have != want:
            mismatches.append(
                BarkAlbedoMismatch(mat, mat.stem, have, want, png),
            )
    return mismatches


def patch_mat_albedo_guids(mat_path: Path, guid: str) -> bool:
    text = mat_path.read_text(encoding="utf-8", errors="replace")
    slot = f"{{fileID: 2800000, guid: {guid}, type: 3}}"
    new_text = TEX_SLOT_PATCH_RE.sub(rf"\g<1>{slot}", text)
    if new_text == text:
        return False
    mat_path.write_text(new_text, encoding="utf-8")
    return True


def mirror_static_mesh_fork_for(textures_mat: Path) -> Path | None:
    """StaticMeshes/*/Materials/<stem>.mat fork for the same bark name, if present."""
    stem = textures_mat.stem
    if not SM_ROOT.is_dir():
        return None
    for fork in SM_ROOT.rglob(f"Materials/{stem}.mat"):
        if fork.is_file():
            return fork
    return None