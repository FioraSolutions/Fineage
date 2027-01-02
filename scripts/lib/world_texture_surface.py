"""Shared ue2-world-texture-flags.tsv helpers for world bare-texture material scripts."""
from __future__ import annotations

import re
from collections import defaultdict
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
TEXTURES_ROOT = REPO / "l2-unity/Assets/Resources/Data/Textures"
_SLOT_TEX = re.compile(
    r"^(Diffuse|Opacity) = Texture'(?:[^'.]+\.)*([^'.]+)'",
    re.MULTILINE,
)
FLAGS_TSV = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/ue2-world-texture-flags.tsv"
ROLE_TSV = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/staticmesh-material-shader-role.tsv"
COMMITTED_TSV = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/staticmesh-material-committed-mat.tsv"
MASKED_TSV = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/ue2-texture-masked.tsv"


def load_flag_rows() -> dict[tuple[str, str], tuple[bool, bool, bool]]:
    flags: dict[tuple[str, str], tuple[bool, bool, bool]] = {}
    if not FLAGS_TSV.is_file():
        return flags
    for line in FLAGS_TSV.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        pkg, tex, bm, ba, two = line.split("\t")
        flags[(pkg.lower(), tex.lower())] = (bm == "1", ba == "1", two == "1")
    return flags


def load_masked_keys() -> set[tuple[str, str]]:
    keys: set[tuple[str, str]] = set()
    if not MASKED_TSV.is_file():
        return keys
    for line in MASKED_TSV.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        pkg, tex = line.split("\t", 1)
        keys.add((pkg.lower(), tex.strip().lower()))
    return keys


def load_static_mesh_roles() -> set[tuple[str, str]]:
    roles: set[tuple[str, str]] = set()
    for line in ROLE_TSV.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        pkg, name, role = line.split("\t", 2)
        if role.strip() == "static_mesh":
            roles.add((pkg.lower(), name.lower()))
    return roles


def load_committed_rows() -> list[tuple[str, str, Path]]:
    rows: list[tuple[str, str, Path]] = []
    for line in COMMITTED_TSV.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        pkg, name, asset = line.split("\t", 2)
        path = REPO / "l2-unity" / asset.strip().replace("\\", "/")
        rows.append((pkg.lower(), name.lower(), path))
    return rows


def committed_texture_package_for_material(material_name: str) -> tuple[str | None, str | None]:
    """Resolve texture package from committed-mat rows. Fails on ambiguous names."""
    want = material_name.lower()
    matches = [(pkg, p) for pkg, name, p in load_committed_rows() if name == want]
    if not matches:
        return None, None
    pkgs = {pkg for pkg, _ in matches}
    if len(pkgs) > 1:
        return None, f"ambiguous texture package for material {material_name!r}: " + ", ".join(sorted(pkgs))
    return matches[0][0], None


def masked_cutout_keys(flags: dict[tuple[str, str], tuple[bool, bool, bool]] | None = None) -> set[tuple[str, str]]:
    flags = flags or load_flag_rows()
    masked = load_masked_keys()
    out: set[tuple[str, str]] = set(masked)
    for key, (bm, _ba, _two) in flags.items():
        if bm:
            out.add(key)
    return out


def load_bare_texture_opacity_shader_pairs() -> dict[tuple[str, str], str]:
    """(package, bare_texture) -> Shader name when Diffuse and Opacity are the same Texture."""
    pairs: dict[tuple[str, str], str] = {}
    ambiguous: set[tuple[str, str]] = set()
    if not TEXTURES_ROOT.is_dir():
        return pairs
    for path in TEXTURES_ROOT.rglob("Shader/*.props.txt"):
        pkg = path.relative_to(TEXTURES_ROOT).parts[0].lower()
        text = path.read_text(encoding="utf-8", errors="replace")
        diffuse = opacity = None
        for m in _SLOT_TEX.finditer(text):
            if m.group(1) == "Diffuse":
                diffuse = m.group(2).lower()
            elif m.group(1) == "Opacity":
                opacity = m.group(2).lower()
        if not diffuse or not opacity or diffuse != opacity:
            continue
        key = (pkg, diffuse)
        shader = path.name[: -len(".props.txt")]
        if key in pairs and pairs[key] != shader:
            ambiguous.add(key)
            continue
        pairs[key] = shader
    for key in ambiguous:
        pairs.pop(key, None)
    return pairs