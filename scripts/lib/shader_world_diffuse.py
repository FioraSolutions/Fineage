"""Shared helpers for world Shader diffuse resolution (*_mask / *_side and OB_Masked static_mesh)."""
from __future__ import annotations

import re
from pathlib import Path

DIFFUSE_TEXTURE_RE = re.compile(
    r"^Diffuse\s*=\s*Texture'([^']+)'", re.MULTILINE | re.IGNORECASE
)
DIFFUSE_FINAL_BLEND_RE = re.compile(
    r"^Diffuse\s*=\s*FinalBlend'([^']+)'", re.MULTILINE | re.IGNORECASE
)
FINAL_BLEND_MATERIAL_TEXTURE_RE = re.compile(
    r"^Material\s*=\s*Texture'([^']+)'", re.MULTILINE | re.IGNORECASE
)
OB_MASKED_RE = re.compile(
    r"^OutputBlending\s*=\s*OB_Masked\b", re.MULTILINE | re.IGNORECASE
)


def _texture_package_dirs(textures_root: Path) -> dict[str, str]:
    return {child.name.lower(): child.name for child in textures_root.iterdir() if child.is_dir()}


def _final_blend_search_packages(
    final_blend_ref: str, shader_package: str, textures_root: Path
) -> list[str]:
    """Package folders to search for FinalBlend props, honoring a leading package qualifier."""
    ordered: list[str] = []
    segments = final_blend_ref.split(".")
    if len(segments) > 1:
        prefix_l = segments[0].lower()
        dirs = _texture_package_dirs(textures_root)
        if prefix_l in dirs and dirs[prefix_l] != shader_package:
            ordered.append(dirs[prefix_l])
    if shader_package not in ordered:
        ordered.append(shader_package)
    return ordered


def _final_blend_leaf_texture(
    final_blend_ref: str, shader_package: str, textures_root: Path
) -> str | None:
    """Resolve FinalBlend'importPkg.name' to the leaf Texture'…' used as Material."""
    short = final_blend_ref.rsplit(".", 1)[-1]
    for package in _final_blend_search_packages(final_blend_ref, shader_package, textures_root):
        for folder in ("FinalBlend", "finalblend"):
            props_path = textures_root / package / folder / f"{short}.props.txt"
            if not props_path.is_file():
                continue
            body = props_path.read_text(encoding="utf-8", errors="replace")
            m = FINAL_BLEND_MATERIAL_TEXTURE_RE.search(body)
            if m:
                return m.group(1)
    return None


def diffuse_texture_reference(
    props_text: str,
    *,
    shader_package: str | None = None,
    textures_root: Path | None = None,
) -> str | None:
    m = DIFFUSE_TEXTURE_RE.search(props_text)
    if m:
        return m.group(1)
    fb = DIFFUSE_FINAL_BLEND_RE.search(props_text)
    if not fb or shader_package is None or textures_root is None:
        return None
    return _final_blend_leaf_texture(fb.group(1), shader_package, textures_root)


def diffuse_short_name(reference: str) -> str:
    return reference.rsplit(".", 1)[-1]


def is_mask_or_side_shader_stem(stem: str) -> bool:
    low = stem.lower()
    return low.endswith("_mask") or low.endswith("_side")


def is_ob_masked_shader_props(props_text: str) -> bool:
    return OB_MASKED_RE.search(props_text) is not None


def load_static_mesh_shader_stems(role_tsv: Path) -> set[tuple[str, str]]:
    """Lowercase (package, shader_stem) pairs with role static_mesh."""
    keys: set[tuple[str, str]] = set()
    if not role_tsv.is_file():
        return keys
    for line in role_tsv.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        pkg, name, role = line.split("\t", 2)
        if role.strip() != "static_mesh":
            continue
        keys.add((pkg.lower(), name.lower()))
    return keys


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


def iter_world_ob_masked_static_mesh_shader_props(
    textures_root: Path, role_tsv: Path
) -> list[Path]:
    """Shader props with OB_Masked and static_mesh role (e.g. di_deco04_2sm finial cross-planes)."""
    static_mesh = load_static_mesh_shader_stems(role_tsv)
    out: list[Path] = []
    shader_dir_name = "Shader"
    for shader_dir in textures_root.glob(f"*/{shader_dir_name}"):
        if not shader_dir.is_dir():
            continue
        package = shader_dir.parent.name
        for path in sorted(shader_dir.glob("*.props.txt")):
            stem = path.name[: -len(".props.txt")]
            if is_mask_or_side_shader_stem(stem):
                continue
            if (package.lower(), stem.lower()) not in static_mesh:
                continue
            body = path.read_text(encoding="utf-8", errors="replace")
            if is_ob_masked_shader_props(body):
                out.append(path)
    return out


def iter_world_shader_albedo_rebake_props(textures_root: Path, role_tsv: Path) -> list[Path]:
    """Union of *_mask/*_side props and OB_Masked static_mesh Shader props."""
    seen: set[Path] = set()
    ordered: list[Path] = []
    for path in iter_world_shader_mask_side_props(textures_root) + iter_world_ob_masked_static_mesh_shader_props(
        textures_root, role_tsv
    ):
        if path in seen:
            continue
        seen.add(path)
        ordered.append(path)
    return ordered