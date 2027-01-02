#!/usr/bin/env python3
"""Rewrite committed world bare-texture .mat files off URP Lit onto Modulate2X shaders."""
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
TEXTURE_FLAGS_TSV = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/ue2-world-texture-flags.tsv"
UE2_CHAIN_META = ROOT / "l2-unity/Assets/Resources/Data/Shaders/World/L2Ue2Chain.shader.meta"

URP_LIT = "933532a4fcc9baf4fa0491de14d08ed7"
SPEEDTREE = "9920c1f1781549a46ba081a2a15a16ec"
STATIC_MESH = "6461d5134e88a394a853599c274eba57"
TREE_BARK = "a9c3e7b14f8d42c0b6e15a94d2c78f01"
WOOD_PLANK = "7c2e9a41b6d84f05a8e3c1d590b28471"
TREE_LEAF = "c4d8a2e17b5f4c93a6e0d1f284b7590a"
DECO_GRASS = "9498d48daa06c9e47be1e46e8ef081b3"
FLAME_ADD = "a1c3e5f708192a3b4c5d6e7f8091a2b3"

MIGRATE_ROLES = frozenset({"static_mesh", "tree_leaf", "deco_grass", "flame_add", "flame_glow"})

ROLE_TO_SHADER = {
    "static_mesh": STATIC_MESH,
    "tree_leaf": TREE_LEAF,
    "deco_grass": DECO_GRASS,
    "flame_add": FLAME_ADD,
}

ALLOWED_BY_ROLE = {
    "static_mesh": {STATIC_MESH, TREE_BARK, WOOD_PLANK},
    "tree_leaf": {TREE_LEAF},
    "deco_grass": {DECO_GRASS},
    "flame_add": {FLAME_ADD},
}

# Documented SpeedTree remainders; same set as check-world-material-modulate2x.py.
KNOWN_SPEEDTREE_COMMITTED_MATS = frozenset(
    {
        "l2-unity/Assets/Resources/Data/Textures/l2_ship_l01_t/Materials/oc_liner_L1_t006.mat",
        "l2-unity/Assets/Resources/Data/Textures/l2_ship_l01_t/Materials/oc_liner_L1_t008.mat",
        "l2-unity/Assets/Resources/Data/Textures/rion_orc_village_t/Materials/rion_wood02.mat",
        "l2-unity/Assets/Resources/Data/Textures/rune_village_01_t/Materials/rune_sapling.mat",
        "l2-unity/Assets/Resources/Data/Textures/schtgart_dwarf_startpoint_t/Materials/DW_fcrank_rail.mat",
    }
)

SHADER_GUID_RE = re.compile(
    r"m_Shader: \{fileID: [-]?\d+, guid: ([0-9a-f]{32}), type: 3\}"
)
BASEMAP_RE = re.compile(
    r"(- _BaseMap:\s*\n\s*m_Texture: \{fileID: \d+, guid: )([0-9a-f]{32})(, type: 3\})"
)
MAINTEX_RE = re.compile(
    r"(- _MainTex:\s*\n\s*m_Texture: \{fileID: \d+, guid: )([0-9a-f]{32})(, type: 3\})"
)


def load_ue2_chain_guid() -> str:
    for line in UE2_CHAIN_META.read_text(encoding="utf-8").splitlines():
        if line.startswith("guid: "):
            return line.split(":", 1)[1].strip()
    raise RuntimeError("no guid in " + str(UE2_CHAIN_META))


def load_texture_flags() -> dict[tuple[str, str], tuple[bool, bool, bool]]:
    flags: dict[tuple[str, str], tuple[bool, bool, bool]] = {}
    if not TEXTURE_FLAGS_TSV.is_file():
        return flags
    for line in TEXTURE_FLAGS_TSV.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        pkg, tex, bm, ba, b2 = line.split("\t")
        flags[(pkg.lower(), tex.lower())] = (bm == "1", ba == "1", b2 == "1")
    return flags


def tree_leaf_sway_material(
    name: str,
    tex_guid: str,
    sway_speed: float,
    *,
    alpha_cutout: bool = False,
    two_sided: bool = True,
) -> str:
    cull = 0 if two_sided else 2
    ds_gi = 1 if two_sided else 0
    cutoff = "0.49803922" if alpha_cutout else "0"
    alpha_clip = 1 if alpha_cutout else 0
    queue = 2450 if alpha_cutout else 3000
    render_type = "TransparentCutout" if alpha_cutout else "Transparent"
    inv_kw = "- _ALPHATEST_ON\n  - _L2TREATASTWOSIDED_ON\n  - _ZWRITE_ON" if alpha_cutout or two_sided else ""
    return f"""%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!21 &2100000
Material:
  serializedVersion: 8
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: {name}
  m_Shader: {{fileID: 4800000, guid: {TREE_LEAF}, type: 3}}
  m_Parent: {{fileID: 0}}
  m_ModifiedSerializedProperties: 0
  m_ValidKeywords: []
  m_InvalidKeywords:
  {inv_kw}
  m_LightmapFlags: 4
  m_EnableInstancingVariants: 1
  m_DoubleSidedGI: {ds_gi}
  m_CustomRenderQueue: {queue}
  stringTagMap:
    RenderType: {render_type}
  disabledShaderPasses: []
  m_LockedProperties: 
  m_SavedProperties:
    serializedVersion: 3
    m_TexEnvs:
    - _BaseMap:
        m_Texture: {{fileID: 2800000, guid: {tex_guid}, type: 3}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _MainTex:
        m_Texture: {{fileID: 2800000, guid: {tex_guid}, type: 3}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    m_Ints: []
    m_Floats:
    - _SwaySpeed: {sway_speed:g}
    - _AlphaClip: {alpha_clip}
    - _Cull: {cull}
    - _Cutoff: {cutoff}
    - _DstBlend: 0
    - _SrcBlend: 1
    - _ZWrite: 1
    m_Colors:
    - _BaseColor: {{r: 1, g: 1, b: 1, a: 1}}
  m_BuildTextureStacks: []
  m_AllowLocking: 1
"""


def opaque_modulate_material(
    name: str,
    shader_guid: str,
    tex_guid: str,
    *,
    alpha_cutout: bool = False,
    two_sided: bool = False,
) -> str:
    render_type = "TransparentCutout" if alpha_cutout else "Opaque"
    queue = 2450 if alpha_cutout else -1
    alpha_clip = 1 if alpha_cutout else 0
    cutoff = "0.49803922" if alpha_cutout else "0.5"
    cull = 0 if two_sided else 2
    ds_gi = 1 if two_sided else 0
    return f"""%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!21 &2100000
Material:
  serializedVersion: 8
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: {name}
  m_Shader: {{fileID: 4800000, guid: {shader_guid}, type: 3}}
  m_Parent: {{fileID: 0}}
  m_ModifiedSerializedProperties: 0
  m_ValidKeywords: []
  m_InvalidKeywords: []
  m_LightmapFlags: 4
  m_EnableInstancingVariants: 1
  m_DoubleSidedGI: {ds_gi}
  m_CustomRenderQueue: {queue}
  stringTagMap:
    RenderType: {render_type}
  disabledShaderPasses:
  - MOTIONVECTORS
  m_LockedProperties: 
  m_SavedProperties:
    serializedVersion: 3
    m_TexEnvs:
    - _BaseMap:
        m_Texture: {{fileID: 2800000, guid: {tex_guid}, type: 3}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    - _MainTex:
        m_Texture: {{fileID: 2800000, guid: {tex_guid}, type: 3}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    m_Ints: []
    m_Floats:
    - _AlphaClip: {alpha_clip}
    - _Cull: {cull}
    - _Cutoff: {cutoff}
    - _DstBlend: 0
    - _L2FloorMode: 0
    - _L2HasSunMask: 0
    - _L2WorldUvPerTileUu: 128
    - _SrcBlend: 1
    - _ZWrite: 1
    m_Colors:
    - _BaseColor: {{r: 1, g: 1, b: 1, a: 1}}
  m_BuildTextureStacks: []
  m_AllowLocking: 1
"""


def ue2_chain_placeholder(name: str, chain_guid: str) -> str:
    """Props-chain materials without an imported diffuse yet: Ue2Chain shell until MatBinder rebake."""
    return f"""%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!21 &2100000
Material:
  serializedVersion: 8
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_Name: {name}
  m_Shader: {{fileID: 4800000, guid: {chain_guid}, type: 3}}
  m_Parent: {{fileID: 0}}
  m_ModifiedSerializedProperties: 0
  m_ValidKeywords: []
  m_InvalidKeywords: []
  m_LightmapFlags: 4
  m_EnableInstancingVariants: 0
  m_DoubleSidedGI: 0
  m_CustomRenderQueue: 2000
  stringTagMap:
    RenderType: Opaque
  disabledShaderPasses: []
  m_LockedProperties: 
  m_SavedProperties:
    serializedVersion: 3
    m_TexEnvs:
    - _BaseMap:
        m_Texture: {{fileID: 0}}
        m_Scale: {{x: 1, y: 1}}
        m_Offset: {{x: 0, y: 0}}
    m_Ints: []
    m_Floats:
    - _AlphaClip: 0
    - _Cull: 2
    - _Cutoff: 0.5
    - _DstBlend: 0
    - _Modulate2X: 1
    - _SrcBlend: 1
    - _ZWrite: 1
    m_Colors:
    - _BaseColor: {{r: 1, g: 1, b: 1, a: 1}}
  m_BuildTextureStacks: []
  m_AllowLocking: 1
"""


def extract_texture_guid(text: str) -> str | None:
    for pat in (BASEMAP_RE, MAINTEX_RE):
        m = pat.search(text)
        if m and m.group(2) != "00000000000000000000000000000000":
            return m.group(2)
    return None


def mat_shader_guid(text: str) -> str | None:
    m = SHADER_GUID_RE.search(text)
    return m.group(1) if m else None


def load_roles() -> dict[tuple[str, str], str]:
    roles: dict[tuple[str, str], str] = {}
    for line in ROLE_TSV.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        pkg, name, role = line.split("\t", 2)
        roles[(pkg.lower(), name.lower())] = role.strip()
    return roles


def load_committed() -> list[tuple[str, str, Path]]:
    rows: list[tuple[str, str, Path]] = []
    for line in COMMITTED_TSV.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        pkg, name, asset = line.split("\t", 2)
        rows.append((pkg, name, ROOT / "l2-unity" / asset.strip().replace("\\", "/")))
    return rows


def shader_allowed(role: str, guid: str, chain_guid: str) -> bool:
    allowed = set(ALLOWED_BY_ROLE.get(role, set()))
    if role in ("static_mesh", "tree_leaf"):
        allowed.add(chain_guid)
    return guid in allowed


def main() -> int:
    dry = "--dry-run" in sys.argv
    chain_guid = load_ue2_chain_guid()
    roles = load_roles()
    tex_flags = load_texture_flags()
    sway_expectations = tree_sway.load_slot_expectations(require_mat_on_disk=False)
    migrated = skipped = failed = 0
    for pkg, name, mat_path in load_committed():
        key = (pkg.lower(), name.lower())
        role = roles.get(key)
        if role not in MIGRATE_ROLES:
            continue
        rel = mat_path.relative_to(ROOT).as_posix()
        if rel in KNOWN_SPEEDTREE_COMMITTED_MATS:
            skipped += 1
            continue
        if not mat_path.is_file():
            print("missing", mat_path, file=sys.stderr)
            failed += 1
            continue
        text = mat_path.read_text(encoding="utf-8")
        guid = mat_shader_guid(text)
        if guid is None:
            print(f"no shader guid: {mat_path}", file=sys.stderr)
            failed += 1
            continue
        exp = sway_expectations.get(key)
        on_urp = guid in (URP_LIT, SPEEDTREE)
        wrong_role_shader = not shader_allowed(role, guid, chain_guid)
        if role == "deco_grass" and exp is not None and exp.family == "tree_leaf":
            if guid != TREE_LEAF or tree_sway.read_mat_sway_speed(mat_path) is None:
                wrong_role_shader = True
        if role == "flame_glow" and guid == chain_guid:
            skipped += 1
            continue
        if role == "static_mesh" and guid == chain_guid and not extract_texture_guid(text):
            skipped += 1
            continue
        if not on_urp and not wrong_role_shader:
            skipped += 1
            continue

        tex_guid = extract_texture_guid(text)
        if tex_guid:
            bm, ba, b2 = tex_flags.get(key, (False, False, False))
            exp = sway_expectations.get(key)
            if role == "deco_grass" and exp is not None and exp.family == "tree_leaf":
                new_body = tree_leaf_sway_material(
                    mat_path.stem,
                    tex_guid,
                    exp.sway_speed,
                    alpha_cutout=(bm or ba),
                    two_sided=b2 or True,
                )
            else:
                shader_guid = ROLE_TO_SHADER[role]
                new_body = opaque_modulate_material(
                    mat_path.stem,
                    shader_guid,
                    tex_guid,
                    alpha_cutout=(bm or ba),
                    two_sided=b2,
                )
        elif role == "static_mesh" and on_urp:
            new_body = ue2_chain_placeholder(mat_path.stem, chain_guid)
        elif role == "flame_glow" and on_urp:
            new_body = ue2_chain_placeholder(mat_path.stem, chain_guid)
        else:
            print(f"no albedo guid: {mat_path}", file=sys.stderr)
            failed += 1
            continue

        if dry:
            print("would migrate", mat_path.relative_to(ROOT), "->", role)
        else:
            mat_path.write_text(new_body, encoding="utf-8")
        migrated += 1
    print(
        f"migrate-world-bare-texture-materials: migrated={migrated} skipped={skipped} failed={failed}"
        + (" (dry-run)" if dry else "")
    )
    return 1 if failed else 0


if __name__ == "__main__":
    raise SystemExit(main())