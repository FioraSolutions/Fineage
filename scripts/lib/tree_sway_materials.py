"""Tree sway material expectations from ue2-staticmesh-sway.tsv + ue2-staticmesh-material-slots.tsv.

Motion is actor-level (L2StaticMeshSwaySystem); committed .mat files still carry retail
Frequency as serialized _SwaySpeed for CI and import parity (#2004).
"""
from __future__ import annotations

import re
from collections import defaultdict
from dataclasses import dataclass
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
SWAY_MESH = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/World/ue2-staticmesh-sway.tsv"
SLOTS = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/World/ue2-staticmesh-material-slots.tsv"
TEX_ROOT = REPO / "l2-unity/Assets/Resources/Data/Textures"
COMMITTED = (
    REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/staticmesh-material-committed-mat.tsv"
)

LEAF_SHADER_GUID = "c4d8a2e17b5f4c93a6e0d1f284b7590a"
BARK_SHADER_GUID = "a9c3e7b14f8d42c0b6e15a94d2c78f01"
BARK_SWAY_SPEED = 1.0

SHADER_RE = re.compile(r"m_Shader: \{fileID: -?\d+, guid: ([0-9a-f]{32}), type: 3\}", re.I)
SWAY_SPEED_RE = re.compile(r"^\s*-\s*_SwaySpeed:\s*([\d.]+)\s*$", re.M)


@dataclass(frozen=True)
class MaterialExpectation:
    texture_package: str
    material_name: str
    family: str  # tree_leaf | tree_bark
    sway_speed: float
    mat_path: Path | None


def load_mesh_frequencies(path: Path = SWAY_MESH) -> dict[str, float]:
    out: dict[str, float] = {}
    with path.open(encoding="utf-8") as f:
        header = f.readline().rstrip("\n").split("\t")
        if header != ["mesh", "package", "bSwayObject", "Frequency", "MaxSwayAngle"]:
            raise SystemExit("unexpected sway mesh header: " + "\t".join(header))
        for n, line in enumerate(f, 2):
            cells = line.rstrip("\n").split("\t")
            if len(cells) != 5:
                raise SystemExit(f"{path}:{n} expected 5 columns")
            mesh, _pkg, sway, freq, _angle = cells
            if sway != "1":
                continue
            out[mesh.lower()] = float(freq)
    return out


def load_slot_expectations(
    mesh_freq: dict[str, float] | None = None,
    *,
    require_mat_on_disk: bool = True,
) -> dict[tuple[str, str], MaterialExpectation]:
    if mesh_freq is None:
        mesh_freq = load_mesh_frequencies()
    freq_by_mat: dict[tuple[str, str], set[float]] = defaultdict(set)
    family_by_mat: dict[tuple[str, str], set[str]] = defaultdict(set)
    pkg_display: dict[tuple[str, str], str] = {}
    name_display: dict[tuple[str, str], str] = {}

    header = [
        "mesh",
        "mesh_package",
        "bSwayObject",
        "Frequency",
        "MaxSwayAngle",
        "slot_index",
        "material_class",
        "material_path",
    ]
    with SLOTS.open(encoding="utf-8") as f:
        f.readline()
        for n, line in enumerate(f, 2):
            cells = line.rstrip("\n").split("\t")
            if len(cells) != len(header):
                raise SystemExit(f"{SLOTS}:{n} expected {len(header)} columns")
            row = dict(zip(header, cells, strict=True))
            mesh = row["mesh"].lower()
            if mesh not in mesh_freq:
                continue
            mclass = row["material_class"]
            if mclass not in ("Shader", "Texture"):
                continue
            parts = row["material_path"].split(".")
            if len(parts) < 2:
                raise SystemExit(f"{SLOTS}:{n} bad material_path {row['material_path']!r}")
            tpkg, mname = parts[0], parts[-1]
            key = (tpkg.lower(), mname.lower())
            pkg_display[key] = tpkg
            name_display[key] = mname
            freq_by_mat[key].add(mesh_freq[mesh])
            family_by_mat[key].add("tree_leaf" if mclass == "Shader" else "tree_bark")

    committed = _load_committed_mat_paths()
    out: dict[tuple[str, str], MaterialExpectation] = {}
    for key, families in family_by_mat.items():
        if len(families) != 1:
            raise SystemExit(
                f"material {key[0]}.{key[1]} is both Shader and Texture on sway meshes; cannot pick one family"
            )
        speeds = freq_by_mat[key]
        family = next(iter(families))
        if family == "tree_bark":
            speed = BARK_SWAY_SPEED
        elif len(speeds) == 1:
            speed = next(iter(speeds))
        else:
            # Shared leaf shaders can sit on several sway meshes; actor sway keeps per-mesh
            # Frequency. Serialized _SwaySpeed uses the largest retail value on the slot set.
            speed = max(speeds)
        tpkg, mname = pkg_display[key], name_display[key]
        mat_rel = committed.get(key)
        if mat_rel:
            mat_path = REPO / "l2-unity" / mat_rel.replace("\\", "/")
            if not mat_path.is_file():
                mat_path = _resolve_mat_path(tpkg, mname)
        else:
            mat_path = _resolve_mat_path(tpkg, mname)
        if require_mat_on_disk:
            if _texture_package_dir(tpkg) is None:
                continue
            if not mat_path.is_file():
                continue
        out[key] = MaterialExpectation(tpkg, mname, family, speed, mat_path)
    return out


def _texture_package_dir(texture_package: str) -> Path | None:
    if not TEX_ROOT.is_dir():
        return None
    want = texture_package.lower()
    for child in TEX_ROOT.iterdir():
        if child.is_dir() and child.name.lower() == want:
            return child
    return None


def _resolve_mat_path(texture_package: str, material_name: str) -> Path:
    pkg_dir = _texture_package_dir(texture_package)
    if pkg_dir is None:
        return TEX_ROOT / texture_package / "Materials" / f"{material_name}.mat"
    materials = pkg_dir / "Materials"
    candidates = [material_name]
    if material_name.endswith("_1"):
        candidates.append(material_name[:-2])
    if material_name.endswith("_1_1"):
        candidates.append(material_name[:-2])
    for stem in candidates:
        exact = materials / f"{stem}.mat"
        if exact.is_file():
            return exact
    want = {s.lower() for s in candidates}
    if materials.is_dir():
        for mat in materials.glob("*.mat"):
            if mat.stem.lower() in want:
                return mat
    return materials / f"{material_name}.mat"


def _load_committed_mat_paths() -> dict[tuple[str, str], str]:
    out: dict[tuple[str, str], str] = {}
    if not COMMITTED.is_file():
        return out
    for line in COMMITTED.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        pkg, name, asset = line.split("\t", 2)
        out[(pkg.lower(), name.lower())] = asset.strip()
    return out


def texture_packages_with_sway_materials(
    expectations: dict[tuple[str, str], MaterialExpectation] | None = None,
) -> set[str]:
    if expectations is None:
        expectations = load_slot_expectations()
    return {e.texture_package.lower() for e in expectations.values()}


def shader_guid_for_family(family: str) -> str:
    if family == "tree_leaf":
        return LEAF_SHADER_GUID
    if family == "tree_bark":
        return BARK_SHADER_GUID
    raise ValueError(family)


def read_mat_shader_guid(mat_path: Path) -> str | None:
    text = mat_path.read_text(encoding="utf-8", errors="replace")
    m = SHADER_RE.search(text)
    return m.group(1).lower() if m else None


def read_mat_sway_speed(mat_path: Path) -> float | None:
    text = mat_path.read_text(encoding="utf-8", errors="replace")
    m = SWAY_SPEED_RE.search(text)
    return float(m.group(1)) if m else None