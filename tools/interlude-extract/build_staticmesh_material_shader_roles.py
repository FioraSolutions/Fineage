#!/usr/bin/env python3
"""Build staticmesh-material-shader-role.tsv from retail StaticMesh material slots.

Roles come only from:
  * ue2-staticmesh-material-slots.tsv (Cruma export of every UStaticMesh slot)
  * TerrainInfo DecoLayer static meshes (deco_grass / tree_leaf overlay)

See tools/interlude-extract/ExportStaticMeshSway.java.
"""
from __future__ import annotations

import argparse
import re
import sys
from collections import Counter, defaultdict
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
_LIB = REPO / "scripts" / "lib"
if str(_LIB) not in sys.path:
    sys.path.insert(0, str(_LIB))
import meta_dump_resolver  # noqa: E402  -- the one Meta placement dump resolver
from l2_water_materials import known_water_material_names  # noqa: E402

RES = REPO / "l2-unity/Assets/Resources/Data"
MAPS = RES / "Maps"
OUT = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/staticmesh-material-shader-role.tsv"
COMMITTED_MAT_OUT = (
    REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/staticmesh-material-committed-mat.tsv"
)
PROPS_INDEX = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/ue2-props-index.tsv"
TEXTURE_INDEX = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/ue2-texture-index.tsv"
ASSETS = REPO / "l2-unity/Assets"
SLOTS_TSV = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/World/ue2-staticmesh-material-slots.tsv"
EXPORTS_GLOB = REPO / "l2-unity/docs/interlude-ref/packages/exports.part*.tsv"

DECO_MESH = re.compile(r"StaticMesh=StaticMesh'([A-Za-z0-9_]+)\.([A-Za-z0-9_.]+)\.([A-Za-z0-9_.]+)'")
OBJ_REF_RE = re.compile(r"(\w+)'([^']+)'")
CHAIN_MATERIAL_OPS = frozenset(
    {
        "Shader",
        "TexEnvMap",
        "Combiner",
        "FinalBlend",
        "ColorModifier",
        "TexPanner",
        "TexOscillator",
        "TexScaler",
        "Cubemap",
    }
)

RoleStaticMesh = "static_mesh"
RoleTreeLeaf = "tree_leaf"
RoleDecoGrass = "deco_grass"
RoleActor = "actor"
RoleFlameAdd = "flame_add"
RoleFlameGlow = "flame_glow"

# World Flameset brazier cards (OB_Brighten + de_fire_ animation); L2/World/FlameAdd, not Ue2Chain.
FLAME_ADD_SHADER_KEYS = frozenset({("fx_e_t", "default_flame_final")})
# Brazier glow layer (Combiner FadeColor + OB_Translucent); Ue2Chain render, not walkable collision.
FLAME_GLOW_SHADER_KEYS = frozenset({("fx_e_t", "de_fire_glow_shader")})

BSP_POLY_TEXTURE = re.compile(r"Begin Polygon Texture=([A-Za-z0-9_]+)\.([A-Za-z0-9_.]+)")


def load_static_mesh_actor_mesh_keys() -> set[str]:
    """Mesh paths (pkg.group.name, lower) from map Meta/StaticMeshActorIndividuals.txt exports."""
    keys: set[str] = set()
    if not MAPS.is_dir():
        raise FileNotFoundError(MAPS)
    for path in sorted(MAPS.glob("*/Meta/StaticMeshActorIndividuals.txt")):
        for line in path.read_text(encoding="utf-8", errors="replace").splitlines():
            mesh = line.strip()
            if mesh:
                keys.add(mesh.lower())
    return keys


def load_props_shader_keys() -> set[tuple[str, str]]:
    keys: set[tuple[str, str]] = set()
    if not PROPS_INDEX.is_file():
        raise FileNotFoundError(PROPS_INDEX)
    for line in PROPS_INDEX.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        cells = line.split("\t")
        if len(cells) < 6 or cells[2] != "Shader":
            continue
        keys.add((cells[0].lower(), cells[1].lower()))
    return keys


def load_texture_index_display() -> dict[tuple[str, str], tuple[str, str]]:
    """Retail casing for bare UTexture .mat rows (no Shader props)."""
    out: dict[tuple[str, str], tuple[str, str]] = {}
    if not TEXTURE_INDEX.is_file():
        raise FileNotFoundError(TEXTURE_INDEX)
    for line in TEXTURE_INDEX.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        cells = line.split("\t")
        if len(cells) < 3:
            continue
        name, pkg = cells[0], cells[1]
        if not name or not pkg:
            continue
        out[(pkg.lower(), name.lower())] = (pkg, name)
    return out


def load_props_index() -> tuple[dict[tuple[str, str], tuple[str, str]], list[tuple[str, str, str]]]:
    """row_key -> (package, name) with retail casing; shader_rows (pkg_l, name_l, root)."""
    display: dict[tuple[str, str], tuple[str, str]] = {}
    shader_rows: list[tuple[str, str, str]] = []
    if not PROPS_INDEX.is_file():
        raise FileNotFoundError(PROPS_INDEX)
    for line in PROPS_INDEX.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        cells = line.split("\t")
        if len(cells) < 6 or cells[2] != "Shader":
            continue
        pkg, name, root = cells[0], cells[1], cells[4]
        pkg_l, name_l = pkg.lower(), name.lower()
        display[(pkg_l, name_l)] = (pkg, name)
        shader_rows.append((pkg_l, name_l, root))
    return display, shader_rows


def shader_package_and_name(material_path: str, context: str) -> tuple[str, str, str]:
    """Texture package + shader object name from Cruma material_path (Pkg[.Group].Name)."""
    parts = material_path.split(".")
    if len(parts) < 2:
        raise SystemExit(f"material_path {material_path!r} has no package.name ({context})")
    pkg = parts[0]
    name = parts[-1]
    return pkg, name, pkg.lower() + "\t" + name.lower()


def load_slots() -> list[dict[str, str]]:
    if not SLOTS_TSV.is_file():
        raise SystemExit("missing " + str(SLOTS_TSV) + " (run tools/interlude-extract/export_staticmesh_sway.sh)")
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
    rows: list[dict[str, str]] = []
    for i, line in enumerate(SLOTS_TSV.read_text(encoding="utf-8").splitlines()[1:], start=2):
        if not line.strip():
            continue
        cells = line.split("\t")
        if len(cells) != len(header):
            raise SystemExit(f"{SLOTS_TSV}:{i} expected {len(header)} columns, got {len(cells)}")
        rows.append(dict(zip(header, cells, strict=True)))
    return rows


def role_merge(prev: str | None, role: str, context: str) -> str:
    if prev is None:
        return role
    if prev == role:
        return prev
    raise SystemExit(f"conflicting shader roles {prev} vs {role} for {context}")


def role_from_mesh_slot(sway: str, _mesh_path: str, _shader_name: str) -> str:
    return RoleTreeLeaf if sway == "1" else RoleStaticMesh


def role_from_slot_row(row: dict[str, str]) -> str:
    """Shader sway picks tree_leaf; bare UTexture is always static_mesh (bark, rocks, deco)."""
    if row["material_class"] == "Texture":
        return RoleStaticMesh
    return role_from_mesh_slot(row["bSwayObject"], row["mesh"], row["material_path"])


def roles_from_slots(
    slots: list[dict[str, str]], props_keys: set[tuple[str, str]]
) -> dict[tuple[str, str], str]:
    per_key: dict[tuple[str, str], set[str]] = defaultdict(set)
    texture_only: dict[tuple[str, str], bool] = {}
    for row in slots:
        mc = row["material_class"]
        if mc not in ("Shader", "Texture"):
            continue
        pkg, name, _ = shader_package_and_name(row["material_path"], row["mesh"])
        key = (pkg.lower(), name.lower())
        if mc == "Shader" and key not in props_keys:
            continue
        if key not in texture_only:
            texture_only[key] = True
        if mc != "Texture":
            texture_only[key] = False
        per_key[key].add(role_from_slot_row(row))
    roles: dict[tuple[str, str], str] = {}
    for key, rs in per_key.items():
        if RoleStaticMesh in rs and RoleTreeLeaf in rs:
            roles[key] = RoleStaticMesh if texture_only.get(key) else RoleTreeLeaf
        elif len(rs) == 1:
            roles[key] = next(iter(rs))
        else:
            raise SystemExit(f"conflicting slot roles {rs} for shader {key}")
    return roles


def bsp_shader_roles(
    props_meta: dict[tuple[str, str], tuple[str, str, str, str]],
) -> dict[tuple[str, str], str]:
    """BSP brush polygons referencing a UE2 Shader (e.g. Oren_DEV_T.Iron_net_1) -> static_mesh."""
    roles: dict[tuple[str, str], str] = {}
    for dump in meta_dump_resolver.resolve_all(str(MAPS)):
        if dump.t3d_path is None:
            continue
        text = Path(dump.t3d_path).read_text(encoding="utf-8", errors="replace")
        for m in BSP_POLY_TEXTURE.finditer(text):
            pkg_l = m.group(1).lower()
            name_l = m.group(2).split(".")[-1].lower()
            key = (pkg_l, name_l)
            meta = props_meta.get(key)
            if meta is None or meta[2] != "Shader":
                continue
            roles[key] = RoleStaticMesh
    return roles


def deco_mesh_keys() -> set[tuple[str, str, str]]:
    """(mesh_package, group, mesh_name) from TerrainInfo."""
    keys: set[tuple[str, str, str]] = set()
    if not MAPS.is_dir():
        return keys
    for ti in MAPS.glob("*/Meta/TerrainInfo0.txt"):
        text = ti.read_text(encoding="utf-8", errors="replace")
        for m in DECO_MESH.finditer(text):
            keys.add((m.group(1), m.group(2), m.group(3)))
    return keys


def deco_shader_roles(
    slots: list[dict[str, str]],
    props_keys: set[tuple[str, str]],
    slot_roles: dict[tuple[str, str], str],
) -> tuple[dict[tuple[str, str], str], set[tuple[str, str]], dict[tuple[str, str], set[str]]]:
    roles: dict[tuple[str, str], str] = {}
    deco_grass_keys: set[tuple[str, str]] = set()
    shader_deco_meshes: dict[tuple[str, str], set[str]] = defaultdict(set)
    for mesh_pkg, group, mesh_name in deco_mesh_keys():
        target = f"{mesh_pkg}.{group}.{mesh_name}".lower()
        mesh_rows = [r for r in slots if r["mesh"].lower() == target]
        if not mesh_rows:
            continue
        for row in mesh_rows:
            if row["material_class"] != "Shader":
                continue
            pkg, name, _ = shader_package_and_name(row["material_path"], row["mesh"])
            key = (pkg.lower(), name.lower())
            if key not in props_keys:
                continue
            deco_grass_keys.add(key)
            shader_deco_meshes[key].add(target)
            if key in slot_roles:
                continue
            role = RoleDecoGrass
            roles[key] = role_merge(roles.get(key), role, f"deco {mesh_pkg}.{mesh_name} Shader'{row['material_path']}'")
    return roles, deco_grass_keys, dict(shader_deco_meshes)


def sys_texture_actor_roles() -> dict[tuple[str, str], str]:
    roles: dict[tuple[str, str], str] = {}
    if not PROPS_INDEX.is_file():
        return roles
    for line in PROPS_INDEX.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        cells = line.split("\t")
        if len(cells) < 6 or cells[4] != "SysTextures":
            continue
        roles[(cells[0].lower(), cells[1].lower())] = RoleActor
    return roles


def load_props_catalog() -> tuple[dict[tuple[str, str], tuple[str, str, str, str]], dict[tuple[str, str], str]]:
    """(pkg_l,name_l) -> (package, name, kind, group); bodies keyed lowercase."""
    meta: dict[tuple[str, str], tuple[str, str, str, str]] = {}
    bodies: dict[tuple[str, str], str] = {}
    if not PROPS_INDEX.is_file():
        raise FileNotFoundError(PROPS_INDEX)
    for line in PROPS_INDEX.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        cells = line.split("\t")
        if len(cells) < 6:
            continue
        pkg, name, kind, group, resource = cells[0], cells[1], cells[2], cells[3], cells[5]
        key = (pkg.lower(), name.lower())
        meta[key] = (pkg, name, kind, group)
        path = REPO / "l2-unity/Assets/Resources" / (resource + ".txt")
        if path.is_file():
            bodies[key] = path.read_text(encoding="utf-8", errors="replace")
    return meta, bodies


def _known_texture_packages(meta: dict[tuple[str, str], tuple[str, str, str, str]]) -> set[str]:
    return {m[0].lower() for m in meta.values()}


def resolve_material_ref(
    ref: str,
    context_pkg: str,
    meta: dict[tuple[str, str], tuple[str, str, str, str]],
    bodies: dict[tuple[str, str], str],
) -> tuple[str, str]:
    """Package.Name, Package.Group.Name, or Group.Name resolved via index group column."""
    parts = [p for p in ref.split(".") if p]
    if not parts:
        return context_pkg.lower(), ref.lower()
    if len(parts) == 1:
        return context_pkg.lower(), parts[0].lower()
    known = _known_texture_packages(meta)
    if len(parts) == 2:
        head_l, name_l = parts[0].lower(), parts[1].lower()
        if (head_l, name_l) in bodies:
            return head_l, name_l
        if head_l in known:
            return head_l, name_l
        group_l = head_l
        hits = [
            k
            for k in bodies
            if k[1] == name_l and meta.get(k, ("", "", "", ""))[3].lower() == group_l
        ]
        if len(hits) == 1:
            return hits[0]
        ctx_hit = (context_pkg.lower(), name_l)
        if ctx_hit in bodies and meta.get(ctx_hit, ("", "", "", ""))[3].lower() == group_l:
            return ctx_hit
    pkg_l = parts[0].lower()
    name_l = parts[-1].lower()
    if pkg_l in known:
        return pkg_l, name_l
    return context_pkg.lower(), name_l


def props_body_uses_camera_texenv(body: str, kind: str) -> bool:
    if kind.lower() != "texenvmap":
        return False
    return "TCS_CameraEnvMapCoords" in body or "TexCoordSource = 11" in body


def chain_has_unimplemented_camera_texenv(
    pkg_l: str,
    name_l: str,
    meta: dict[tuple[str, str], tuple[str, str, str, str]],
    bodies: dict[tuple[str, str], str],
) -> bool:
    """True when a TexEnvMap in the props chain needs camera env coords (not executed in Ue2Chain yet)."""
    visited: set[tuple[str, str]] = set()
    stack: list[tuple[str, str]] = [(pkg_l, name_l)]
    while stack:
        key = stack.pop()
        if key in visited:
            continue
        visited.add(key)
        body = bodies.get(key)
        if body is None:
            continue
        kind = meta.get(key, (key[0], key[1], "", ""))[2]
        if props_body_uses_camera_texenv(body, kind):
            return True
        context_pkg = meta.get(key, (key[0], key[1], ""))[0]
        for op, ref in OBJ_REF_RE.findall(body):
            if op not in CHAIN_MATERIAL_OPS:
                continue
            rp, rn = resolve_material_ref(ref, context_pkg, meta, bodies)
            stack.append((rp.lower(), rn.lower()))
    return False


def props_path_for_shader(pkg_l: str, name_l: str) -> Path | None:
    tex_root = RES / "Textures"
    for child in tex_root.iterdir():
        if not child.is_dir() or child.name.lower() != pkg_l:
            continue
        shader_dir = child / "Shader"
        if not shader_dir.is_dir():
            continue
        for f in shader_dir.glob("*.props.txt"):
            stem = f.stem.replace(".props", "").lower()
            if stem == name_l:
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


def mesh_folder_for_texture_package(pkg_l: str) -> str | None:
    """StaticMeshes folder whose fork set corresponds to a texture package (Aden_Village_S ↔ aden_village_t)."""
    want = pkg_l.lower()
    mesh_root = RES / "StaticMeshes"
    if not mesh_root.is_dir():
        return None
    children = sorted(
        (p for p in mesh_root.iterdir() if p.is_dir()),
        key=lambda p: (p.name.lower(), p.name),
    )
    for child in children:
        if len(child.name) < 3 or child.name[-2:] != "_S":
            continue
        derived = (child.name[:-2] + "_t").lower()
        if derived == want:
            return child.name
    for child in children:
        if child.name.lower().endswith("_s"):
            derived = (child.name[:-1] + "t").lower()
            if derived == want:
                return child.name
    return None


def build_shader_slot_mesh_preferences(
    slots: list[dict[str, str]],
) -> dict[tuple[str, str], list[str]]:
    """Mesh packages that bind a Shader/Texture, most-used first (resolves fork .mat ambiguity)."""
    counts: dict[tuple[str, str], Counter[str]] = defaultdict(Counter)
    for row in slots:
        mc = row["material_class"]
        if mc not in ("Shader", "Texture"):
            continue
        pkg, name, _ = shader_package_and_name(row["material_path"], row["mesh"])
        key = (pkg.lower(), name.lower())
        counts[key][row["mesh_package"].lower()] += 1
    return {
        k: [mp for mp, _ in sorted(c.items(), key=lambda kv: (-kv[1], kv[0].lower(), kv[0]))]
        for k, c in counts.items()
    }


def mat_path_to_asset(mat_path: Path) -> str:
    return "Assets/" + mat_path.relative_to(ASSETS).as_posix()


def staticmesh_mat_mesh_folder(mat_path: Path) -> str | None:
    parts = mat_path.parts
    try:
        return parts[parts.index("StaticMeshes") + 1].lower()
    except ValueError:
        return None


def mesh_folder_has_mat_affinity(
    folder_l: str,
    pkg_l: str,
    shader_stem: str,
    *,
    slot_mesh_preferences: dict[tuple[str, str], list[str]] | None,
) -> bool:
    texture_mesh = mesh_folder_for_texture_package(pkg_l)
    if texture_mesh and texture_mesh.lower() == folder_l:
        return True
    if slot_mesh_preferences:
        key = (pkg_l.lower(), shader_stem.lower())
        if folder_l in slot_mesh_preferences.get(key, []):
            return True
    return False


def pick_staticmesh_mat_among_hits(
    hits: list[Path],
    pkg_l: str,
    shader_stem: str,
    *,
    slot_mesh_preferences: dict[tuple[str, str], list[str]] | None,
) -> Path | None:
    if not hits:
        return None
    by_mesh_folder: dict[str, Path] = {}
    for mat_path in sorted(hits, key=lambda p: p.as_posix().lower()):
        folder = staticmesh_mat_mesh_folder(mat_path)
        if folder is None:
            continue
        by_mesh_folder[folder] = mat_path
    key = (pkg_l.lower(), shader_stem.lower())
    texture_mesh = mesh_folder_for_texture_package(pkg_l)
    if texture_mesh and texture_mesh.lower() in by_mesh_folder:
        return by_mesh_folder[texture_mesh.lower()]
    if slot_mesh_preferences:
        for mesh_pkg in slot_mesh_preferences.get(key, []):
            if mesh_pkg in by_mesh_folder:
                return by_mesh_folder[mesh_pkg]
    if len(hits) == 1:
        folder = staticmesh_mat_mesh_folder(hits[0])
        if folder is not None and mesh_folder_has_mat_affinity(
            folder,
            pkg_l,
            shader_stem,
            slot_mesh_preferences=slot_mesh_preferences,
        ):
            return hits[0]
    return None


def builder_mat_asset_path(
    pkg_l: str,
    shader_stem: str,
    root: str,
    *,
    slot_mesh_preferences: dict[tuple[str, str], list[str]] | None = None,
) -> str:
    root_path = RES / root
    pkg_dirs = (
        sorted((p for p in root_path.iterdir() if p.is_dir()), key=lambda p: (p.name.lower(), p.name))
        if root_path.is_dir()
        else []
    )
    for pkg_dir in pkg_dirs:
        if not pkg_dir.is_dir() or pkg_dir.name.lower() != pkg_l:
            continue
        mat_dir = pkg_dir / "Materials"
        if not mat_dir.is_dir():
            continue
        exact = mat_dir / f"{shader_stem}.mat"
        if exact.is_file():
            return "Assets/Resources/Data/" + root + "/" + pkg_dir.name + "/Materials/" + exact.name
        hits = [m for m in mat_dir.glob("*.mat") if m.stem.lower() == shader_stem.lower() and not m.name.startswith("._")]
        if len(hits) == 1:
            return "Assets/" + hits[0].relative_to(ASSETS).as_posix()
        if len(hits) > 1:
            raise SystemExit(f"ambiguous .mat for {pkg_l}/{shader_stem}: {[h.name for h in hits]}")
    if root == "Textures":
        mesh_root = RES / "StaticMeshes"
        if mesh_root.is_dir():
            hits = sorted(
                (
                    m
                    for m in mesh_root.glob("**/Materials/*.mat")
                    if m.stem.lower() == shader_stem.lower() and not m.name.startswith("._")
                ),
                key=lambda p: p.as_posix().lower(),
            )
            picked = pick_staticmesh_mat_among_hits(
                hits, pkg_l, shader_stem, slot_mesh_preferences=slot_mesh_preferences
            )
            if picked is not None:
                return mat_path_to_asset(picked)
            if len(hits) > 1:
                raise SystemExit(
                    f"ambiguous .mat for {pkg_l}/{shader_stem}: "
                    f"{[h.relative_to(RES).as_posix() for h in hits]}"
                )
    return ""


def load_export_surfaces() -> dict[tuple[str, str], Counter[str]]:
    """(pkg_l, name_l) -> counter of superfamilies in interlude-ref export tables."""
    out: dict[tuple[str, str], Counter[str]] = defaultdict(Counter)
    for path in sorted(EXPORTS_GLOB.parent.glob(EXPORTS_GLOB.name)):
        for line in path.read_text(encoding="utf-8", errors="replace").splitlines()[1:]:
            cells = line.split("\t")
            if len(cells) < 8 or cells[7] != "Shader":
                continue
            folder, obj = cells[0].lower(), cells[5].lower()
            if folder == "textures":
                pkg_file = cells[1].lower().removesuffix(".utx")
                out[(pkg_file, obj)][folder] += 1
            elif folder == "maps":
                out[("_map", obj)]["map." + cells[5]] += 1
    return out


def classify_remainder(
    world_cutout_keys: list[tuple[str, str, str]],
    slot_shaders: set[tuple[str, str]],
    roles: dict[tuple[str, str], str],
) -> None:
    exports = load_export_surfaces()
    buckets: Counter[str] = Counter()
    examples: dict[str, list[str]] = defaultdict(list)
    in_slots = 0
    for pkg_l, name_l, canon in world_cutout_keys:
        if (pkg_l, name_l) in slot_shaders:
            in_slots += 1
        if (pkg_l, name_l) in roles:
            continue
        if (pkg_l, name_l) in exports:
            hint = "textures.utx-only"
        else:
            hint = "no staticmesh slot"
        buckets[hint] += 1
        if len(examples[hint]) < 5:
            examples[hint].append(f"{canon} ({pkg_l})")
    print(
        f"cutout_shaders: props_textures={len(world_cutout_keys)} seen_in_staticmesh_slots={in_slots} "
        f"role_rows={sum(1 for k in world_cutout_keys if (k[0], k[1]) in roles)} "
        f"no_role={len(world_cutout_keys) - sum(1 for k in world_cutout_keys if (k[0], k[1]) in roles)}",
        file=sys.stderr,
    )
    for hint, count in buckets.most_common():
        print(f"  remainder[{hint}]={count} e.g. {', '.join(examples[hint])}", file=sys.stderr)


def accumulate_roles() -> tuple[dict[tuple[str, str], str], list[tuple[str, str, str]]]:
    slots = load_slots()
    props_keys = load_props_shader_keys()
    sma_mesh_keys = load_static_mesh_actor_mesh_keys()
    roles = roles_from_slots(slots, props_keys)
    deco_overlay, deco_grass_keys, shader_deco_meshes = deco_shader_roles(slots, props_keys, roles)
    for key, role in deco_overlay.items():
        roles[key] = role_merge(roles.get(key), role, f"deco merge {key}")
    deco_grass_skipped_sma: list[tuple[str, str]] = []
    for key in deco_grass_keys:
        deco_meshes = shader_deco_meshes.get(key, set())
        if deco_meshes & sma_mesh_keys:
            deco_grass_skipped_sma.append(key)
            continue
        roles[key] = RoleDecoGrass
    if deco_grass_skipped_sma:
        display, _shader_rows = load_props_index()
        samples = []
        for pkg_l, name_l in sorted(deco_grass_skipped_sma)[:8]:
            pkg_out, name_out = display.get((pkg_l, name_l), (pkg_l, name_l))
            samples.append(f"{pkg_out}.{name_out}")
        print(
            f"deco_grass_skipped_static_mesh_actor: {len(deco_grass_skipped_sma)} shaders "
            f"(DecoLayer mesh also in StaticMeshActorIndividuals; keep slot role) "
            f"e.g. {', '.join(samples)}",
            file=sys.stderr,
        )
    for key, role in sys_texture_actor_roles().items():
        if key in roles and roles[key] == RoleStaticMesh:
            # Shader also bound on StaticMesh material slots (e.g. LineageEffects quest guides).
            continue
        if key in roles and roles[key] != RoleActor:
            raise SystemExit(f"SysTextures {key[0]}.{key[1]} conflicts with role {roles[key]}")
        roles[key] = RoleActor

    props_meta, _bodies = load_props_catalog()
    for key, role in bsp_shader_roles(props_meta).items():
        roles[key] = role_merge(roles.get(key), role, f"bsp brush {key}")

    for key in FLAME_ADD_SHADER_KEYS:
        if key in roles and roles[key] not in (RoleStaticMesh, RoleTreeLeaf, RoleFlameAdd):
            raise SystemExit(f"flame_add override conflicts with {roles[key]} for {key}")
        roles[key] = RoleFlameAdd
    for key in FLAME_GLOW_SHADER_KEYS:
        if key in roles and roles[key] not in (RoleStaticMesh, RoleTreeLeaf, RoleFlameAdd, RoleFlameGlow):
            raise SystemExit(f"flame_glow override conflicts with {roles[key]} for {key}")
        roles[key] = RoleFlameGlow

    world_cutout: list[tuple[str, str, str]] = []
    display, shader_rows = load_props_index()
    slot_shaders = set()
    for row in slots:
        if row["material_class"] != "Shader":
            continue
        pkg, name, _ = shader_package_and_name(row["material_path"], row["mesh"])
        slot_shaders.add((pkg.lower(), name.lower()))
    for pkg_l, name_l, root in shader_rows:
        if root != "Textures":
            continue
        props = props_path_for_shader(pkg_l, name_l)
        if props is None or not is_world_shader_props(props):
            continue
        canon = display.get((pkg_l, name_l), (pkg_l, name_l))[1]
        world_cutout.append((pkg_l, name_l, canon))
    classify_remainder(world_cutout, slot_shaders, roles)
    missing_cutout = [(p, n, c) for p, n, c in world_cutout if (p, n) not in roles]
    return roles, missing_cutout


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--check", action="store_true")
    args = ap.parse_args(argv)
    roles, missing_cutout = accumulate_roles()
    props_keys = load_props_shader_keys()
    display, shader_rows = load_props_index()
    texture_index_keys = set(load_texture_index_display().keys())
    display.update(load_texture_index_display())
    props_meta, props_bodies = load_props_catalog()
    slot_mesh_preferences = build_shader_slot_mesh_preferences(load_slots())
    committed_skip_texenv = 0

    committed_lines = ["package\tshader_material\tcommitted_mat_asset\n"]
    lines = ["package\tmaterial\trole\n"]
    emitted = 0
    omitted = 0
    role_counts: Counter[str] = Counter()
    for (pkg_l, name_l), role in sorted(roles.items(), key=lambda x: (x[0][0], x[0][1])):
        pkg_out, name_out = display.get((pkg_l, name_l), (pkg_l, name_l))
        lines.append(f"{pkg_out}\t{name_out}\t{role}\n")
        emitted += 1
        role_counts[role] += 1
        if role in (RoleStaticMesh, RoleTreeLeaf, RoleDecoGrass, RoleFlameAdd, RoleFlameGlow):
            if name_out in known_water_material_names():
                omitted += 1
                continue
            in_props = (pkg_l, name_l) in props_keys
            texenv_camera = in_props and chain_has_unimplemented_camera_texenv(
                pkg_l, name_l, props_meta, props_bodies
            )
            if in_props:
                root = next(r for p, n, r in shader_rows if p == pkg_l and n == name_l)
            elif (pkg_l, name_l) in texture_index_keys:
                root = "Textures"
            else:
                omitted += 1
                continue
            mat_asset = builder_mat_asset_path(
                pkg_l, name_out, root, slot_mesh_preferences=slot_mesh_preferences
            )
            if not mat_asset:
                if texenv_camera:
                    omitted += 1
                    committed_skip_texenv += 1
                    print(
                        f"committed-mat skip (TexEnvMap camera coords in chain): {pkg_out}.{name_out}",
                        file=sys.stderr,
                    )
                else:
                    omitted += 1
                continue
            if texenv_camera:
                print(
                    f"committed-mat index (rebaked; TexEnvMap camera chain): {pkg_out}.{name_out} -> {mat_asset}",
                    file=sys.stderr,
                )
            committed_lines.append(f"{pkg_out}\t{name_out}\t{mat_asset}\n")
    print(
        f"roles_by_type: static_mesh={role_counts[RoleStaticMesh]} tree_leaf={role_counts[RoleTreeLeaf]} "
        f"deco_grass={role_counts[RoleDecoGrass]} flame_add={role_counts[RoleFlameAdd]} "
        f"actor={role_counts[RoleActor]}",
        file=sys.stderr,
    )
    if omitted:
        print(
            f"note: omitted {omitted} committed-mat rows "
            f"(no props/.mat or TexEnvMap camera chain: {committed_skip_texenv})",
            file=sys.stderr,
        )
    if missing_cutout:
        print(
            f"cutout_shaders_without_staticmesh_slot: {len(missing_cutout)} "
            "(no role required; not on any exported StaticMesh slot)",
            file=sys.stderr,
        )
        for pkg_l, name_l, _canon in missing_cutout[:8]:
            pkg_out, name_out = display.get((pkg_l, name_l), (pkg_l, name_l))
            print(f"  remainder[{pkg_out}.{name_out}]", file=sys.stderr)
        if len(missing_cutout) > 8:
            print(f"  ... and {len(missing_cutout) - 8} more", file=sys.stderr)
    text = "".join(lines)
    committed_text = "".join(committed_lines)
    if args.check:
        problems: list[str] = []
        current = OUT.read_text(encoding="utf-8") if OUT.is_file() else ""
        if current != text:
            problems.append(f"{OUT.name} is stale")
        committed_current = COMMITTED_MAT_OUT.read_text(encoding="utf-8") if COMMITTED_MAT_OUT.is_file() else ""
        if committed_current != committed_text:
            problems.append(f"{COMMITTED_MAT_OUT.name} is stale")
        slots = load_slots()
        for row in slots:
            mc = row["material_class"]
            if mc not in ("Shader", "Texture"):
                continue
            pkg, name, key_tuple = shader_package_and_name(row["material_path"], row["mesh"])
            key = (pkg.lower(), name.lower())
            if mc == "Shader" and key not in props_keys:
                continue
            if key not in roles:
                problems.append(
                    f"slot {mc.lower()} {pkg}.{name} on {row['mesh']} slot {row['slot_index']} has no role"
                )
        if problems:
            for p in problems[:20]:
                print(p, file=sys.stderr)
            if len(problems) > 20:
                print(f"... {len(problems) - 20} more problems", file=sys.stderr)
            return 1
        print(
            f"staticmesh-material indexes match ({emitted} roles, "
            f"{len(committed_lines) - 1} committed-mat rows, "
            f"{len(missing_cutout)} cutout without slot)",
            file=sys.stderr,
        )
        return 0
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text(text, encoding="utf-8")
    COMMITTED_MAT_OUT.write_text("".join(committed_lines), encoding="utf-8")
    print(f"wrote {emitted} rows to {OUT}")
    print(f"wrote {len(committed_lines) - 1} rows to {COMMITTED_MAT_OUT}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())