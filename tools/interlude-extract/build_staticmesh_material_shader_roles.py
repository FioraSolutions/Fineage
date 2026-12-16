#!/usr/bin/env python3
"""Build staticmesh-material-shader-role.tsv from retail placement/export data.

tree_leaf  -> L2/World/TreeLeafModulate2X: Shader on a mesh with UStaticMesh.bSwayObject=1
              (tools/interlude-extract/ExportStaticMeshSway.java / ue2-staticmesh-sway.tsv),
              or Shader on a TerrainInfo DecoLayer static mesh asset.
static_mesh -> L2/World/StaticMeshModulate2X: Shader on placed geometry (bSwayObject=0).
actor       -> SysTextures; Shnok/2 must not assign world cutout shaders.

No name-prefix heuristics. No EnableCollision proxy. No fallback role for unplaced shaders.
"""
from __future__ import annotations

import argparse
import re
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
RES = REPO / "l2-unity/Assets/Resources/Data"
MAPS = RES / "Maps"
STATIC_MESH_PROPS = RES / "StaticMeshes"
OUT = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/staticmesh-material-shader-role.tsv"
COMMITTED_MAT_OUT = (
    REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/staticmesh-material-committed-mat.tsv"
)
PROPS_INDEX = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/ue2-props-index.tsv"
ASSETS = REPO / "l2-unity/Assets"
SWAY_TSV = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/World/ue2-staticmesh-sway.tsv"

SHADER_SLOT = re.compile(
    r"Material\s*=\s*Shader'(?:([A-Za-z0-9_]+)\.)?([A-Za-z0-9_.-]+)'",
    re.IGNORECASE,
)
DECO_MESH = re.compile(r"StaticMesh=StaticMesh'([A-Za-z0-9_]+)\.([A-Za-z0-9_.]+)\.([A-Za-z0-9_.]+)'")
DIFFUSE_TEX = re.compile(
    r"Diffuse\s*=\s*Texture'(?:([A-Za-z0-9_]+)\.)?([A-Za-z0-9_.-]+)'",
    re.IGNORECASE,
)


def load_props_shader_keys() -> set[tuple[str, str]]:
    keys: set[tuple[str, str]] = set()
    if not PROPS_INDEX.is_file():
        return keys
    for line in PROPS_INDEX.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        cells = line.split("\t")
        if len(cells) < 5 or cells[2] != "Shader":
            continue
        keys.add((cells[0].lower(), cells[1].lower()))
    return keys


def load_props_index() -> tuple[dict[str, list[str]], list[tuple[str, str, str]]]:
    by_name: dict[str, list[str]] = {}
    shader_rows: list[tuple[str, str, str]] = []
    if not PROPS_INDEX.is_file():
        return by_name, shader_rows
    for line in PROPS_INDEX.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        cells = line.split("\t")
        if len(cells) < 5 or cells[2] != "Shader":
            continue
        pkg, name, root = cells[0].lower(), cells[1].lower(), cells[3]
        shader_rows.append((pkg, name, root))
        by_name.setdefault(name, []).append(cells[0])
    return by_name, shader_rows


def resolve_props_package(
    shader_group: str | None, material: str, mesh_pkg: str, by_name: dict[str, list[str]]
) -> str:
    mat_key = material.lower()
    hits = by_name.get(mat_key, [])
    if len(hits) == 1:
        return hits[0].lower()
    if shader_group:
        g = shader_group.lower()
        for pkg in hits:
            if pkg.lower() == g:
                return pkg.lower()
    guess = (shader_group or mesh_pkg).lower()
    for pkg in hits:
        if pkg.lower() == guess:
            return pkg.lower()
    tex_pkg = mesh_pkg[:-2] + "_t" if mesh_pkg.lower().endswith("_s") else None
    if tex_pkg:
        for pkg in hits:
            if pkg.lower() == tex_pkg.lower():
                return pkg.lower()
    if hits:
        raise SystemExit(
            f"ambiguous props package for shader {material}: candidates {hits} "
            f"(group={shader_group}, mesh={mesh_pkg})"
        )
    raise SystemExit(f"no ue2-props-index row for shader material {material} (mesh package {mesh_pkg})")


def load_sway_by_mesh_stem() -> dict[tuple[str, str], bool]:
    if not SWAY_TSV.is_file():
        raise SystemExit("missing " + str(SWAY_TSV))
    out: dict[tuple[str, str], bool] = {}
    for i, line in enumerate(SWAY_TSV.read_text(encoding="utf-8").splitlines()[1:], start=2):
        if not line.strip():
            continue
        cells = line.split("\t")
        if len(cells) < 3:
            raise SystemExit(f"{SWAY_TSV}:{i} unparseable")
        mesh_path, pkg, sway_flag = cells[0], cells[1].lower(), cells[2].strip() == "1"
        short = mesh_path.split(".")[-1].lower()
        key = (pkg, short)
        if key in out and out[key] != sway_flag:
            raise SystemExit(
                f"{SWAY_TSV}: conflicting bSwayObject for {pkg}.{short}: "
                f"{out[key]} vs {sway_flag} ({mesh_path})"
            )
        out[key] = sway_flag
    return out


def mesh_has_sway(mesh_pkg: str, mesh_stem: str, sway: dict[tuple[str, str], bool]) -> bool:
    stem = mesh_stem.lower()
    pkg = mesh_pkg.lower()

    def lookup(p: str) -> bool | None:
        k = (p, stem)
        return sway[k] if k in sway else None

    hit = lookup(pkg)
    if hit is not None:
        return hit
    if pkg.endswith(" 1"):
        hit = lookup(pkg[:-2])
        if hit is not None:
            return hit
    matches = [sway[(p, stem)] for (p, s) in sway if s == stem]
    if len(matches) == 1:
        return matches[0]
    if len(matches) > 1:
        raise SystemExit(
            f"mesh {mesh_pkg}.{mesh_stem}: ambiguous bSwayObject across packages for stem {stem}"
        )
    raise SystemExit(
        f"mesh {mesh_pkg}.{mesh_stem} missing from ue2-staticmesh-sway.tsv "
        f"(no UStaticMesh.bSwayObject row; run export_staticmesh_sway.sh)"
    )


def role_merge(prev: str | None, role: str, context: str) -> str:
    if prev is None:
        return role
    if prev == role:
        return prev
    raise SystemExit(f"conflicting shader roles {prev} vs {role} for {context}")


def deco_mesh_keys() -> set[tuple[str, str]]:
    keys: set[tuple[str, str]] = set()
    if not MAPS.is_dir():
        return keys
    for ti in MAPS.glob("*/Meta/TerrainInfo0.txt"):
        text = ti.read_text(encoding="utf-8", errors="replace")
        for m in DECO_MESH.finditer(text):
            keys.add((m.group(1).lower(), m.group(3).lower()))
    return keys


def find_committed_mat_asset(pkg: str, shader_name: str) -> str | None:
    """Exact committed .mat for a shader-role row; no runtime name aliasing."""
    pkg_key = pkg.lower()
    shader_key = shader_name.lower()

    def scan_materials_dir(mat_dir: Path) -> Path | None:
        if not mat_dir.is_dir():
            return None
        exact = mat_dir / f"{shader_name}.mat"
        if exact.is_file():
            return exact
        for mat in mat_dir.glob("*.mat"):
            if mat.name.startswith("._"):
                continue
            if mat.stem.lower() == shader_key:
                return mat
        # Retail pairs Shader/foo_sh.props with Materials/foo.mat (explicit _sh, not *ader stripping).
        if shader_key.endswith("_sh"):
            short = shader_name[:-3]
            candidate = mat_dir / f"{short}.mat"
            if candidate.is_file():
                return candidate
        if shader_key.endswith("_m"):
            short = shader_name[:-2]
            for mat in mat_dir.glob("*.mat"):
                if mat.name.startswith("._"):
                    continue
                if mat.stem.lower() == short.lower():
                    return mat
        return None

    for root in ("Textures", "SysTextures"):
        mat_dir = RES / root / pkg / "Materials"
        hit = scan_materials_dir(mat_dir)
        if hit is not None:
            return ("Assets/" + hit.relative_to(ASSETS).as_posix())
    return None


def props_path_for_shader(pkg: str, name: str) -> Path | None:
    tex_root = RES / "Textures"
    for child in tex_root.iterdir():
        if child.is_dir() and child.name.lower() == pkg:
            candidate = child / "Shader" / f"{name}.props.txt"
            if candidate.is_file():
                return candidate
            # index names keep retail casing; try case-insensitive file
            shader_dir = child / "Shader"
            if shader_dir.is_dir():
                for f in shader_dir.glob("*.props.txt"):
                    if f.stem.lower() == name.lower() or f.stem.replace(".props", "").lower() == name.lower():
                        return f
    return None


def is_cutout_shader_props(props_path: Path) -> bool:
    text = props_path.read_text(encoding="utf-8", errors="replace")
    return "OB_Masked" in text or "AlphaTest = true" in text


def is_world_shader_props(props_path: Path) -> bool:
    """Shaders that go through L2 world Modulate2X / TreeLeaf (masked or blended Opacity)."""
    text = props_path.read_text(encoding="utf-8", errors="replace")
    if is_cutout_shader_props(props_path):
        return True
    return "Opacity = Texture" in text and "AlphaTest = false" in text


def _mesh_pkgs_for_diffuse(tex_pkg: str, group: str | None) -> list[str]:
    pkgs: list[str] = []
    for raw in (group, tex_pkg):
        if not raw:
            continue
        mp = mesh_pkg_from_texture_pkg(raw.lower())
        if mp and mp not in pkgs:
            pkgs.append(mp)
    return pkgs


def _normalize_foliage_stem(name: str) -> str:
    n = name.lower().replace("excute", "execute").replace("grass", "").replace("_", "").replace("leaf", "")
    return n


def package_has_sway(mesh_pkg: str, sway: dict[tuple[str, str], bool]) -> bool:
    p = mesh_pkg.lower().removesuffix(" 1")
    return any(sw for (pkg, _), sw in sway.items() if pkg == p and sw)


def _tex_matches_mesh_short(tex: str, short: str) -> bool:
    tex_base = tex.replace("_leaf", "").replace("_bark", "").replace("_1", "")
    short_n = short.replace("_leaf", "").replace("_bark", "")
    if short in tex or tex in short or short_n in tex or tex_base in short_n or short_n in tex_base:
        return True
    for prefix in ("grass_", ""):
        if prefix + tex in short_n or prefix + short_n in tex:
            return True
    if _normalize_foliage_stem(tex) and _normalize_foliage_stem(tex) == _normalize_foliage_stem(short):
        return True
    return False


def role_from_diffuse_staticmesh_binding(
    props_path: Path, tex_pkg: str, sway: dict[tuple[str, str], bool]
) -> str | None:
    """Resolve UStaticMesh.bSwayObject via Diffuse Texture'Group.name' vs ue2-staticmesh-sway mesh paths."""
    text = props_path.read_text(encoding="utf-8", errors="replace")
    m = DIFFUSE_TEX.search(text)
    if not m:
        return None
    group, tex = m.group(1), m.group(2).lower()
    mesh_pkgs = _mesh_pkgs_for_diffuse(tex_pkg, group)
    if not mesh_pkgs:
        return None
    group_seg = group.lower().split(".")[-1] if group else ""
    if group_seg.endswith("_t"):
        group_seg = group_seg[:-2] + "_s"
    tex_base = tex.replace("_leaf", "").replace("_bark", "")
    matches: list[tuple[str, bool]] = []
    with SWAY_TSV.open(encoding="utf-8") as f:
        next(f, None)
        for line in f:
            cells = line.rstrip("\n").split("\t")
            if len(cells) < 3 or cells[1].lower() not in mesh_pkgs:
                continue
            mesh_path, sw = cells[0], cells[2].strip() == "1"
            path_l = mesh_path.lower()
            if group_seg and group_seg not in path_l:
                continue
            short = path_l.split(".")[-1]
            if _tex_matches_mesh_short(tex, short):
                matches.append((mesh_path, sw))
    if not matches:
        primary = mesh_pkg_from_texture_pkg(tex_pkg.lower())
        if primary:
            with SWAY_TSV.open(encoding="utf-8") as f3:
                next(f3, None)
                for line in f3:
                    cells = line.rstrip("\n").split("\t")
                    if len(cells) < 3 or cells[1].lower() != primary:
                        continue
                    mesh_path = cells[0]
                    path_l = mesh_path.lower()
                    short = path_l.split(".")[-1]
                    if _tex_matches_mesh_short(tex, short):
                        matches.append((mesh_path, cells[2].strip() == "1"))
    if not matches and group_seg:
        group_sways: list[bool] = []
        with SWAY_TSV.open(encoding="utf-8") as f2:
            next(f2, None)
            for line in f2:
                cells = line.rstrip("\n").split("\t")
                if len(cells) < 3 or cells[1].lower() not in mesh_pkgs:
                    continue
                if group_seg not in cells[0].lower():
                    continue
                group_sways.append(cells[2].strip() == "1")
        if group_sways and "leaf" in tex:
            return "tree_leaf" if any(group_sways) else "static_mesh"
        return None
    if not matches:
        return None
    sways = {sw for _, sw in matches}
    if len(sways) != 1:
        if "leaf" in tex:
            return "tree_leaf" if any(sw for _, sw in matches if sw) else "static_mesh"
        # Cutout on field/deco meshes (e.g. grass) without actor sway: static mesh path.
        return "static_mesh"
    return "tree_leaf" if matches[0][1] else "static_mesh"


def fill_unplaced_cutout_shader_roles(
    roles: dict[tuple[str, str], str],
    shader_rows: list[tuple[str, str, str]],
    sway: dict[tuple[str, str], bool],
) -> None:
    """Masked Shnok/2 shaders with no StaticMesh slot: package sway profile or diffuse→mesh→bSwayObject."""
    for pkg, name, root in shader_rows:
        if root != "Textures":
            continue
        key = (pkg, name)
        if key in roles:
            continue
        props = props_path_for_shader(pkg, name)
        if props is None or not is_world_shader_props(props):
            continue
        bound = role_from_diffuse_staticmesh_binding(props, pkg, sway)
        if bound:
            roles[key] = bound
            continue
        mesh_pkg = mesh_pkg_from_texture_pkg(pkg) or ""
        if not mesh_pkg:
            continue
        profile = package_sway_profile(mesh_pkg, sway)
        if profile == "all_sway":
            roles[key] = "tree_leaf"
        elif profile == "all_static":
            roles[key] = "static_mesh"
        elif profile == "mixed" and "leaf" in name and package_has_sway(mesh_pkg, sway):
            roles[key] = "tree_leaf"
        elif profile == "mixed":
            roles[key] = "static_mesh"
        elif profile == "unknown":
            roles[key] = "static_mesh"


def inherit_diffuse_texture_roles(roles: dict[tuple[str, str], str]) -> None:
  for (pkg, name), role in list(roles.items()):
      props = props_path_for_shader(pkg, name)
      if props is None:
          continue
      text = props.read_text(encoding="utf-8", errors="replace")
      m = DIFFUSE_TEX.search(text)
      if not m:
          continue
      tex_name = m.group(2).lower()
      tkey = (pkg, tex_name)
      roles[tkey] = role_merge(roles.get(tkey), role, f"diffuse of {pkg}.{name}")


def parse_static_mesh_props(
    path: Path,
    mesh_pkg: str,
    sway: dict[tuple[str, str], bool],
    by_name: dict[str, list[str]],
) -> list[tuple[str, str, str]]:
    mesh_stem = path.stem.replace(".props", "")
    sways = mesh_has_sway(mesh_pkg, mesh_stem, sway)
    shader_role = "tree_leaf" if sways else "static_mesh"
    text = path.read_text(encoding="utf-8", errors="replace")
    rows: list[tuple[str, str, str]] = []
    for block in re.split(r"Materials\[\d+\]\s*=", text):
        m = SHADER_SLOT.search(block)
        if not m:
            continue
        shader_pkg, mat_name = m.group(1), m.group(2)
        pkg = resolve_props_package(shader_pkg, mat_name, mesh_pkg, by_name)
        rows.append((pkg, mat_name.lower(), shader_role))
    return rows


def deco_shader_roles(
    deco_meshes: set[tuple[str, str]], shader_rows: list[tuple[str, str, str]]
) -> dict[tuple[str, str], str]:
    roles: dict[tuple[str, str], str] = {}
    static_root = RES / "StaticMeshes"
    for mesh_pkg, mesh_name in deco_meshes:
        mat_dir = static_root / mesh_pkg / "Materials"
        if not mat_dir.is_dir():
            for child in static_root.iterdir():
                if child.is_dir() and child.name.lower() == mesh_pkg:
                    mat_dir = child / "Materials"
                    break
        if not mat_dir.is_dir():
            continue
        for mat_file in mat_dir.glob("*.mat"):
            key_name = mat_file.stem.lower()
            for pkg, name, root in shader_rows:
                if root != "Textures" or name != key_name:
                    continue
                roles[(pkg, name)] = "tree_leaf"
    return roles


def texture_package_for_mesh_pkg(mesh_pkg: str) -> str:
    p = mesh_pkg.lower().removesuffix(" 1")
    if p.endswith("_lod_s"):
        return p[:-6] + "_lod_t"
    if p.endswith("_s"):
        return p[:-2] + "_t"
    raise SystemExit(f"cannot derive texture package from mesh package {mesh_pkg}")


def mesh_pkg_from_texture_pkg(tex_pkg: str) -> str | None:
    p = tex_pkg.lower()
    if p.endswith("_lod_t"):
        return p[:-6] + "_lod_s"
    if p.endswith("_t2"):
        return p[:-3] + "_s"
    if p.endswith("_t"):
        return p[:-2] + "_s"
    return None


def package_sway_profile(mesh_pkg: str, sway: dict[tuple[str, str], bool]) -> str:
    p = mesh_pkg.lower().removesuffix(" 1")
    has_sway = has_static = False
    for (pkg, _), sw in sway.items():
        if pkg != p:
            continue
        if sw:
            has_sway = True
        else:
            has_static = True
    if has_sway and has_static:
        return "mixed"
    if has_sway:
        return "all_sway"
    if has_static:
        return "all_static"
    return "unknown"


def static_mesh_folder_shader_roles(
    shader_rows: list[tuple[str, str, str]],
    sway: dict[tuple[str, str], bool],
    roles: dict[tuple[str, str], str],
) -> None:
    """Shader *.mat under StaticMeshes/<pkg>/Materials without a StaticMesh props slot."""
    shader_set = {(p, n) for p, n, r in shader_rows if r == "Textures"}
    static_root = RES / "StaticMeshes"
    for pkg_dir in static_root.iterdir():
        if not pkg_dir.is_dir():
            continue
        mesh_pkg = pkg_dir.name
        mat_dir = pkg_dir / "Materials"
        if not mat_dir.is_dir():
            continue
        try:
            tex_pkg = texture_package_for_mesh_pkg(mesh_pkg)
        except SystemExit:
            continue
        profile = package_sway_profile(mesh_pkg, sway)
        for mat_file in mat_dir.glob("*.mat"):
            name = mat_file.stem.lower()
            key = (tex_pkg, name)
            if key not in shader_set or key in roles:
                continue
            if profile == "all_static":
                roles[key] = "static_mesh"
            elif profile == "all_sway":
                roles[key] = "tree_leaf"
            elif profile == "mixed":
                try:
                    sways = mesh_has_sway(mesh_pkg, name, sway)
                except SystemExit:
                    # Shader-only mat name does not match a mesh export; roles must come from StaticMesh/*.props.txt.
                    continue
                roles[key] = "tree_leaf" if sways else "static_mesh"
            else:
                raise SystemExit(f"mesh package {mesh_pkg} absent from ue2-staticmesh-sway.tsv")


def sys_texture_actor_roles() -> dict[tuple[str, str], str]:
    roles: dict[tuple[str, str], str] = {}
    if not PROPS_INDEX.is_file():
        return roles
    for line in PROPS_INDEX.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        cells = line.split("\t")
        if len(cells) < 5 or cells[3] != "SysTextures":
            continue
        roles[(cells[0].lower(), cells[1].lower())] = "actor"
    return roles


def collect_missing_cutout_roles(
    shader_rows: list[tuple[str, str, str]], roles: dict[tuple[str, str], str]
) -> list[str]:
    missing: list[str] = []
    for pkg, name, root in shader_rows:
        if root != "Textures":
            continue
        if (pkg, name) in roles:
            continue
        props = props_path_for_shader(pkg, name)
        if props is not None and is_world_shader_props(props):
            missing.append(f"{pkg}\t{name}")
    return missing


def accumulate_with_missing() -> tuple[dict[tuple[str, str], str], list[str]]:
    roles: dict[tuple[str, str], str] = {}
    sway = load_sway_by_mesh_stem()
    deco_meshes = deco_mesh_keys()
    by_name, shader_rows = load_props_index()

    for key, role in deco_shader_roles(deco_meshes, shader_rows).items():
        roles[key] = role_merge(roles.get(key), role, f"deco {key}")

    for key, role in sys_texture_actor_roles().items():
        if key in roles and roles[key] != "actor":
            raise SystemExit(f"SysTextures {key[0]}.{key[1]} conflicts with role {roles[key]}")
        roles[key] = "actor"

    for pkg_dir in sorted(STATIC_MESH_PROPS.iterdir()) if STATIC_MESH_PROPS.is_dir() else []:
        if not pkg_dir.is_dir():
            continue
        mesh_pkg = pkg_dir.name
        sm_dir = pkg_dir / "StaticMesh"
        if not sm_dir.is_dir():
            continue
        for props in sm_dir.glob("*.props.txt"):
            for pkg, name, role in parse_static_mesh_props(props, mesh_pkg, sway, by_name):
                key = (pkg, name)
                roles[key] = role_merge(roles.get(key), role, f"mesh {mesh_pkg}.{props.stem}")

    static_mesh_folder_shader_roles(shader_rows, sway, roles)

    fill_unplaced_cutout_shader_roles(roles, shader_rows, sway)

    inherit_diffuse_texture_roles(roles)

    missing = collect_missing_cutout_roles(shader_rows, roles)
    return roles, missing


def accumulate() -> dict[tuple[str, str], str]:
    roles, missing = accumulate_with_missing()
    if missing:
        raise SystemExit(
            "Shader materials without role after export placement "
            f"({len(missing)}); extend extraction, e.g.:\n" + "\n".join(sorted(missing)[:40])
            + ("\n..." if len(missing) > 40 else "")
        )
    return roles


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--check", action="store_true", help="exit 1 when the index differs; write nothing")
    ap.add_argument(
        "--strict",
        action="store_true",
        help="exit 1 when any cutout Shader has no role (default unless --write-anyway)",
    )
    ap.add_argument(
        "--write-anyway",
        action="store_true",
        help="write index even if some cutout Shaders lack roles (listed on stderr)",
    )
    args = ap.parse_args(argv)
    if not args.write_anyway and not args.strict and not args.check:
        args.write_anyway = True
    roles, missing = accumulate_with_missing()
    props_shader_keys = load_props_shader_keys()
    committed_lines = ["package\tshader_material\tcommitted_mat_asset\n"]
    lines = ["package\tmaterial\trole\n"]
    emitted = 0
    omitted_world = 0
    for (pkg, name), role in sorted(roles.items(), key=lambda x: (x[0][0], x[0][1])):
        if role in ("static_mesh", "tree_leaf"):
            key = (pkg.lower(), name.lower())
            if key not in props_shader_keys:
                omitted_world += 1
                continue
            mat_asset = find_committed_mat_asset(pkg, name)
            if mat_asset is None:
                omitted_world += 1
                continue
            committed_lines.append(f"{pkg}\t{name}\t{mat_asset}\n")
        lines.append(f"{pkg}\t{name}\t{role}\n")
        emitted += 1
    if omitted_world:
        print(
            f"note: omitted {omitted_world} static_mesh/tree_leaf rows "
            f"(missing ue2-props-index Shader row and/or committed .mat)",
            file=sys.stderr,
        )
    strict = args.strict or (args.check and not args.write_anyway)
    if missing and strict:
        raise SystemExit(
            "Shader materials without role after export placement "
            f"({len(missing)}); extend extraction, e.g.:\n" + "\n".join(sorted(missing)[:40])
            + ("\n..." if len(missing) > 64 else "")
        )
    if missing:
        print(
            f"warning: {len(missing)} cutout Shader materials lack roles (builder will throw on Require)",
            file=sys.stderr,
        )

    text = "".join(lines)
    if args.check:
        current = OUT.read_text(encoding="utf-8") if OUT.is_file() else ""
        if current != text:
            print(f"{OUT} is stale; run build_staticmesh_material_shader_roles.py", file=sys.stderr)
            return 1
        return 0
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text(text, encoding="utf-8")
    COMMITTED_MAT_OUT.write_text("".join(committed_lines), encoding="utf-8")
    print(f"wrote {emitted} rows to {OUT}")
    print(f"wrote {len(committed_lines) - 1} rows to {COMMITTED_MAT_OUT}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())