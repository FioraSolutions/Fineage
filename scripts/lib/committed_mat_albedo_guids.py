"""Committed world .mat files must bind _BaseMap/_MainTex to the diffuse PNG's current .meta guid.

After texture PNG reimports, stale serialized guids resolve to nothing and meshes render solid grey (#3542, #3555, #2713).
"""
from __future__ import annotations

import re
from dataclasses import dataclass, field
from functools import lru_cache
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
ASSETS_ROOT = REPO / "l2-unity/Assets"
TEX_ROOT = REPO / "l2-unity/Assets/Resources/Data/Textures"
SM_ROOT = REPO / "l2-unity/Assets/Resources/Data/StaticMeshes"
COMMITTED = (
    REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/staticmesh-material-committed-mat.tsv"
)

META_GUID_RE = re.compile(r"^guid:\s*([0-9a-f]{32})\s*$", re.MULTILINE | re.IGNORECASE)
DIFFUSE_TEXTURE_RE = re.compile(
    r"^Diffuse\s*=\s*Texture'([^']+)'", re.MULTILINE | re.IGNORECASE
)
MAT_ALBEDO_SLOT_RE = re.compile(
    r"- (_BaseMap|_MainTex):\s*\n\s*m_Texture: \{fileID: (\d+)(?:, guid: ([0-9a-f]{32}), type: 3)?\}",
    re.MULTILINE | re.IGNORECASE,
)
TEX_SLOT_PATCH_RE = re.compile(
    r"(- _(?:BaseMap|MainTex):\s*\n\s*m_Texture: )\{fileID: [^}]+\}",
    re.MULTILINE,
)
SHADER_GUID_RE = re.compile(
    r"m_Shader: \{fileID: \d+, guid: ([0-9a-f]{32}), type: 3\}",
    re.MULTILINE | re.IGNORECASE,
)

TEXTURE_TO_MESH_PACKAGE: dict[str, str] = {
    "dion_sv_t": "Dion_SV_S",
    "dion_v_tx": "Dion_V_SX",
}

DION_TEXTURE_PACKAGES = frozenset(TEXTURE_TO_MESH_PACKAGE.keys())

_FORK_STEM_SUFFIXES = ("_2sm", "_2SM")
_ALBEDO_SLOTS = ("_BaseMap", "_MainTex")

_props_direct_conflicts: list[tuple[str, str, Path, Path]] = []


@dataclass(frozen=True)
class AlbedoGuidMismatch:
    mat_path: Path
    package: str
    material_name: str
    mat_guid: str | None
    png_guid: str | None
    png_path: Path | None
    skip_repair: bool = False
    main_tex_guid: str | None = None
    repair_kinds: tuple[str, ...] = field(default_factory=tuple)


@dataclass(frozen=True)
class UnmappedWorldMaterial:
    mat_path: Path
    package: str | None
    material_name: str | None
    reason: str


def clear_runtime_caches() -> None:
    _package_png_index.cache_clear()
    committed_mat_path_index.cache_clear()
    assets_texture_guid_index.cache_clear()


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


def _png_by_stem(by_name: dict[str, Path], stem: str) -> Path | None:
    return by_name.get(f"{stem}.png".lower())


def diffuse_png_for_material(
    package: str,
    material_name: str,
    *,
    record_conflicts: bool = False,
) -> Path | None:
    pkg_dir = TEX_ROOT / package
    if not pkg_dir.is_dir():
        return None
    by_name = _package_png_index(package)

    props_png: Path | None = None
    props = pkg_dir / "Shader" / f"{material_name}.props.txt"
    if props.is_file():
        body = props.read_text(encoding="utf-8", errors="replace")
        ref = DIFFUSE_TEXTURE_RE.search(body)
        if ref:
            stem = ref.group(1).rsplit(".", 1)[-1]
            props_png = _png_by_stem(by_name, stem)
            if props_png is None:
                candidate = pkg_dir / f"{stem}.png"
                if candidate.is_file():
                    props_png = candidate

    direct_png = _png_by_stem(by_name, material_name)

    fork_png: Path | None = None
    for suffix in _FORK_STEM_SUFFIXES:
        if material_name.endswith(suffix):
            stem = material_name[: -len(suffix)]
            fork_png = _png_by_stem(by_name, stem)
            if fork_png is not None:
                break

    if (
        record_conflicts
        and props_png is not None
        and direct_png is not None
        and props_png.resolve() != direct_png.resolve()
    ):
        _props_direct_conflicts.append(
            (package, material_name, props_png, direct_png),
        )

    if props_png is not None:
        return props_png
    if direct_png is not None:
        return direct_png
    return fork_png


def pop_props_direct_conflicts() -> list[tuple[str, str, Path, Path]]:
    out = list(_props_direct_conflicts)
    _props_direct_conflicts.clear()
    return out


def mat_albedo_slot_guids(mat_path: Path) -> dict[str, str | None]:
    """Only slots present in the .mat are returned (some shaders omit _MainTex)."""
    text = mat_path.read_text(encoding="utf-8", errors="replace")
    slots: dict[str, str | None] = {}
    for m in MAT_ALBEDO_SLOT_RE.finditer(text):
        slot = m.group(1)
        file_id = m.group(2)
        guid = m.group(3)
        if file_id == "0" or not guid:
            slots[slot] = None
        else:
            slots[slot] = guid.lower()
    return slots


def mat_base_map_guid(mat_path: Path) -> str | None:
    return mat_albedo_slot_guids(mat_path).get("_BaseMap")


def mat_shader_guid(mat_path: Path) -> str | None:
    text = mat_path.read_text(encoding="utf-8", errors="replace")
    m = SHADER_GUID_RE.search(text)
    return m.group(1).lower() if m else None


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
    out: dict[Path, tuple[str, str]] = {}
    for pkg, name, mat_path in iter_committed_mat_rows():
        if mat_path.is_file():
            out[mat_path.resolve()] = (pkg, name)
    return out


@lru_cache(maxsize=1)
def assets_texture_guid_index() -> frozenset[str]:
    guids: set[str] = set()
    if not ASSETS_ROOT.is_dir():
        return frozenset()
    for meta in ASSETS_ROOT.rglob("*.meta"):
        text = meta.read_text(encoding="utf-8", errors="replace")
        if "TextureImporter" not in text and "textureType:" not in text:
            continue
        m = META_GUID_RE.search(text)
        if m:
            guids.add(m.group(1).lower())
    return frozenset(guids)


def texture_meta_guid_index() -> frozenset[str]:
    """Alias: live texture guids anywhere under l2-unity/Assets."""
    return assets_texture_guid_index()


def static_mesh_fork_mat(texture_package: str, material_name: str) -> Path | None:
    mesh_pkg = TEXTURE_TO_MESH_PACKAGE.get(texture_package)
    if mesh_pkg is None:
        return None
    fork = SM_ROOT / mesh_pkg / "Materials" / f"{material_name}.mat"
    return fork if fork.is_file() else None


def iter_dion_town_world_mats() -> list[Path]:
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
    """One entry per .mat file path; (package, name) comes from the best available mapping."""
    path_to_slot: dict[Path, tuple[str, str]] = {}
    path_index = committed_mat_path_index()

    def set_slot(pkg: str, name: str, mat_path: Path) -> None:
        p = mat_path.resolve()
        if not p.is_file():
            return
        if p not in path_to_slot:
            path_to_slot[p] = (pkg, name)

    for pkg, name, mat_path in iter_committed_mat_rows():
        set_slot(pkg, name, mat_path)

    if TEX_ROOT.is_dir():
        for mat_dir in TEX_ROOT.glob("*/Materials"):
            if not mat_dir.is_dir():
                continue
            package = mat_dir.parent.name
            for mat in mat_dir.glob("*.mat"):
                set_slot(package, mat.stem, mat)

    if SM_ROOT.is_dir():
        for mat_dir in SM_ROOT.glob("*/Materials"):
            if not mat_dir.is_dir():
                continue
            for mat in mat_dir.glob("*.mat"):
                p = mat.resolve()
                if p in path_to_slot:
                    continue
                keyed = path_index.get(p)
                if keyed is not None:
                    set_slot(keyed[0], keyed[1], mat)
                    continue
                mesh_pkg = mat_dir.parent.name
                texture_pkg = next(
                    (t for t, m in TEXTURE_TO_MESH_PACKAGE.items() if m == mesh_pkg),
                    None,
                )
                if texture_pkg is not None:
                    set_slot(texture_pkg, mat.stem, mat)

    return [(pkg, name, path) for path, (pkg, name) in sorted(path_to_slot.items())]


def collect_unmapped_world_materials() -> list[UnmappedWorldMaterial]:
    """Materials we scan but cannot resolve to a diffuse PNG, plus unknown SM copies."""
    mapped_paths = {p for _, _, p in iter_all_world_material_mats()}
    out: list[UnmappedWorldMaterial] = []

    for pkg, name, mat_path in iter_committed_mat_rows():
        if not mat_path.is_file():
            continue
        if mat_path.resolve() not in mapped_paths:
            continue
        if diffuse_png_for_material(pkg, name) is None:
            out.append(
                UnmappedWorldMaterial(mat_path, pkg, name, "committed_slot_no_diffuse_png"),
            )

    for mat_dir in SM_ROOT.glob("*/Materials") if SM_ROOT.is_dir() else []:
        mesh_pkg = mat_dir.parent.name
        for mat in mat_dir.glob("*.mat"):
            p = mat.resolve()
            if p in mapped_paths:
                continue
            out.append(
                UnmappedWorldMaterial(
                    p,
                    None,
                    mat.stem,
                    f"unknown_static_mesh_package:{mesh_pkg}",
                ),
            )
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
            return committed_mat_path_index().get(mat_path.resolve())
        return texture_pkg, stem
    return None


def _slot_needs_repair(have: str | None, want: str) -> bool:
    if have == want:
        return False
    if have is None:
        return True
    if have not in assets_texture_guid_index():
        return True
    return False


def _repair_kinds_for_slots(slots: dict[str, str | None], want: str) -> tuple[str, ...]:
    kinds: list[str] = []
    for slot in slots:
        have = slots.get(slot)
        if have == want:
            continue
        if have is None:
            kinds.append(f"unbound:{slot}")
        elif have not in assets_texture_guid_index():
            kinds.append(f"stale:{slot}")
        else:
            kinds.append(f"live_external:{slot}")
    return tuple(kinds)


def should_skip_repair(slots: dict[str, str | None], want: str) -> bool:
    """Skip when every diverging slot still points at a live texture guid under Assets/."""
    diverges = [have for slot, have in slots.items() if have != want]
    if not diverges:
        return False
    index = assets_texture_guid_index()
    return all(h is not None and h in index and h != want for h in diverges)


def mismatch_for_mat(
    package: str, material_name: str, mat_path: Path
) -> AlbedoGuidMismatch | None:
    png = diffuse_png_for_material(package, material_name, record_conflicts=True)
    if png is None:
        return None
    want = png_guid(png)
    if want is None:
        return None
    slots = mat_albedo_slot_guids(mat_path)
    if not slots:
        return None
    if all(have == want for have in slots.values()):
        return None
    skip = should_skip_repair(slots, want)
    kinds = _repair_kinds_for_slots(slots, want)
    if not skip and not any(_slot_needs_repair(have, want) for have in slots.values()):
        return None
    if skip and all(have == want for have in slots.values()):
        return None
    return AlbedoGuidMismatch(
        mat_path,
        package,
        material_name,
        slots.get("_BaseMap"),
        want,
        png,
        skip_repair=skip,
        main_tex_guid=slots.get("_MainTex"),
        repair_kinds=kinds,
    )


def find_mismatches(mats: list[Path] | None = None) -> list[AlbedoGuidMismatch]:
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
    _props_direct_conflicts.clear()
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