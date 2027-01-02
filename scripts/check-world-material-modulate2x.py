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
    # Flameset glow combiner (de_fire_glow_shader): Ue2Chain only, non-solid collision shell.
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


# Committed static_mesh mats with Modulate2X but no imported diffuse yet (props name texture missing in repo).
KNOWN_MISSING_ALBEDO_STATIC_MESH_MATS = frozenset(
    {
        "l2-unity/Assets/Resources/Data/Textures/dion_northvillage_t/Materials/di_deco03_m.mat",
        "l2-unity/Assets/Resources/Data/Textures/dion_northvillage_t/Materials/di_deco04_2sm.mat",
        "l2-unity/Assets/Resources/Data/Textures/dion_northvillage_t/Materials/di_deco06_2sm.mat",
        "l2-unity/Assets/Resources/Data/Textures/dion_northvillage_t/Materials/di_tent02b_2sm.mat",
        "l2-unity/Assets/Resources/Data/Textures/dion_northvillage_t/Materials/di_tent03_2s.mat",
        "l2-unity/Assets/Resources/Data/Textures/dion_punish_t/Materials/coffin_gray10_mask.mat",
        "l2-unity/Assets/Resources/Data/Textures/dion_punish_t/Materials/cut_gray01_mask.mat",
        "l2-unity/Assets/Resources/Data/Textures/dion_punish_t/Materials/hope_gray01_mask.mat",
        "l2-unity/Assets/Resources/Data/Textures/dion_punish_t/Materials/hope_gray08_side.mat",
        "l2-unity/Assets/Resources/Data/Textures/dion_punish_t/Materials/hope_gray09_mask.mat",
        "l2-unity/Assets/Resources/Data/Textures/dion_punish_t/Materials/hope_gray10_mask.mat",
        "l2-unity/Assets/Resources/Data/Textures/dion_punish_t/Materials/hope_gray11_side.mat",
        "l2-unity/Assets/Resources/Data/Textures/dion_punish_t/Materials/hope_gray12_mask.mat",
        "l2-unity/Assets/Resources/Data/Textures/dion_punish_t/Materials/hope_gray13_mask.mat",
        "l2-unity/Assets/Resources/Data/Textures/dion_punish_t/Materials/hope_gray14_mask.mat",
        "l2-unity/Assets/Resources/Data/Textures/dion_punish_t/Materials/tree_gray06_mask.mat",
        "l2-unity/Assets/Resources/Data/Textures/giran_port_t/Materials/Giran_Port_T_alpha.mat",
        "l2-unity/Assets/Resources/Data/Textures/world_bridge_t/Materials/Innadrile_bridge12m.mat",
        "l2-unity/Assets/Resources/Data/Textures/world_bridge_t/Materials/Innadrile_bridge16m.mat",
    }
)


def mat_has_albedo_texture(mat_path: Path) -> bool:
    text = mat_path.read_text(encoding="utf-8", errors="replace")
    for m in TEX_ENV_FID_RE.finditer(text):
        fid = m.group("fid")
        if fid != "0":
            return True
    return False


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


def _sway_shader_class_deco_grass_keys() -> set[tuple[str, str]]:
    """deco_grass role rows that sit on sway meshes as UE Shader slots use TreeLeafModulate2X (#2004)."""
    try:
        expectations = tree_sway.load_slot_expectations(require_mat_on_disk=False)
    except SystemExit:
        return set()
    roles = load_roles()
    out: set[tuple[str, str]] = set()
    for key, exp in expectations.items():
        if roles.get(key) == "deco_grass" and exp.family == "tree_leaf":
            out.add(key)
    return out


def check_roles(chain_guid: str) -> list[str]:
    errors: list[str] = []
    roles = load_roles()
    committed = load_committed()
    sway_deco_as_leaf = _sway_shader_class_deco_grass_keys()
    allowed_by_role = {
        k: (v | {chain_guid} if chain_guid else set(v)) for k, v in ROLE_SHADERS.items()
    }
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
        if (
            role == "static_mesh"
            and guid == STATIC_MESH
            and rel not in KNOWN_MISSING_ALBEDO_STATIC_MESH_MATS
            and not mat_has_albedo_texture(mat_path)
        ):
            errors.append(
                f"{rel} uses StaticMeshModulate2X but has no _BaseMap/_MainTex albedo assigned"
            )
    return errors


def self_test() -> None:
    assert URP_LIT in ROLE_SHADERS["static_mesh"] or URP_LIT != STATIC_MESH
    tmp = ROOT / "l2-unity/Assets/Resources/Data/Textures/field_deco_T/Materials/orcstone5.mat"
    if tmp.is_file():
        guid = mat_shader_guid(tmp)
        assert guid is not None
    print("check-world-material-modulate2x: self-test ok")


def main() -> int:
    if len(sys.argv) > 1 and sys.argv[1] == "--self-test":
        self_test()
        return 0
    chain_guid = load_chain_guid()
    ROLE_SHADERS["static_mesh"] = ROLE_SHADERS["static_mesh"] | {chain_guid}
    ROLE_SHADERS["tree_leaf"] = ROLE_SHADERS["tree_leaf"] | {chain_guid}
    errors = check_static_mesh_shader_fog_source() + check_roles(chain_guid)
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