#!/usr/bin/env python3
"""Build staticmesh-material-shader-role.tsv from retail placement/export data.

tree_leaf  -> L2/World/TreeLeafModulate2X: Shader on a mesh with UStaticMesh.bSwayObject=1
              (tools/interlude-extract/ExportStaticMeshSway.java / ue2-staticmesh-sway.tsv),
              or Shader on a TerrainInfo DecoLayer static mesh asset.
static_mesh -> L2/World/StaticMeshModulate2X: Shader on placed geometry (bSwayObject=0).
actor       -> SysTextures; Shnok/2 must not assign world cutout shaders.

Roles come only from StaticMesh Material slots (Shader'…') plus DecoLayer meshes and SysTextures.
Committed .mat paths match the material builder stem from ue2-props-index (no _sh/_m aliasing).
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

SHADER_SLOT = re.compile(r"Material\s*=\s*Shader'([^']+)'", re.IGNORECASE)
DECO_MESH = re.compile(r"StaticMesh=StaticMesh'([A-Za-z0-9_]+)\.([A-Za-z0-9_.]+)\.([A-Za-z0-9_.]+)'")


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


def load_props_index() -> tuple[dict[str, list[str]], list[tuple[str, str, str]], dict[tuple[str, str], str]]:
    by_name: dict[str, list[str]] = {}
    shader_rows: list[tuple[str, str, str]] = []
    canonical_name: dict[tuple[str, str], str] = {}
    if not PROPS_INDEX.is_file():
        return by_name, shader_rows, canonical_name
    for line in PROPS_INDEX.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        cells = line.split("\t")
        if len(cells) < 5 or cells[2] != "Shader":
            continue
        pkg, name, root = cells[0], cells[1], cells[3]
        pkg_l, name_l = pkg.lower(), name.lower()
        shader_rows.append((pkg_l, name_l, root))
        canonical_name[(pkg_l, name_l)] = name
        by_name.setdefault(name_l, [])
        if pkg not in by_name[name_l]:
            by_name[name_l].append(pkg)
    return by_name, shader_rows, canonical_name


def resolve_props_package_from_shader_ref(
    inner: str,
    context: str,
    by_name: dict[str, list[str]],
    props_keys: set[tuple[str, str]],
    mesh_pkg: str | None = None,
) -> tuple[str, str]:
    inner = inner.strip()
    parts = inner.split(".")
    name_l = parts[-1].lower()
    hits = by_name.get(name_l, [])
    if not hits:
        raise SystemExit(f"no ue2-props-index Shader row for Shader'{inner}' ({context})")
    if len(parts) >= 2:
        first_l = parts[0].lower()
        for pkg in hits:
            if pkg.lower() == first_l:
                return pkg.lower(), name_l
        if len(hits) == 1:
            pkg = hits[0].lower()
            if (pkg, name_l) in props_keys:
                return pkg, name_l
    if len(hits) == 1:
        pkg = hits[0].lower()
        if (pkg, name_l) not in props_keys:
            raise SystemExit(f"ue2-props-index missing Shader row {(pkg, name_l)} for Shader'{inner}' ({context})")
        return pkg, name_l
    if mesh_pkg:
        try:
            prefer = texture_package_for_mesh_pkg(mesh_pkg)
        except SystemExit:
            prefer = None
        if prefer:
            for pkg in hits:
                if pkg.lower() == prefer.lower():
                    return pkg.lower(), name_l
    raise SystemExit(f"ambiguous Shader'{inner}' ({context}): texture packages {hits}")


def load_sway_by_export_path() -> dict[str, bool]:
    if not SWAY_TSV.is_file():
        raise SystemExit("missing " + str(SWAY_TSV))
    out: dict[str, bool] = {}
    for i, line in enumerate(SWAY_TSV.read_text(encoding="utf-8").splitlines()[1:], start=2):
        if not line.strip():
            continue
        cells = line.split("\t")
        if len(cells) < 3:
            raise SystemExit(f"{SWAY_TSV}:{i} unparseable")
        mesh_path, pkg, sway_flag = cells[0], cells[1].lower(), cells[2].strip() == "1"
        key = mesh_path.lower()
        if key in out and out[key] != sway_flag:
            raise SystemExit(
                f"{SWAY_TSV}: conflicting bSwayObject for {mesh_path}: {out[key]} vs {sway_flag}"
            )
        out[key] = sway_flag
        if pkg and key.split(".")[0].lower() != pkg:
            raise SystemExit(f"{SWAY_TSV}:{i} mesh package column {pkg} != path prefix {key.split('.')[0]}")
    return out


def mesh_sway_for_export(mesh_pkg: str, props_path: Path, sway_by_path: dict[str, bool]) -> bool:
    stem = props_path.stem.replace(".props", "")
    pkg_l = mesh_pkg.lower().removesuffix(" 1")
    exact = f"{pkg_l}.{stem.lower()}"
    matches: list[str] = []
    for path_l, sw in sway_by_path.items():
        if path_l.split(".")[0].lower() != pkg_l:
            continue
        if path_l == exact or path_l.endswith("." + stem.lower()):
            matches.append(path_l)
            if len(matches) > 1 and len({sway_by_path[p] for p in matches}) > 1:
                raise SystemExit(
                    f"mesh {mesh_pkg}/{props_path.name}: conflicting bSwayObject across {matches}"
                )
    if len(matches) == 1:
        return sway_by_path[matches[0]]
    if len(matches) > 1:
        sways = {sway_by_path[p] for p in matches}
        if len(sways) == 1:
            return sways.pop()
        raise SystemExit(f"mesh {mesh_pkg}/{props_path.name}: ambiguous bSwayObject paths {matches}")
    raise SystemExit(
        f"mesh {mesh_pkg}/{props_path.name} missing from ue2-staticmesh-sway.tsv "
        f"(run export_staticmesh_sway.sh)"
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


def find_mesh_props(mesh_pkg: str, mesh_name: str) -> Path | None:
    for pkg_dir in STATIC_MESH_PROPS.iterdir() if STATIC_MESH_PROPS.is_dir() else []:
        if not pkg_dir.is_dir() or pkg_dir.name.lower() != mesh_pkg.lower():
            continue
        sm_dir = pkg_dir / "StaticMesh"
        if not sm_dir.is_dir():
            continue
        for props in sm_dir.glob("*.props.txt"):
            stem = props.stem.replace(".props", "")
            if stem.lower() == mesh_name.lower():
                return props
    return None


def builder_mat_asset_path(pkg: str, shader_stem: str, root: str) -> str:
    rel = f"Assets/Resources/Data/{root}/{pkg}/Materials/{shader_stem}.mat"
    p = ASSETS / rel.replace("Assets/", "")
    if p.is_file():
        return rel
    mat_dir = RES / root / pkg / "Materials"
    if not mat_dir.is_dir():
        return ""
    hits = [
        m
        for m in mat_dir.glob("*.mat")
        if not m.name.startswith("._") and m.stem.lower() == shader_stem.lower()
    ]
    if len(hits) == 1:
        return "Assets/" + hits[0].relative_to(ASSETS).as_posix()
    if len(hits) > 1:
        raise SystemExit(
            f"ambiguous committed .mat for {pkg}/{shader_stem}: {[h.name for h in hits]}"
        )
    return ""


def index_yaml_guid_refs(roots: list[Path]) -> dict[str, set[str]]:
    refs: dict[str, set[str]] = {}
    guid_re = re.compile(r"\bguid: ([0-9a-f]{32})\b", re.I)
    for root in roots:
        if not root.is_dir():
            continue
        for path in root.rglob("*"):
            if path.suffix not in (".prefab", ".unity", ".asset", ".mat", ".controller"):
                continue
            try:
                text = path.read_text(encoding="utf-8", errors="replace")
            except OSError:
                continue
            if "guid:" not in text:
                continue
            ref_path = "Assets/" + path.relative_to(ASSETS).as_posix()
            for m in guid_re.finditer(text):
                refs.setdefault(m.group(1).lower(), set()).add(ref_path)
    return refs


def resolve_committed_mat_via_references(
    pkg_l: str,
    name_l: str,
    canonical_stem: str,
    root: str,
    guid_refs: dict[str, set[str]],
) -> tuple[str, str]:
    """Returns (committed asset path, omission reason). Reason set when path empty."""
    built = builder_mat_asset_path(pkg_l, canonical_stem, root)
    if built:
        return built, ""
    mat_dir = RES / root / pkg_l / "Materials"
    if not mat_dir.is_dir():
        return "", "no Materials folder"
    candidates: list[tuple[str, set[str]]] = []
    for mat in mat_dir.glob("*.mat"):
        if mat.name.startswith("._"):
            continue
        meta = mat.with_suffix(mat.suffix + ".meta")
        if not meta.is_file():
            continue
        guid = None
        for line in meta.read_text(encoding="utf-8", errors="replace").splitlines():
            if line.startswith("guid: "):
                guid = line.split(":", 1)[1].strip().lower()
                break
        if not guid:
            continue
        back = guid_refs.get(guid, set())
        if not back:
            continue
        rel = "Assets/" + mat.relative_to(ASSETS).as_posix()
        candidates.append((rel, back))
    if len(candidates) == 1:
        return candidates[0][0], ""
    if len(candidates) > 1:
        detail = "; ".join(f"{p} <- {sorted(refs)[:2]}" for p, refs in candidates[:5])
        return "", f"ambiguous legacy .mat for {pkg_l}.{canonical_stem}: {detail}"
    return "", "no builder .mat and no prefab/scene guid back-reference"


def parse_static_mesh_props(
    path: Path,
    mesh_pkg: str,
    sway_by_path: dict[str, bool],
    by_name: dict[str, list[str]],
    props_keys: set[tuple[str, str]],
) -> list[tuple[str, str, str]]:
    sways = mesh_sway_for_export(mesh_pkg, path, sway_by_path)
    shader_role = "tree_leaf" if sways else "static_mesh"
    text = path.read_text(encoding="utf-8", errors="replace")
    rows: list[tuple[str, str, str]] = []
    context = f"{mesh_pkg}/{path.name}"
    for block in re.split(r"Materials\[\d+\]\s*=", text):
        m = SHADER_SLOT.search(block)
        if not m:
            continue
        inner = m.group(1)
        pkg, name_l = resolve_props_package_from_shader_ref(inner, context, by_name, props_keys, mesh_pkg)
        rows.append((pkg, name_l, shader_role))
    return rows


def texture_package_for_mesh_pkg(mesh_pkg: str) -> str:
    p = mesh_pkg.lower().removesuffix(" 1")
    if p.endswith("_lod_s"):
        return p[:-6] + "_lod_t"
    if p.endswith("_s"):
        return p[:-2] + "_t"
    raise SystemExit(f"cannot derive texture package from mesh package {mesh_pkg}")


def static_mesh_materials_dir(mesh_pkg: str) -> Path | None:
    static_root = RES / "StaticMeshes"
    mat_dir = static_root / mesh_pkg / "Materials"
    if mat_dir.is_dir():
        return mat_dir
    for child in static_root.iterdir():
        if child.is_dir() and child.name.lower() == mesh_pkg.lower():
            candidate = child / "Materials"
            if candidate.is_dir():
                return candidate
    return None


def deco_shader_roles(
    deco_meshes: set[tuple[str, str]],
    sway_by_path: dict[str, bool],
    by_name: dict[str, list[str]],
    props_keys: set[tuple[str, str]],
    shader_rows: list[tuple[str, str, str]],
) -> dict[tuple[str, str], str]:
    """TerrainInfo DecoLayer static meshes: tree_leaf from slot props when exported, else mesh Materials stem."""
    roles: dict[tuple[str, str], str] = {}
    shader_set = {(p, n) for p, n, r in shader_rows if r == "Textures"}
    for mesh_pkg, mesh_name in deco_meshes:
        props = find_mesh_props(mesh_pkg, mesh_name)
        if props is not None:
            mesh_pkg_actual = props.parent.parent.name
            for pkg, name, _role in parse_static_mesh_props(
                props, mesh_pkg_actual, sway_by_path, by_name, props_keys
            ):
                key = (pkg, name)
                roles[key] = role_merge(roles.get(key), "tree_leaf", f"deco {mesh_pkg}.{mesh_name} shader {key}")
            continue
        mat_dir = static_mesh_materials_dir(mesh_pkg)
        if mat_dir is None:
            continue
        try:
            tex_pkg = texture_package_for_mesh_pkg(mesh_pkg)
        except SystemExit:
            continue
        want = mesh_name.lower()
        for mat_file in mat_dir.glob("*.mat"):
            if mat_file.name.startswith("._"):
                continue
            if mat_file.stem.lower() != want:
                continue
            key = (tex_pkg, mat_file.stem.lower())
            if key in shader_set:
                roles[key] = role_merge(roles.get(key), "tree_leaf", f"deco mesh material {key}")
    return roles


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


def props_path_for_shader(pkg: str, name: str) -> Path | None:
    tex_root = RES / "Textures"
    for child in tex_root.iterdir():
        if child.is_dir() and child.name.lower() == pkg:
            candidate = child / "Shader" / f"{name}.props.txt"
            if candidate.is_file():
                return candidate
            shader_dir = child / "Shader"
            if shader_dir.is_dir():
                for f in shader_dir.glob("*.props.txt"):
                    stem_l = f.stem.replace(".props", "").lower()
                    if stem_l == name.lower():
                        return f
    return None


def is_cutout_shader_props(props_path: Path) -> bool:
    text = props_path.read_text(encoding="utf-8", errors="replace")
    return "OB_Masked" in text or "AlphaTest = true" in text


def is_world_shader_props(props_path: Path) -> bool:
    text = props_path.read_text(encoding="utf-8", errors="replace")
    if is_cutout_shader_props(props_path):
        return True
    return "Opacity = Texture" in text and "AlphaTest = false" in text


def accumulate_with_missing() -> tuple[dict[tuple[str, str], str], list[str]]:
    roles: dict[tuple[str, str], str] = {}
    sway_by_path = load_sway_by_export_path()
    deco_meshes = deco_mesh_keys()
    by_name, shader_rows, _canonical = load_props_index()
    props_keys = load_props_shader_keys()

    for key, role in deco_shader_roles(deco_meshes, sway_by_path, by_name, props_keys, shader_rows).items():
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
            for pkg, name, role in parse_static_mesh_props(
                props, mesh_pkg, sway_by_path, by_name, props_keys
            ):
                key = (pkg, name)
                roles[key] = role_merge(roles.get(key), role, f"mesh {mesh_pkg}.{props.stem}")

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
    _, shader_rows, canonical_name = load_props_index()
    guid_refs = index_yaml_guid_refs([RES / "StaticMeshes", RES / "Maps", ASSETS / "Scenes"])

    committed_lines = ["package\tshader_material\tcommitted_mat_asset\n"]
    lines = ["package\tmaterial\trole\n"]
    emitted = 0
    omitted_world = 0
    omitted_reasons: list[str] = []
    for (pkg, name), role in sorted(roles.items(), key=lambda x: (x[0][0], x[0][1])):
        if role in ("static_mesh", "tree_leaf"):
            key = (pkg.lower(), name.lower())
            if key not in props_shader_keys:
                omitted_world += 1
                omitted_reasons.append(f"{pkg}.{name}\tno ue2-props-index Shader row")
                continue
            canon = canonical_name.get(key, name)
            root = next(r for p, n, r in shader_rows if p == pkg and n == name)
            mat_asset, omit_reason = resolve_committed_mat_via_references(
                pkg, name, canon, root, guid_refs
            )
            if not mat_asset:
                omitted_world += 1
                omitted_reasons.append(f"{pkg}.{name}\t{omit_reason or 'no committed .mat'}")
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
        for row in omitted_reasons[:32]:
            print("  " + row, file=sys.stderr)
        if len(omitted_reasons) > 32:
            print(f"  ... {len(omitted_reasons) - 32} more", file=sys.stderr)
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