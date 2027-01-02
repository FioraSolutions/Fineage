"""Committed world .mat files must bind _BaseMap/_MainTex to the diffuse PNG's current .meta guid.

After texture PNG reimports, stale serialized guids resolve to nothing and meshes render solid grey (#3542, #3555, #2713).
"""
from __future__ import annotations

import re
from dataclasses import dataclass
from functools import lru_cache
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
TEX_ROOT = REPO / "l2-unity/Assets/Resources/Data/Textures"
SM_ROOT = REPO / "l2-unity/Assets/Resources/Data/StaticMeshes"
COMMITTED = (
    REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/staticmesh-material-committed-mat.tsv"
)

META_GUID_RE = re.compile(r"^guid:\s*([0-9a-f]{32})\s*$", re.MULTILINE | re.IGNORECASE)
DIFFUSE_TEXTURE_RE = re.compile(
    r"^Diffuse\s*=\s*Texture'([^']+)'", re.MULTILINE | re.IGNORECASE
)
MAT_TEX_GUID_RE = re.compile(
    r"- _(?:BaseMap|MainTex):\s*\n\s*m_Texture: \{fileID: (\d+), guid: ([0-9a-f]{32}), type: 3\}",
    re.MULTILINE | re.IGNORECASE,
)
MAT_UNBOUND_BASE_RE = re.compile(
    r"- _BaseMap:\s*\n\s*m_Texture: \{fileID: 0\}",
    re.MULTILINE,
)
TEX_SLOT_PATCH_RE = re.compile(
    r"(- _(?:BaseMap|MainTex):\s*\n\s*m_Texture: )\{fileID: [^}]+\}",
    re.MULTILINE,
)

# Texture package folder (under Textures/) -> StaticMeshes package folder for FBX importer forks.
TEXTURE_TO_MESH_PACKAGE: dict[str, str] = {
    "dion_sv_t": "Dion_SV_S",
    "dion_v_tx": "Dion_V_SX",
}

DION_TEXTURE_PACKAGES = frozenset(TEXTURE_TO_MESH_PACKAGE.keys())

_FORK_STEM_SUFFIXES = ("_2sm", "_2SM")


@dataclass(frozen=True)
class AlbedoGuidMismatch:
    mat_path: Path
    package: str
    material_name: str
    mat_guid: str | None
    png_guid: str | None
    png_path: Path | None
    skip_repair: bool = False


def png_guid(png: Path) -> str | None:
    meta = Path(str(png) + ".meta")
    if not meta.is_file():
        return None
    m = META_GUID_RE.search(meta.read_text(encoding="utf-8", errors="replace"))
    return m.group(1).lower() if m else None


def _png_index_for_package(pkg_dir: Path) -> dict[str, Path]:
    if not pkg_dir.is_dir():
        return {}
    return {p.name.lower(): p for p in pkg_dir.glob("*.png")}


@lru_cache(maxsize=256)
def _package_png_index(package: str) -> dict[str, Path]:
    return _png_index_for_package(TEX_ROOT / package)


def diffuse_png_for_material(package: str, material_name: str) -> Path | None:
    pkg_dir = TEX_ROOT / package
    if not pkg_dir.is_dir():
        return None
    by_name = _package_png_index(package)
    direct = by_name.get(f"{material_name}.png")
    if direct is not None:
        return direct
    for suffix in _FORK_STEM_SUFFIXES:
        if material_name.endswith(suffix):
            stem = material_name[: -len(suffix)]
            hit = by_name.get(f"{stem}.png")
            if hit is not None:
                return hit
    props = pkg_dir / "Shader" / f"{material_name}.props.txt"
    if props.is_file():
        body = props.read_text(encoding="utf-8", errors="replace")
        ref = DIFFUSE_TEXTURE_RE.search(body)
        if ref:
            stem = ref.group(1).rsplit(".", 1)[-1]
            hit = by_name.get(f"{stem}.png")
            if hit is not None:
                return hit
            candidate = pkg_dir / f"{stem}.png"
            if candidate.is_file():
                return candidate
    return None


def mat_base_map_guid(mat_path: Path) -> str | None:
    text = mat_path.read_text(encoding="utf-8", errors="replace")
    m = MAT_TEX_GUID_RE.search(text)
    if m:
        if m.group(1) == "0":
            return None
        return m.group(2).lower()
    if MAT_UNBOUND_BASE_RE.search(text):
        return None
    return None


def iter_committed_mat_rows(packages: frozenset[str] | None = None) -> list[tuple[str, str, Path]]:
    rows: list[tuple[str, str, Path]] = []
    for line in COMMITTED.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        pkg, name, asset = line.split("\t", 2)
        if packages is not None and pkg not in packages:
            continue
        mat_path = (REPO / "l2-unity" / asset.strip().replace("\\", "/")).resolve()
        rows.append((pkg, name, mat_path))
    return rows


@lru_cache(maxsize=1)
def committed_mat_path_index() -> dict[Path, tuple[str, str]]:
    """Absolute .mat path -> (texture_package, shader_material_name)."""
    out: dict[Path, tuple[str, str]] = {}
    for pkg, name, mat_path in iter_committed_mat_rows():
        if mat_path.is_file():
            out[mat_path.resolve()] = (pkg, name)
    return out


@lru_cache(maxsize=1)
def texture_meta_guid_index() -> frozenset[str]:
    guids: set[str] = set()
    for meta in TEX_ROOT.rglob("*.meta"):
        text = meta.read_text(encoding="utf-8", errors="replace")
        if "TextureImporter" not in text and "textureType:" not in text:
            continue
        m = META_GUID_RE.search(text)
        if m:
            guids.add(m.group(1).lower())
    return frozenset(guids)


def static_mesh_fork_mat(texture_package: str, material_name: str) -> Path | None:
    mesh_pkg = TEXTURE_TO_MESH_PACKAGE.get(texture_package)
    if mesh_pkg is None:
        return None
    fork = SM_ROOT / mesh_pkg / "Materials" / f"{material_name}.mat"
    return fork if fork.is_file() else None


def iter_dion_town_world_mats() -> list[Path]:
    """Committed Dion town texture mats plus matching StaticMeshes/*/Materials forks."""
    seen: set[Path] = set()
    out: list[Path] = []
    for _pkg, name, mat_path in iter_committed_mat_rows(DION_TEXTURE_PACKAGES):
        if mat_path.is_file() and mat_path not in seen:
            seen.add(mat_path)
            out.append(mat_path)
        fork = static_mesh_fork_mat(_pkg, name)
        if fork is not None and fork not in seen:
            seen.add(fork)
            out.append(fork)
    mesh_dirs = [SM_ROOT / folder for folder in TEXTURE_TO_MESH_PACKAGE.values()]
    for mesh_dir in mesh_dirs:
        mat_dir = mesh_dir / "Materials"
        if not mat_dir.is_dir():
            continue
        texture_pkg = next(k for k, v in TEXTURE_TO_MESH_PACKAGE.items() if v == mesh_dir.name)
        for mat in mat_dir.glob("*.mat"):
            if diffuse_png_for_material(texture_pkg, mat.stem) is None:
                continue
            p = mat.resolve()
            if p not in seen:
                seen.add(p)
                out.append(p)
    return sorted(out)


def iter_all_world_material_mats() -> list[tuple[str, str, Path]]:
    """(texture_package, material_name, mat_path) for every in-repo world material slot we can validate."""
    seen_slots: set[tuple[str, str]] = set()
    seen_paths: set[Path] = set()
    out: list[tuple[str, str, Path]] = []
    path_index = committed_mat_path_index()

    def add(pkg: str, name: str, mat_path: Path, *, slot_only: bool = False) -> None:
        p = mat_path.resolve()
        if not p.is_file():
            return
        slot = (pkg, name)
        if slot in seen_slots:
            return
        if not slot_only and p in seen_paths:
            return
        seen_slots.add(slot)
        seen_paths.add(p)
        out.append((pkg, name, p))

    for pkg, name, mat_path in iter_committed_mat_rows():
        add(pkg, name, mat_path, slot_only=True)

    if TEX_ROOT.is_dir():
        for mat_dir in TEX_ROOT.glob("*/Materials"):
            if not mat_dir.is_dir():
                continue
            package = mat_dir.parent.name
            for mat in mat_dir.glob("*.mat"):
                add(package, mat.stem, mat)

    if SM_ROOT.is_dir():
        for mat_dir in SM_ROOT.glob("*/Materials"):
            if not mat_dir.is_dir():
                continue
            for mat in mat_dir.glob("*.mat"):
                p = mat.resolve()
                if p in seen_paths:
                    continue
                keyed = path_index.get(p)
                if keyed is not None:
                    add(keyed[0], keyed[1], mat)
                    continue
                mesh_pkg = mat_dir.parent.name
                texture_pkg = next(
                    (t for t, m in TEXTURE_TO_MESH_PACKAGE.items() if m == mesh_pkg),
                    None,
                )
                if texture_pkg is not None:
                    add(texture_pkg, mat.stem, mat)

    return out


def package_and_name_for_mat(mat_path: Path) -> tuple[str, str] | None:
    rel = mat_path.resolve().relative_to(REPO / "l2-unity" / "Assets" / "Resources" / "Data")
    parts = rel.as_posix().split("/")
    if len(parts) < 4 or parts[2] != "Materials":
        return None
    kind, package_folder, _materials, stem_file = parts[0], parts[1], parts[2], parts[3]
    stem = Path(stem_file).stem
    if kind == "Textures":
        return package_folder, stem
    if kind == "StaticMeshes":
        texture_pkg = next(
            (t for t, m in TEXTURE_TO_MESH_PACKAGE.items() if m == package_folder),
            None,
        )
        if texture_pkg is None:
            keyed = committed_mat_path_index().get(mat_path.resolve())
            return keyed
        return texture_pkg, stem
    return None


def should_skip_repair(mat_guid: str | None, want: str) -> bool:
    """Do not rebind when the serialized guid still resolves to a live in-repo texture."""
    if mat_guid is None or mat_guid == want:
        return False
    return mat_guid in texture_meta_guid_index()


def mismatch_for_mat(
    package: str, material_name: str, mat_path: Path
) -> AlbedoGuidMismatch | None:
    png = diffuse_png_for_material(package, material_name)
    if png is None:
        return None
    want = png_guid(png)
    if want is None:
        return None
    have = mat_base_map_guid(mat_path)
    if have == want:
        return None
    return AlbedoGuidMismatch(
        mat_path,
        package,
        material_name,
        have,
        want,
        png,
        skip_repair=should_skip_repair(have, want),
    )


def find_mismatches(mats: list[Path] | None = None) -> list[AlbedoGuidMismatch]:
    """Default: Dion town world mats (legacy callers / #3542 guard)."""
    if mats is None:
        mats = iter_dion_town_world_mats()
    mismatches: list[AlbedoGuidMismatch] = []
    for mat in mats:
        key = package_and_name_for_mat(mat)
        if key is None:
            continue
        row = mismatch_for_mat(key[0], key[1], mat)
        if row is not None:
            mismatches.append(row)
    return mismatches


def find_world_albedo_mismatches() -> list[AlbedoGuidMismatch]:
    mismatches: list[AlbedoGuidMismatch] = []
    for package, name, mat in iter_all_world_material_mats():
        row = mismatch_for_mat(package, name, mat)
        if row is not None:
            mismatches.append(row)
    return mismatches


def patch_mat_albedo_guids(mat_path: Path, guid: str) -> bool:
    text = mat_path.read_text(encoding="utf-8", errors="replace")
    slot = f"{{fileID: 2800000, guid: {guid}, type: 3}}"
    new_text = TEX_SLOT_PATCH_RE.sub(rf"\g<1>{slot}", text)
    if new_text == text:
        return False
    mat_path.write_text(new_text, encoding="utf-8")
    return True