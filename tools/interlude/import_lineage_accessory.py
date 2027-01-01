#!/usr/bin/env python3
"""Import umodel-exported LineageAccessory (FBX) and LineageAccessoryTex into Unity Resources.

Meshes load at ``Resources/Data/Animations/LineageAccessory/<asset>.prefab`` (see
``AbstractCache.LoadArmorModel``). Textures/materials load under ``SysTextures/LineageAccessoryTex``.

Usage:
  # After tools/interlude/export_lineage_accessory.sh and Blender PSKX->FBX:
  python3 tools/interlude/import_lineage_accessory.py \\
      --fbx-dir .work/accessory-export-2705 \\
      --tex-root .work/accessory-export-2705 \\
      --armorgrp l2-unity/Assets/StreamingAssets/Data/Meta/Armorgrp_interlude.txt \\
      --batch Docs/manifests/lineage-accessory-import-batch-2705.txt

Never overwrites existing assets unless --overwrite-prefabs / --overwrite-textures.
"""
from __future__ import annotations

import argparse
import importlib.util
import re
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(REPO / "tools" / "interlude"))

# Load shared helpers from race-armour importer without turning it into a package.
_spec = importlib.util.spec_from_file_location(
    "import_race_armor", REPO / "tools/interlude/import_race_armor.py"
)
_ir = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(_ir)

ANIM_ROOT = _ir.ANIM_ROOT
TEX_ROOT = _ir.TEX_ROOT
MESH_PKG = "LineageAccessory"
TEX_PKG = "LineageAccessoryTex"

make_fbx_meta = _ir.make_fbx_meta
guid = _ir.guid
import_texture = _ir.import_texture
import_material = _ir.import_material
normalize_asset = _ir.normalize_asset
race_from_asset = _ir.race_from_asset
shader_diffuse = _ir.shader_diffuse

_ALPHA_TEX_HINTS = (
    "cat_ear",
    "rabbit_ear",
    "racoon_ear",
    "glasses",
    "eye_bandage",
    "hairpin",
    "one_eye",
    "outlaw_eyepatch",
    "half_face",
    "full_mask",
    "black_feather_mask",
    "black_half_mask",
    "worldcup_mask",
    "butterfly_hearpin",
)


def canonical_mesh_asset(leaf: str) -> str:
    race = race_from_asset(leaf)
    if race is None:
        return leaf
    return normalize_asset(leaf, race)


def make_accessory_prefab(asset: str, fbx_guid: str, overwrite: bool = False) -> bool:
    """Prefab YAML beside the mesh package (not under race subfolders)."""
    dest = ANIM_ROOT / MESH_PKG / f"{asset}.prefab"
    if dest.exists() and not overwrite:
        return False
    meta = dest.with_suffix(".prefab.meta")
    g = guid()
    outer_go = _ir.file_id()
    outer_tr = _ir.file_id()
    inner_tr = _ir.file_id()
    prefab_inst = _ir.file_id()
    text = f"""%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!1 &{outer_go}
GameObject:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  serializedVersion: 6
  m_Component:
  - component: {{fileID: {outer_tr}}}
  m_Layer: 6
  m_Name: {asset}
  m_TagString: User
  m_Icon: {{fileID: 0}}
  m_NavMeshLayer: 0
  m_StaticEditorFlags: 0
  m_IsActive: 1
--- !u!4 &{outer_tr}
Transform:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: {outer_go}}}
  serializedVersion: 2
  m_LocalRotation: {{x: 0, y: 0, z: 0, w: 1}}
  m_LocalPosition: {{x: 0, y: 0, z: 0}}
  m_LocalScale: {{x: 1, y: 1, z: 1}}
  m_ConstrainProportionsScale: 0
  m_Children:
  - {{fileID: {inner_tr}}}
  m_Father: {{fileID: 0}}
  m_LocalEulerAnglesHint: {{x: 0, y: 0, z: 0}}
--- !u!1001 &{prefab_inst}
PrefabInstance:
  m_ObjectHideFlags: 0
  serializedVersion: 2
  m_Modification:
    serializedVersion: 3
    m_TransformParent: {{fileID: {outer_tr}}}
    m_Modifications:
    - target: {{fileID: -8679921383154817045, guid: {fbx_guid}, type: 3}}
      propertyPath: m_LocalPosition.x
      value: 0
      objectReference: {{fileID: 0}}
    - target: {{fileID: -8679921383154817045, guid: {fbx_guid}, type: 3}}
      propertyPath: m_LocalPosition.y
      value: 0
      objectReference: {{fileID: 0}}
    - target: {{fileID: -8679921383154817045, guid: {fbx_guid}, type: 3}}
      propertyPath: m_LocalPosition.z
      value: 0
      objectReference: {{fileID: 0}}
    - target: {{fileID: -8679921383154817045, guid: {fbx_guid}, type: 3}}
      propertyPath: m_LocalRotation.w
      value: 1
      objectReference: {{fileID: 0}}
    - target: {{fileID: -8679921383154817045, guid: {fbx_guid}, type: 3}}
      propertyPath: m_LocalRotation.x
      value: 0
      objectReference: {{fileID: 0}}
    - target: {{fileID: -8679921383154817045, guid: {fbx_guid}, type: 3}}
      propertyPath: m_LocalRotation.y
      value: 0
      objectReference: {{fileID: 0}}
    - target: {{fileID: -8679921383154817045, guid: {fbx_guid}, type: 3}}
      propertyPath: m_LocalRotation.z
      value: 0
      objectReference: {{fileID: 0}}
    - target: {{fileID: 919132149155446097, guid: {fbx_guid}, type: 3}}
      propertyPath: m_Name
      value: {asset}
      objectReference: {{fileID: 0}}
    m_RemovedComponents: []
    m_RemovedGameObjects: []
    m_AddedGameObjects: []
    m_AddedComponents: []
  m_SourcePrefab: {{fileID: 100100000, guid: {fbx_guid}, type: 3}}
--- !u!4 &{inner_tr} stripped
Transform:
  m_CorrespondingSourceObject: {{fileID: -8679921383154817045, guid: {fbx_guid}, type: 3}}
  m_PrefabInstance: {{fileID: {prefab_inst}}}
  m_PrefabAsset: {{fileID: 0}}
"""
    dest.parent.mkdir(parents=True, exist_ok=True)
    dest.write_text(text)
    meta.write_text(
        "fileFormatVersion: 2\n"
        f"guid: {g}\n"
        "PrefabImporter:\n"
        "  externalObjects: {}\n"
        "  userData: \n"
        "  assetBundleName: \n"
        "  assetBundleVariant: \n"
    )
    return True


def pick_fbx_meta_template() -> Path:
    p = ANIM_ROOT / "Fighter/MFighter/Models/MFighter_m001_m00_ah.fbx.meta"
    if not p.exists():
        raise FileNotFoundError(f"missing FBX meta template {p}")
    return p


def pick_material_templates() -> tuple[tuple[Path, Path, Path], tuple[Path, Path, Path], str, str]:
    """Opaque (party masks, circlets) and alpha-tested (ears, glasses) material templates."""
    opaque_mat = TEX_ROOT / "LineageWeaponsTex/Materials/wooden_arrow_t00_et.mat"
    opaque_png_meta = TEX_ROOT / "LineageWeaponsTex/wooden_arrow_t00_et.png.meta"
    alpha_mat = TEX_ROOT / "MFighter/Materials/MFighter_m001_t00_m00_ah.mat"
    alpha_png_meta = TEX_ROOT / "MFighter/MFighter_m001_t00_m00_ah_ori.png.meta"
    for path in (opaque_mat, opaque_mat.with_suffix(".mat.meta"), opaque_png_meta, alpha_mat, alpha_mat.with_suffix(".mat.meta"), alpha_png_meta):
        if not path.exists():
            raise FileNotFoundError(f"material template missing: {path}")
    og = re.search(r"^guid: ([0-9a-f]{32})$", opaque_png_meta.read_text(), re.M).group(1)
    ag = re.search(r"^guid: ([0-9a-f]{32})$", alpha_png_meta.read_text(), re.M).group(1)
    return (
        (opaque_mat, opaque_mat.with_suffix(".mat.meta"), opaque_png_meta),
        (alpha_mat, alpha_mat.with_suffix(".mat.meta"), alpha_png_meta),
        og,
        ag,
    )


def uses_alpha_material(tex_name: str) -> bool:
    low = tex_name.lower()
    return any(h in low for h in _ALPHA_TEX_HINTS)


def parse_batch_manifest(path: Path) -> list[str]:
    subs: list[str] = []
    for raw in path.read_text(encoding="utf-8").splitlines():
        line = raw.split("#", 1)[0].strip().lower()
        if line:
            subs.append(line)
    return subs


def parse_absent_mesh_list(path: Path | None) -> set[str]:
    if path is None:
        return set()
    absent: set[str] = set()
    for raw in path.read_text(encoding="utf-8").splitlines():
        line = raw.split("#", 1)[0].strip()
        if line:
            absent.add(canonical_mesh_asset(line))
    return absent


def accessory_armorgrp_entries(
    armorgrp_path: Path,
    mesh_substrings: list[str] | None,
) -> dict[str, set[str]]:
    """Canonical mesh asset -> set of LineageAccessoryTex texture asset names."""
    lines = armorgrp_path.read_text(encoding="utf-8-sig", errors="replace").splitlines()
    header = lines[0].split("\t")
    pairs: list[tuple[int, int | None]] = []
    for i, h in enumerate(header):
        m = re.match(
            r"(m_Elf|f_Elf|m_DarkElf|f_DarkElf|m_Dorf|f_Dorf|m_HumnFigh|f_HumnFigh|m_HumnMyst|f_HumnMyst|m_OrcFigh|f_OrcFigh|m_OrcMage|f_OrcMage)_m\[(\d)\]$",
            h,
        )
        if not m:
            continue
        tcol = header.index(f"{m.group(1)}_t[{m.group(2)}]") if f"{m.group(1)}_t[{m.group(2)}]" in header else None
        pairs.append((i, tcol))

    out: dict[str, set[str]] = {}
    for line in lines[1:]:
        cols = line.split("\t")
        for mi, ti in pairs:
            if mi >= len(cols):
                continue
            ref = cols[mi].strip()
            if not ref or "lineageaccessory." not in ref.lower():
                continue
            leaf = ref.split(".", 1)[-1]
            asset = canonical_mesh_asset(leaf)
            if mesh_substrings:
                low = asset.lower()
                if not any(s in low for s in mesh_substrings):
                    continue
            tex_name = None
            if ti is not None and ti < len(cols):
                tex_ref = cols[ti].strip()
                if tex_ref and "." in tex_ref and "lineageaccessorytex" in tex_ref.lower():
                    tex_name = tex_ref.split(".", 1)[-1]
            out.setdefault(asset, set())
            if tex_name:
                out[asset].add(tex_name)
    return out


def accessory_texture_refs(armorgrp_path: Path) -> dict[str, str]:
    """All LineageAccessoryTex textures referenced by armorgrp -> 'accessory' tag."""
    lines = armorgrp_path.read_text(encoding="utf-8-sig", errors="replace").splitlines()
    header = lines[0].split("\t")
    tex_cols = [i for i, h in enumerate(header) if re.search(r"_t\[\d+\]$", h)]
    refs: dict[str, str] = {}
    for line in lines[1:]:
        cells = line.split("\t")
        for i in tex_cols:
            if i >= len(cells):
                continue
            ref = cells[i].strip()
            if not ref or ref.lower() == "none" or "." not in ref:
                continue
            package, asset = ref.split(".", 1)[0], ref.rsplit(".", 1)[-1]
            if package.lower() != "lineageaccessorytex":
                continue
            refs[asset] = "accessory"
    return refs


def missing_accessory_materials(armorgrp_path: Path) -> dict[str, str]:
    mats_dir = TEX_ROOT / TEX_PKG / "Materials"
    stems = {p.stem.lower() for p in mats_dir.glob("*.mat")} if mats_dir.exists() else set()
    missing: dict[str, str] = {}
    for asset in sorted(accessory_texture_refs(armorgrp_path)):
        if asset.lower() not in stems:
            missing[asset] = TEX_PKG
    return missing


def find_mesh_export(fbx_dir: Path, name: str) -> Path | None:
    """Prefer converted .fbx; match umodel race-prefix casing (MFighter vs Mfighter)."""
    want = name.lower()
    suffix = name.split("_", 1)[-1] if "_" in name else name
    found: list[Path] = []
    for ext in (".fbx", ".psk", ".pskx"):
        for path in fbx_dir.rglob(f"*{suffix}{ext}"):
            if path.stem.lower() == want:
                found.append(path)
    if not found:
        return None
    found.sort(key=lambda p: (0 if p.suffix.lower() == ".fbx" else 1, str(p)))
    return found[0]


def leaf_uncased_variants(name: str) -> str:
    """Armorgrp uses Mfighter_; umodel export may use MFighter_ or mfighter_."""
    race = race_from_asset(name)
    if race is None:
        return name
    suffix = name.split("_", 1)[-1]
    return f"{race}_{suffix}"


def ensure_folder_metas() -> None:
    for folder in (
        ANIM_ROOT / MESH_PKG,
        ANIM_ROOT / MESH_PKG / "Models",
        TEX_ROOT / TEX_PKG,
        TEX_ROOT / TEX_PKG / "Materials",
    ):
        folder.mkdir(parents=True, exist_ok=True)
        meta = folder.with_name(folder.name + ".meta")
        if meta.exists():
            continue
        meta.write_text(
            "fileFormatVersion: 2\n"
            f"guid: {guid()}\n"
            "folderAsset: yes\n"
            "DefaultImporter:\n"
            "  externalObjects: {}\n"
            "  userData: \n"
            "  assetBundleName: \n"
            "  assetBundleVariant: \n"
        )


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--fbx-dir", required=True)
    ap.add_argument("--tex-root", required=True)
    ap.add_argument("--armorgrp", type=Path, required=True)
    ap.add_argument("--batch", type=Path, help="Manifest of mesh-name substrings (see Docs/manifests/...)")
    ap.add_argument(
        "--absent-mesh-list",
        type=Path,
        help="Canonical mesh assets absent from retail ukx (skip import, do not fail batch)",
    )
    ap.add_argument("--shader-root", help="umodel Shader/*.mat exports beside textures")
    ap.add_argument("--dry-run", action="store_true")
    ap.add_argument("--overwrite-prefabs", action="store_true")
    ap.add_argument("--list-missing-materials", action="store_true")
    args = ap.parse_args()

    if args.list_missing_materials:
        missing = missing_accessory_materials(args.armorgrp)
        print(f"{len(accessory_texture_refs(args.armorgrp))} accessory textures in armorgrp, {len(missing)} without .mat")
        for name in sorted(missing):
            print("  " + name)
        return 0

    subs = parse_batch_manifest(args.batch) if args.batch else None
    absent_meshes = parse_absent_mesh_list(args.absent_mesh_list)
    entries = accessory_armorgrp_entries(args.armorgrp, subs)
    if absent_meshes:
        entries = {k: v for k, v in entries.items() if k not in absent_meshes}
    if not entries:
        print("no LineageAccessory meshes matched", file=sys.stderr)
        return 1

    fbx_dir = Path(args.fbx_dir)
    tex_root = Path(args.tex_root)
    shader_root = Path(args.shader_root) if args.shader_root else None
    if shader_root is None:
        auto_shader = tex_root / "LineageAccessoryTex" / "Shader"
        if auto_shader.is_dir():
            shader_root = auto_shader

    fbx_meta_t = pick_fbx_meta_template()
    opaque_tpl, alpha_tpl, opaque_png_guid, alpha_png_guid = pick_material_templates()

    ensure_folder_metas()

    stats = {"fbx": 0, "prefab": 0, "png": 0, "mat": 0, "no_fbx": 0}
    if args.dry_run:
        for asset in sorted(entries):
            print(asset, sorted(entries[asset]), find_mesh_export(fbx_dir, asset))
        print(len(entries), "meshes")
        return 0

    import shutil

    for asset in sorted(entries):
        mesh_src = find_mesh_export(fbx_dir, asset)
        if mesh_src is None:
            stats["no_fbx"] += 1
            print("missing mesh export:", asset)
            continue
        if mesh_src.suffix.lower() != ".fbx":
            fbx_candidate = mesh_src.with_suffix(".fbx")
            if fbx_candidate.is_file():
                mesh_src = fbx_candidate
            else:
                stats["no_fbx"] += 1
                print("missing fbx (run pskx_to_fbx_batch):", asset)
                continue

        fbx_src = mesh_src
        fbx_dest = ANIM_ROOT / MESH_PKG / "Models" / f"{asset}.fbx"
        fbx_meta = fbx_dest.with_suffix(".fbx.meta")
        if not fbx_dest.exists():
            fbx_dest.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(fbx_src, fbx_dest)
            make_fbx_meta(fbx_meta, fbx_meta_t)
            stats["fbx"] += 1
        elif not fbx_meta.exists():
            make_fbx_meta(fbx_meta, fbx_meta_t)
        fbx_guid = re.search(r"^guid: ([0-9a-f]{32})$", fbx_meta.read_text(), re.M).group(1)

        if make_accessory_prefab(asset, fbx_guid, args.overwrite_prefabs):
            stats["prefab"] += 1

        for tex_name in sorted(entries[asset]):
            if uses_alpha_material(tex_name):
                mat_t, mat_meta_t, png_meta_t = alpha_tpl
                template_png_guid = alpha_png_guid
            else:
                mat_t, mat_meta_t, png_meta_t = opaque_tpl
                template_png_guid = opaque_png_guid
            g = import_texture(tex_root, tex_name, TEX_PKG, png_meta_t, shader_root)
            if g is None:
                print("missing texture:", tex_name)
                continue
            stats["png"] += 1
            if import_material(tex_name, TEX_PKG, g, mat_t, mat_meta_t, template_png_guid):
                stats["mat"] += 1

    print("stats:", stats, "meshes:", len(entries))
    return 0 if stats["no_fbx"] == 0 else 2


if __name__ == "__main__":
    sys.exit(main())