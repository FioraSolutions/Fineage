"""Helpers for audit_world_tiles material_texture gaps (Texture- and Shader-class slots)."""
from __future__ import annotations

import re
import subprocess
from pathlib import Path

_MATERIAL_TEXTURE_LINE = re.compile(
    r"^material_texture\t[^\t]+\t[^:]+:slot\d+:(Texture):([^\s]+)$"
)
_MATERIAL_SLOT_LINE = re.compile(
    r"^material_texture\t[^\t]+\t[^:]+:slot\d+:(\w+):([^\s]+)$"
)
_SHADER_CLASSES = frozenset({"Shader", "FinalBlend", "Combiner", "Modifier", "ColorModifier"})
_TEXTURE_EXTS = (".png", ".tga", ".bmp", ".jpg")

REPO = Path(__file__).resolve().parents[2]
COMMITTED_TSV = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/staticmesh-material-committed-mat.tsv"
PROPS_INDEX = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/ue2-props-index.tsv"
TEXTURE_INDEX = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/ue2-texture-index.tsv"


def _load_committed_mats() -> dict[tuple[str, str], str]:
    out: dict[tuple[str, str], str] = {}
    if not COMMITTED_TSV.is_file():
        return out
    for line in COMMITTED_TSV.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip() or line.startswith("#"):
            continue
        cells = line.split("\t")
        if len(cells) < 3:
            continue
        pkg, name, asset = cells[0], cells[1], cells[2]
        out[(pkg.lower(), name.lower())] = asset.strip().replace("\\", "/")
    return out


def _load_props_paths() -> dict[tuple[str, str], str]:
    out: dict[tuple[str, str], str] = {}
    if not PROPS_INDEX.is_file():
        return out
    for line in PROPS_INDEX.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        cells = line.split("\t")
        if len(cells) < 6:
            continue
        package, name, _kind, _group, _root, resource_path = cells[:6]
        out[(package.lower(), name.lower())] = resource_path
    return out


def _load_texture_paths() -> dict[tuple[str, str], str]:
    out: dict[tuple[str, str], str] = {}
    if not TEXTURE_INDEX.is_file():
        return out
    for line in TEXTURE_INDEX.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip() or line.startswith("#"):
            continue
        cells = line.split("\t")
        if len(cells) < 3:
            continue
        name, package, resource_path = cells[0], cells[1], cells[2]
        out[(package.lower(), name.lower())] = resource_path.strip()
    return out


def _git_tracked_resources() -> set[str]:
    proc = subprocess.run(
        ["git", "ls-files", "l2-unity/Assets/Resources"],
        cwd=REPO,
        text=True,
        capture_output=True,
    )
    if proc.returncode != 0:
        return set()
    return set(line for line in proc.stdout.splitlines() if line)


def _shader_resolved(
    pkg: str,
    short: str,
    *,
    committed: dict[tuple[str, str], str],
    props_paths: dict[tuple[str, str], str],
    tracked: set[str],
) -> bool:
    key = (pkg.lower(), short.lower())
    rel = committed.get(key)
    if rel and f"l2-unity/{rel}.mat" in tracked:
        return True
    res_path = props_paths.get(key)
    if not res_path:
        return False
    rel = res_path if res_path.endswith(".txt") else f"{res_path}.txt"
    return f"l2-unity/Assets/Resources/{rel}" in tracked


def parse_ue_texture_reference(ue_ref: str) -> tuple[str, str] | None:
    """Return (package, texture_stem) for ``Pkg.Name`` or grouped ``Pkg.grp.name`` refs."""
    if "." not in ue_ref:
        return None
    segments = ue_ref.split(".")
    return segments[0], segments[-1]


def texture_stems_from_baseline(
    baseline_text: str,
    *,
    package: str | None = None,
) -> dict[str, set[str]]:
    """package_lower -> set of texture short names referenced as Texture-class mesh slots."""
    want_pkg = package.lower() if package else None
    out: dict[str, set[str]] = {}
    for raw in baseline_text.splitlines():
        m = _MATERIAL_TEXTURE_LINE.match(raw.strip())
        if not m:
            continue
        parsed = parse_ue_texture_reference(m.group(2))
        if parsed is None:
            continue
        pkg, stem = parsed
        pkg_l = pkg.lower()
        if want_pkg is not None and pkg_l != want_pkg:
            continue
        out.setdefault(pkg_l, set()).add(stem)
    return out


def shader_stems_from_baseline(
    baseline_text: str,
    *,
    package: str | None = None,
) -> dict[str, set[str]]:
    """package_lower -> shader short names for Shader-class baseline rows still unresolved."""
    committed = _load_committed_mats()
    props_paths = _load_props_paths()
    tracked = _git_tracked_resources()
    want_pkg = package.lower() if package else None
    out: dict[str, set[str]] = {}
    for raw in baseline_text.splitlines():
        if raw.startswith("#") or not raw.strip():
            continue
        m = _MATERIAL_SLOT_LINE.match(raw.strip())
        if not m:
            continue
        mat_class, ue_ref = m.group(1), m.group(2)
        if mat_class not in _SHADER_CLASSES or "." not in ue_ref:
            continue
        pkg, stem = ue_ref.rsplit(".", 1)
        pkg_l = pkg.lower()
        if want_pkg is not None and pkg_l != want_pkg:
            continue
        if _shader_resolved(pkg, stem, committed=committed, props_paths=props_paths, tracked=tracked):
            continue
        out.setdefault(pkg_l, set()).add(stem)
    return out


def missing_shader_props(
    stems_by_package: dict[str, set[str]],
    *,
    textures_root: Path,
) -> dict[str, set[str]]:
    """Stems still without committed Shader *.props.txt under Data/Textures/<pkg>/."""
    missing: dict[str, set[str]] = {}
    pkg_dirs: dict[str, Path] = {}
    if textures_root.is_dir():
        pkg_dirs = {child.name.lower(): child for child in textures_root.iterdir() if child.is_dir()}
    for pkg_l, stems in stems_by_package.items():
        pkg_dir = pkg_dirs.get(pkg_l)
        absent: set[str] = set()
        for stem in stems:
            if pkg_dir is None:
                absent.add(stem)
                continue
            have = False
            shader_dir = pkg_dir / "Shader"
            if shader_dir.is_dir():
                for path in shader_dir.rglob(f"{stem}.props.txt"):
                    if path.is_file():
                        have = True
                        break
            if not have:
                absent.add(stem)
        if absent:
            missing[pkg_l] = absent
    return missing


def missing_texture_pngs(
    stems_by_package: dict[str, set[str]],
    *,
    textures_root: Path,
) -> dict[str, set[str]]:
    """Stems still absent as <textures_root>/<pkgDir>/<stem>.png (case-insensitive pkg dir)."""
    missing: dict[str, set[str]] = {}
    pkg_dirs: dict[str, Path] = {}
    if textures_root.is_dir():
        pkg_dirs = {child.name.lower(): child for child in textures_root.iterdir() if child.is_dir()}
    for pkg_l, stems in stems_by_package.items():
        pkg_dir = pkg_dirs.get(pkg_l)
        if pkg_dir is None:
            missing[pkg_l] = set(stems)
            continue
        absent = {s for s in stems if not (pkg_dir / f"{s}.png").is_file()}
        if absent:
            missing[pkg_l] = absent
    return missing