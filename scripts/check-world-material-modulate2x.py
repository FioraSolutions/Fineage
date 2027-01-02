#!/usr/bin/env python3
"""World StaticMesh / foliage materials must use Modulate2X-family shaders, not URP Lit.

URP Lit on imported UE2 bare textures ignores _L2Fog* and renders black without scene
lights (#2526). Role index rows (static_mesh, tree_leaf, deco_grass, flame_add, flame_glow) must match shaders.
"""
from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
LIB = ROOT / "scripts" / "lib"
if str(LIB) not in sys.path:
    sys.path.insert(0, str(LIB))

import tree_sway_materials as tree_sway  # noqa: E402

ROLE_TSV = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/staticmesh-material-shader-role.tsv"
COMMITTED_TSV = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/staticmesh-material-committed-mat.tsv"
URP_LIT_BASELINE = ROOT / "scripts/world-material-urp-lit-committed-baseline.txt"
MISSING_ALBEDO_BASELINE = ROOT / "scripts/world-material-missing-albedo-baseline.txt"
ROLE_SHADER_PENDING = ROOT / "scripts/world-material-role-shader-pending-baseline.txt"
URP_LIT = "933532a4fcc9baf4fa0491de14d08ed7"
STATIC_MESH = "6461d5134e88a394a853599c274eba57"
TREE_BARK = "a9c3e7b14f8d42c0b6e15a94d2c78f01"
WOOD_PLANK = "7c2e9a41b6d84f05a8e3c1d590b28471"
TREE_LEAF = "c4d8a2e17b5f4c93a6e0d1f284b7590a"
DECO_GRASS = "9498d48daa06c9e47be1e46e8ef081b3"
FLAME_ADD = "a1c3e5f708192a3b4c5d6e7f8091a2b3"
SPEEDTREE = "9920c1f1781549a46ba081a2a15a16ec"

# SpeedTree8 mats with no albedo yet; tracked like L2StaticMeshMaterialShaderRoleEditModeTests.
KNOWN_SPEEDTREE_COMMITTED_MATS = frozenset(
    {
        "l2-unity/Assets/Resources/Data/Textures/l2_ship_l01_t/Materials/oc_liner_L1_t006.mat",
        "l2-unity/Assets/Resources/Data/Textures/l2_ship_l01_t/Materials/oc_liner_L1_t008.mat",
        "l2-unity/Assets/Resources/Data/Textures/rion_orc_village_t/Materials/rion_wood02.mat",
        "l2-unity/Assets/Resources/Data/Textures/rune_village_01_t/Materials/rune_sapling.mat",
        "l2-unity/Assets/Resources/Data/Textures/schtgart_dwarf_startpoint_t/Materials/DW_fcrank_rail.mat",
    }
)

ROLE_SHADERS = {
    "static_mesh": {STATIC_MESH, TREE_BARK, WOOD_PLANK},
    "tree_leaf": {TREE_LEAF},
    "deco_grass": {DECO_GRASS},
    "flame_add": {FLAME_ADD},
    "flame_glow": set(),
}

SHADER_GUID_RE = re.compile(
    r"m_Shader: \{fileID: [-]?\d+, guid: ([0-9a-f]{32}), type: 3\}"
)
STATIC_MESH_SHADER = ROOT / "l2-unity/Assets/Resources/Data/Shaders/World/L2StaticMeshModulate2X.shader"
TEX_ENV_FID_RE = re.compile(
    r"- _(?:BaseMap|MainTex):\s*\n\s*m_Texture: \{fileID: (?P<fid>-?\d+)",
    re.MULTILINE,
)
RENDER_TYPE_RE = re.compile(
    r"stringTagMap:\s*\n\s*RenderType:\s*(\w+)",
    re.MULTILINE,
)
SRC_BLEND_RE = re.compile(r"^\s*-\s*_SrcBlend:\s*(\d+)\s*$", re.MULTILINE)
DST_BLEND_RE = re.compile(r"^\s*-\s*_DstBlend:\s*(\d+)\s*$", re.MULTILINE)

WORLD_ROLES = frozenset({"static_mesh", "tree_leaf", "deco_grass", "flame_add", "flame_glow"})


def load_path_baseline(path: Path) -> set[str]:
    if not path.is_file():
        raise FileNotFoundError(f"baseline missing: {path}")
    out: set[str] = set()
    for raw in path.read_text(encoding="utf-8").splitlines():
        line = raw.split("#", 1)[0].strip()
        if line:
            out.add(line.replace("\\", "/"))
    return out


def load_chain_guid() -> str:
    meta = ROOT / "l2-unity/Assets/Resources/Data/Shaders/World/L2Ue2Chain.shader.meta"
    if not meta.is_file():
        raise FileNotFoundError(meta)
    for line in meta.read_text(encoding="utf-8").splitlines():
        if line.startswith("guid: "):
            return line.split(":", 1)[1].strip()
    raise RuntimeError("no guid in " + str(meta))


def load_roles() -> dict[tuple[str, str], str]:
    roles: dict[tuple[str, str], str] = {}
    for line in ROLE_TSV.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        pkg, name, role = line.split("\t", 2)
        roles[(pkg.lower(), name.lower())] = role.strip()
    return roles


def load_committed() -> dict[tuple[str, str], Path]:
    out: dict[tuple[str, str], Path] = {}
    for line in COMMITTED_TSV.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        pkg, name, asset = line.split("\t", 2)
        out[(pkg.lower(), name.lower())] = ROOT / "l2-unity" / asset.strip().replace("\\", "/")
    return out


def mat_shader_guid(mat_path: Path) -> str | None:
    if not mat_path.is_file():
        return None
    m = SHADER_GUID_RE.search(mat_path.read_text(encoding="utf-8", errors="replace"))
    return m.group(1) if m else None


def mat_text(mat_path: Path) -> str:
    return mat_path.read_text(encoding="utf-8", errors="replace")


def mat_has_albedo_texture(mat_path: Path) -> bool:
    text = mat_text(mat_path)
    for m in TEX_ENV_FID_RE.finditer(text):
        if m.group("fid") != "0":
            return True
    return False


def sway_shader_class_deco_grass_keys() -> set[tuple[str, str]]:
    """deco_grass role rows on sway meshes use TreeLeafModulate2X (#2004)."""
    expectations = tree_sway.load_slot_expectations(require_mat_on_disk=False)
    roles = load_roles()
    out: set[tuple[str, str]] = set()
    for key, exp in expectations.items():
        if roles.get(key) == "deco_grass" and exp.family == "tree_leaf":
            out.add(key)
    return out


def committed_rows_for_baseline() -> list[tuple[str, str, str, str]]:
    """(rel_path, role, shader_guid, has_albedo) for shrink-only baseline checks."""
    roles = load_roles()
    committed = load_committed()
    rows: list[tuple[str, str, str, str]] = []
    for key, mat_path in committed.items():
        role = roles.get(key)
        if role not in WORLD_ROLES:
            continue
        guid = mat_shader_guid(mat_path)
        if guid is None:
            continue
        rel = str(mat_path.relative_to(ROOT)).replace("\\", "/")
        rows.append((rel, role, guid, "1" if mat_has_albedo_texture(mat_path) else "0"))
    return rows


def current_wrong_role_shader_paths(chain_guid: str, sway_deco_as_leaf: set[tuple[str, str]]) -> set[str]:
    roles = load_roles()
    committed = load_committed()
    allowed_by_role = {
        k: (v | {chain_guid} if chain_guid and k in ("static_mesh", "tree_leaf", "flame_glow") else set(v))
        for k, v in ROLE_SHADERS.items()
    }
    allowed_by_role["flame_glow"] = {chain_guid}
    wrong: set[str] = set()
    for key, mat_path in committed.items():
        role = roles.get(key)
        if role not in allowed_by_role:
            continue
        guid = mat_shader_guid(mat_path)
        if guid is None or guid == URP_LIT:
            continue
        rel = str(mat_path.relative_to(ROOT)).replace("\\", "/")
        if guid not in allowed_by_role[role]:
            if role == "deco_grass" and key in sway_deco_as_leaf and guid == TREE_LEAF:
                continue
            wrong.add(rel)
    return wrong


def check_shrink_only_baselines(chain_guid: str) -> list[str]:
    errors: list[str] = []
    urp_baseline = load_path_baseline(URP_LIT_BASELINE)
    miss_baseline = load_path_baseline(MISSING_ALBEDO_BASELINE)
    current_urp: set[str] = set()
    current_missing: set[str] = set()
    for rel, role, guid, has_albedo in committed_rows_for_baseline():
        if guid == URP_LIT:
            current_urp.add(rel)
        if has_albedo == "0" and (
            (role == "static_mesh" and guid in (STATIC_MESH, chain_guid))
            or (role == "flame_glow" and guid == chain_guid)
        ):
            current_missing.add(rel)

    for rel in sorted(current_urp - urp_baseline):
        errors.append(
            f"{rel} uses URP Lit ({URP_LIT}) on a world role row but is not listed in "
            f"{URP_LIT_BASELINE.relative_to(ROOT)} (shrink-only #2526 backlog)"
        )
    for rel in sorted(urp_baseline - current_urp):
        errors.append(
            f"baseline lists {rel} as URP Lit but material is migrated — "
            f"remove its line from {URP_LIT_BASELINE.relative_to(ROOT)}"
        )

    for rel in sorted(current_missing - miss_baseline):
        errors.append(
            f"{rel} has no _BaseMap/_MainTex albedo but is not listed in "
            f"{MISSING_ALBEDO_BASELINE.relative_to(ROOT)} (shrink-only missing-texture backlog)"
        )
    for rel in sorted(miss_baseline - current_missing):
        errors.append(
            f"baseline lists {rel} as missing albedo but texture is assigned — "
            f"remove its line from {MISSING_ALBEDO_BASELINE.relative_to(ROOT)}"
        )

    shader_pending = load_path_baseline(ROLE_SHADER_PENDING)
    sway_deco = sway_shader_class_deco_grass_keys()
    current_shader_wrong = current_wrong_role_shader_paths(chain_guid, sway_deco)
    for rel in sorted(current_shader_wrong - shader_pending):
        errors.append(
            f"{rel} shader does not match role index and is not listed in "
            f"{ROLE_SHADER_PENDING.relative_to(ROOT)} (shrink-only #2526 backlog)"
        )
    for rel in sorted(shader_pending - current_shader_wrong):
        errors.append(
            f"baseline lists {rel} as role/shader drift but shader now matches — "
            f"remove its line from {ROLE_SHADER_PENDING.relative_to(ROOT)}"
        )
    return errors


def check_flame_add_material(mat_path: Path, rel: str) -> list[str]:
    text = mat_text(mat_path)
    rt = RENDER_TYPE_RE.search(text)
    if rt and rt.group(1) == "Opaque":
        return [f"{rel} role=flame_add must not use RenderType Opaque (L2/World/FlameAdd is additive)"]
    src_m = SRC_BLEND_RE.search(text)
    dst_m = DST_BLEND_RE.search(text)
    if src_m and dst_m:
        # Unity BlendMode One=1, OneMinusSrcColor=6 — matches L2FlameAdd.shader.
        src, dst = int(src_m.group(1)), int(dst_m.group(1))
        if (src, dst) == (1, 0):
            return [
                f"{rel} role=flame_add has opaque _SrcBlend/_DstBlend ({src}/{dst}); "
                "expected additive (One / OneMinusSrcColor) on FlameAdd"
            ]
    return []


def check_static_mesh_shader_fog_source() -> list[str]:
    if not STATIC_MESH_SHADER.is_file():
        return [f"missing shader source {STATIC_MESH_SHADER.relative_to(ROOT)}"]
    src = STATIC_MESH_SHADER.read_text(encoding="utf-8", errors="replace")
    missing: list[str] = []
    if "L2_LinearFog" not in src:
        missing.append("L2StaticMeshModulate2X.shader has no L2_LinearFog (L2 zone distance fog)")
    if "L2Modulate2XLighting.hlsl" not in src:
        missing.append("L2StaticMeshModulate2X.shader does not include L2Modulate2XLighting.hlsl")
    return missing


def check_roles(chain_guid: str, urp_baseline: set[str]) -> list[str]:
    errors: list[str] = []
    roles = load_roles()
    committed = load_committed()
    sway_deco_as_leaf = sway_shader_class_deco_grass_keys()
    allowed_by_role = {
        k: (v | {chain_guid} if chain_guid and k in ("static_mesh", "tree_leaf", "flame_glow") else set(v))
        for k, v in ROLE_SHADERS.items()
    }
    allowed_by_role["flame_glow"] = {chain_guid}
    miss_baseline = load_path_baseline(MISSING_ALBEDO_BASELINE)
    shader_pending = load_path_baseline(ROLE_SHADER_PENDING)

    for key, mat_path in committed.items():
        role = roles.get(key)
        if role is None:
            errors.append(f"committed mat {key[0]}.{key[1]} has no role row in index")
            continue
        if role == "actor":
            continue
        if role not in allowed_by_role:
            errors.append(f"unknown role {role!r} for {key[0]}.{key[1]}")
            continue
        guid = mat_shader_guid(mat_path)
        if guid is None:
            errors.append(f"no shader guid in {mat_path}")
            continue
        rel = str(mat_path.relative_to(ROOT)).replace("\\", "/")
        if guid == URP_LIT:
            if rel not in urp_baseline:
                errors.append(
                    f"{rel} uses URP Lit ({URP_LIT}); "
                    f"role={role} requires Modulate2X / chain shader (#2526)"
                )
            continue
        if guid == SPEEDTREE and rel in KNOWN_SPEEDTREE_COMMITTED_MATS:
            continue
        if guid not in allowed_by_role[role]:
            if role == "deco_grass" and key in sway_deco_as_leaf and guid == TREE_LEAF:
                pass
            elif rel in shader_pending:
                continue
            else:
                errors.append(
                    f"{mat_path.relative_to(ROOT)} shader guid {guid} not allowed for role {role}"
                )
                continue
        elif role == "deco_grass" and key in sway_deco_as_leaf and guid != TREE_LEAF:
            errors.append(
                f"{rel} role=deco_grass on sway Shader slot must use TreeLeafModulate2X ({TREE_LEAF}), not {guid}"
            )
            continue
        elif role == "deco_grass" and key in sway_deco_as_leaf and guid == TREE_LEAF:
            speed = tree_sway.read_mat_sway_speed(mat_path)
            if speed is None:
                errors.append(f"{rel} sway deco_grass on TreeLeafModulate2X missing _SwaySpeed")
        if role == "flame_add" and guid == FLAME_ADD:
            errors.extend(check_flame_add_material(mat_path, rel))
        if (
            role == "static_mesh"
            and guid in (STATIC_MESH, chain_guid)
            and rel not in miss_baseline
            and not mat_has_albedo_texture(mat_path)
        ):
            errors.append(
                f"{rel} uses world shader {guid} but has no _BaseMap/_MainTex albedo assigned"
            )
    return errors


def self_test() -> None:
    tmp = ROOT / "l2-unity/Assets/Resources/Data/Textures/field_deco_T/Materials/orcstone5.mat"
    if tmp.is_file():
        guid = mat_shader_guid(tmp)
        assert guid is not None
    load_path_baseline(URP_LIT_BASELINE)
    load_path_baseline(MISSING_ALBEDO_BASELINE)
    load_path_baseline(ROLE_SHADER_PENDING)
    print("check-world-material-modulate2x: self-test ok")


def main() -> int:
    if len(sys.argv) > 1 and sys.argv[1] == "--self-test":
        self_test()
        return 0
    chain_guid = load_chain_guid()
    urp_baseline = load_path_baseline(URP_LIT_BASELINE)
    errors = (
        check_static_mesh_shader_fog_source()
        + check_shrink_only_baselines(chain_guid)
        + check_roles(chain_guid, urp_baseline)
    )
    if errors:
        print(f"check-world-material-modulate2x: {len(errors)} problem(s)", file=sys.stderr)
        for e in errors[:40]:
            print("  " + e, file=sys.stderr)
        if len(errors) > 40:
            print(f"  ... and {len(errors) - 40} more", file=sys.stderr)
        return 1
    print("check-world-material-modulate2x: ok")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())