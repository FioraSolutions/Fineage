#!/usr/bin/env python3
"""Rewrite committed world bare-texture .mat files off URP Lit onto Modulate2X shaders."""
from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ROLE_TSV = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/staticmesh-material-shader-role.tsv"
COMMITTED_TSV = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/staticmesh-material-committed-mat.tsv"
TEXTURE_FLAGS_TSV = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/ue2-world-texture-flags.tsv"

URP_LIT = "933532a4fcc9baf4fa0491de14d08ed7"
SPEEDTREE = "9920c1f1781549a46ba081a2a15a16ec"
STATIC_MESH = "6461d5134e88a394a853599c274eba57"
TREE_LEAF = "c4d8a2e17b5f4c93a6e0d1f284b7590a"
DECO_GRASS = "9498d48daa06c9e47be1e46e8ef081b3"

ROLE_TO_SHADER = {
    "static_mesh": STATIC_MESH,
    "tree_leaf": TREE_LEAF,
    "deco_grass": DECO_GRASS,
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

BASEMAP_RE = re.compile(
    r"(- _BaseMap:\s*\n\s*m_Texture: \{fileID: \d+, guid: )([0-9a-f]{32})(, type: 3\})"
)
MAINTEX_RE = re.compile(
    r"(- _MainTex:\s*\n\s*m_Texture: \{fileID: \d+, guid: )([0-9a-f]{32})(, type: 3\})"
)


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


def opaque_static_mesh_material(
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


def extract_texture_guid(text: str) -> str | None:
    for pat in (BASEMAP_RE, MAINTEX_RE):
        m = pat.search(text)
        if m and m.group(2) != "00000000000000000000000000000000":
            return m.group(2)
    return None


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


def main() -> int:
    dry = "--dry-run" in sys.argv
    roles = load_roles()
    tex_flags = load_texture_flags()
    migrated = skipped = failed = 0
    for pkg, name, mat_path in load_committed():
        key = (pkg.lower(), name.lower())
        role = roles.get(key)
        if role != "static_mesh":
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
        needs_migrate = URP_LIT in text or SPEEDTREE in text
        if not needs_migrate:
            skipped += 1
            continue
        tex_guid = extract_texture_guid(text)
        if not tex_guid:
            print(f"no albedo guid: {mat_path}", file=sys.stderr)
            failed += 1
            continue
        shader_guid = ROLE_TO_SHADER[role]
        bm, ba, b2 = tex_flags.get(key, (False, False, False))
        new_body = opaque_static_mesh_material(mat_path.stem, shader_guid, tex_guid, alpha_cutout=(bm or ba), two_sided=b2)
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