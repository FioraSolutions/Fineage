#!/usr/bin/env python3
"""NPC/monster skin materials: which textures npcgrp needs, which are missing, import them.

Runtime (ModelTable.CacheNpcs) resolves the texture list of the FIRST npcgrp row of every mesh whose
prefab is imported, through ArmorMaterialSlots -> LoadArmorMaterial
(``Data/SysTextures/<pkg>/Materials/<asset>``). A texture without that .mat is a [ModelTable] error.
The question "which textures does the NPC cache need and which are missing" has ONE definition here
(npc_texture_refs / missing_npc_materials); scripts/check-npc-material-coverage.py calls the same code.

Import (``--missing-materials``) looks every missing texture up in the umodel exports of the original
packages and writes what the Unity actor importer (L2ActorMaterialSetup) would:

  Shader / FinalBlend object -> Diffuse texture PNG + actor .mat + the object's props.txt (byte copy,
                                tools/interlude-extract/import_ue2_props.py layout)
  plain Texture object       -> PNG + actor .mat (cutout only by the naming rule, like the importer)
  anything else (TexEnvMap, Combiner, ...) or not in the original -> reported, nothing written.

Cutout is decided exactly like L2Ue2ShaderProps.Analyze / L2ActorMaterialSetup.Resolve: props with
AlphaTest=true or a non-None Opacity -> cutout with _Cutoff = AlphaRef/255; props otherwise -> opaque;
no props -> NamingImpliesCutout.

  python3 tools/interlude/import_npc_materials.py --missing-materials \
      --export ~/Projects/Fineage/.work/monster-export --export ~/Projects/Fineage/.work/npc-export
"""
from __future__ import annotations

import argparse
import importlib.util
import re
import shutil
import struct
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
RES = REPO / "l2-unity/Assets/Resources"
SYS = RES / "Data/SysTextures"
ANIM = RES / "Data/Animations"
NPCGRP = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Npcgrp_Classic.txt"
MESH_FOLDERS = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/ImportedMeshFolders.tsv"

# Existing actor-shader materials in the repo: the opaque and the cutout shape the Unity importer writes.
OPAQUE_TEMPLATE = SYS / "LineageMonstersTex/Materials/angel_t00.mat"
CUTOUT_TEMPLATE = SYS / "LineageMonstersTex/Materials/angel_t01.mat"
PNG_META_TEMPLATE = SYS / "LineageMonstersTex/angel_t00.png.meta"
MAT_META_TEMPLATE = SYS / "LineageMonstersTex/Materials/angel_t00.mat.meta"
MATERIAL_CLASSES = ("Shader", "FinalBlend")
UNSUPPORTED_CLASSES = ("TexEnvMap", "Combiner", "TexPanner", "TexRotator", "TexScaler", "TexOscillator")


def _load(name: str, rel: str):
    spec = importlib.util.spec_from_file_location(name, REPO / rel)
    mod = importlib.util.module_from_spec(spec)
    sys.modules[name] = mod
    spec.loader.exec_module(mod)
    return mod


def mesh_folders(path: Path = MESH_FOLDERS) -> dict[str, list[str]]:
    """ImportedMeshFolders.tsv: ukx package (lower) -> Animations/ folders."""
    out: dict[str, list[str]] = {}
    for line in path.read_text(encoding="utf-8-sig").splitlines()[1:]:
        cells = line.split("\t")
        if len(cells) >= 2 and cells[0]:
            out.setdefault(cells[0].lower(), []).append(cells[1])
    return out


def prefab_index(anim_root: Path = ANIM) -> set[tuple[str, str]]:
    """(folder lower, asset lower) of every Animations/<folder>/<asset>/*.prefab named like the asset."""
    have: set[tuple[str, str]] = set()
    for p in anim_root.glob("*/*/*.prefab"):
        if p.stem.lower() == p.parent.name.lower():
            have.add((p.parent.parent.name.lower(), p.parent.name.lower()))
    return have


def npc_texture_refs(npcgrp: Path = NPCGRP, folders: Path = MESH_FOLDERS, anim_root: Path = ANIM) -> dict[str, str]:
    """texture ref -> first npc id, for what CacheNpcs resolves: first row per loadable mesh."""
    mf = mesh_folders(folders)
    prefabs = prefab_index(anim_root)
    seen: set[str] = set()
    refs: dict[str, str] = {}
    for line in npcgrp.read_text(encoding="utf-8-sig").splitlines():
        m = re.search(r"mesh_name=\[([^\]]+)\]", line)
        if not m:
            continue
        mesh = m.group(1)
        if mesh in seen:
            continue
        pkg, _, asset = mesh.partition(".")
        if not any((f.lower(), asset.lower()) in prefabs for f in mf.get(pkg.lower(), [])):
            continue
        seen.add(mesh)
        tex = re.search(r"texture_name=\{(.*?)\}\t", line)
        nid = re.search(r"npc_id=(\d+)", line)
        if not tex or not nid:
            continue
        for ref in re.findall(r"\[([^\]]+)\]", tex.group(1)):
            if ref.lower() != "none":
                refs.setdefault(ref, nid.group(1))
    return refs


def split_ref(ref: str) -> tuple[str, str]:
    """SysTextureKey.TrySplit: package = first segment, asset = last."""
    return ref.split(".", 1)[0], ref.rsplit(".", 1)[-1]


def sys_folder(package: str, sys_root: Path = SYS) -> Path | None:
    """The SysTextures folder LoadArmorMaterial reaches for a package (case and NPCs/Npcs insensitive)."""
    want = package.lower()
    if not sys_root.is_dir():
        return None
    for child in sys_root.iterdir():
        if child.is_dir() and child.name.lower() == want:
            return child
    return None


def has_material(ref: str, sys_root: Path = SYS) -> bool:
    package, asset = split_ref(ref)
    folder = sys_folder(package, sys_root)
    if folder is None:
        return False
    low = asset.lower() + ".mat"
    for sub in (folder / "Materials", folder):
        if sub.is_dir() and any(p.name.lower() == low for p in sub.iterdir()):
            return True
    return False


def missing_npc_materials(npcgrp: Path = NPCGRP, folders: Path = MESH_FOLDERS,
                          anim_root: Path = ANIM, sys_root: Path = SYS) -> dict[str, str]:
    return {r: n for r, n in npc_texture_refs(npcgrp, folders, anim_root).items() if not has_material(r, sys_root)}


# ---------------------------------------------------------------- import

def naming_implies_cutout(name: str) -> bool:
    """L2ActorMaterialSetup.NamingImpliesCutout."""
    n = name.lower()
    return (n.endswith(("_t01", "_t02", "_t03")) or "_t00_h" in n or "_m00_ah" in n or "_m00_bh" in n
            or n.endswith(("_ah", "_bh")) or "_wand" in n or "_wing" in n)


MASKED_TABLE = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/ue2-texture-masked.tsv"


_OPAQUE_SPECULAR_SHADERS: set[str] | None = None


def original_opaque_specular_shader(name: str) -> bool:
    """L2ActorMaterialSetup.IsOriginalOpaqueSpecularShader: opaque UE2 Shader with SpecularityMask (#2499)."""
    global _OPAQUE_SPECULAR_SHADERS
    if _OPAQUE_SPECULAR_SHADERS is None:
        table = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/ue2-shader-opaque-specular.tsv"
        _OPAQUE_SPECULAR_SHADERS = set()
        if table.exists():
            for line in table.read_text(encoding="utf-8").splitlines():
                cells = line.split("\t")
                if len(cells) >= 2 and cells[0] != "package":
                    _OPAQUE_SPECULAR_SHADERS.add(cells[1].strip().lower())
    return name.lower() in _OPAQUE_SPECULAR_SHADERS


def original_texture_masked(name: str) -> bool:
    """L2ActorMaterialSetup.IsOriginalMaskedTexture: plain UE2 Texture with bMasked."""
    if not MASKED_TABLE.exists():
        return False
    low = name.lower()
    for line in MASKED_TABLE.read_text().splitlines()[1:]:
        cells = line.split("	")
        if len(cells) >= 2 and cells[1].strip().lower() == low:
            return True
    return False


def props_cutout(text: str) -> tuple[bool, int]:
    """(cutout, alphaRef) from a props dump, as L2Ue2ShaderProps.Analyze."""
    alpha = bool(re.search(r"^\s*b?AlphaTest\s*=\s*true", text, re.M))
    opacity = bool(re.search(r"^\s*Opacity\s*=\s*\w+'", text, re.M))
    ref = re.search(r"^\s*AlphaRef\s*=\s*(\d+)", text, re.M)
    return alpha or opacity, int(ref.group(1)) if ref else 128


def float32_text(value: float) -> str:
    """Shortest decimal that round-trips as float32 (how Unity writes material floats)."""
    f32 = struct.unpack("<f", struct.pack("<f", value))[0]
    for digits in range(1, 10):
        s = f"{f32:.{digits}g}"
        if struct.unpack("<f", struct.pack("<f", float(s)))[0] == f32:
            return s
    return repr(f32)


def find_object(exports: list[Path], package: str, name: str):
    """(class, export package dir, object name as exported) of the original object, or None."""
    low = name.lower()
    for root in exports:
        for pkg_dir in sorted(p for p in root.iterdir() if p.is_dir() and p.name.lower() == package.lower()):
            for cls in MATERIAL_CLASSES + UNSUPPORTED_CLASSES + ("Texture",):
                cdir = pkg_dir / cls
                if not cdir.is_dir():
                    continue
                for f in cdir.iterdir():
                    if f.suffix not in (".mat", ".png"):
                        continue
                    if f.stem.lower() == low:
                        return cls, pkg_dir, f.stem
    return None


def diffuse_of(mat_file: Path) -> str | None:
    for line in mat_file.read_text(errors="replace").splitlines():
        if line.startswith("Diffuse="):
            return line.split("=", 1)[1].strip() or None
    return None


def write_png(pkg_dir: Path, folder: Path, diffuse: str, armor) -> str:
    """Place <diffuse>.png under the SysTextures folder; guid of the (new or existing) PNG."""
    for existing in folder.glob("*.png"):
        if existing.stem.lower() == diffuse.lower():
            m = re.search(r"^guid: ([0-9a-f]{32})$", (folder / (existing.name + ".meta")).read_text(), re.M)
            if not m:
                raise SystemExit(f"ERROR {existing}: png has no .meta guid")
            return m.group(1)
    g = armor.import_texture(pkg_dir / "Texture", diffuse, folder.name, PNG_META_TEMPLATE)
    if g is None:
        raise SystemExit(f"ERROR texture '{diffuse}' named by a material is not in {pkg_dir}/Texture")
    return g


def write_material(name: str, folder: Path, png_guid: str, cutout: bool, cutoff: float, armor) -> None:
    template = CUTOUT_TEMPLATE if cutout else OPAQUE_TEMPLATE
    text = template.read_text()
    tex_guid = re.search(r"_BaseMap:\n\s+m_Texture: \{fileID: 2800000, guid: ([0-9a-f]{32})", text).group(1)
    text = re.sub(r"m_Name: .*", f"m_Name: {name}", text, count=1).replace(tex_guid, png_guid)
    if cutout:
        text = re.sub(r"(- _Cutoff: ).*", lambda m: m.group(1) + float32_text(cutoff), text)
    out = folder / "Materials"
    out.mkdir(exist_ok=True)
    (out / f"{name}.mat").write_text(text)
    (out / f"{name}.mat.meta").write_text(armor.strip_guid(MAT_META_TEMPLATE.read_text(), armor.guid()))


def place_props(src: Path, package: str, name: str) -> None:
    props = _load("import_ue2_props", "tools/interlude-extract/import_ue2_props.py")
    folder = props.repo_folder("SysTextures", package)
    dest = folder / props.canonical_rel("SysTextures", Path(src.name))
    dest = dest.with_name(name + props.SUFFIX)
    if dest.exists():
        if dest.read_bytes() != src.read_bytes():
            raise SystemExit(f"ERROR {dest}: committed props differ from the export")
        return
    shutil.copy2(src, dest)
    props.clone_meta(dest, props.META_TEMPLATE)


def import_missing(exports: list[Path], check: bool) -> int:
    armor = _load("import_race_armor", "tools/interlude/import_race_armor.py")
    missing = missing_npc_materials()
    print(f"{len(missing)} npc texture(s) without a material")
    problems = 0
    for ref, nid in sorted(missing.items()):
        package, name = split_ref(ref)
        folder = sys_folder(package)
        found = find_object(exports, package, name)
        if folder is None:
            print(f"ERROR {ref} (npc {nid}): no SysTextures/{package} folder; a new package needs its own decision")
            problems += 1
        elif found is None:
            print(f"ABSENT {ref} (npc {nid}): not in the original package; list it in "
                  "Docs/manifests/npc-textures-absent-in-original.txt")
        elif found[0] in UNSUPPORTED_CLASSES:
            print(f"UNSUPPORTED {ref} (npc {nid}): original object is a {found[0]}; needs material-chain support")
            problems += 1
        elif check:
            print(f"WOULD import {ref} (npc {nid}) from {found[0]}")
        else:
            cls, pkg_dir, stem = found
            props_file = pkg_dir / cls / f"{stem}.props.txt"
            if cls in MATERIAL_CLASSES:
                diffuse = diffuse_of(pkg_dir / cls / f"{stem}.mat")
                if not diffuse:
                    print(f"ERROR {ref}: {cls} object has no Diffuse")
                    problems += 1
                    continue
                cutout, ref_val = props_cutout(props_file.read_text(errors="replace"))
            else:
                diffuse = stem
                # Opaque UE2 SpecularityMask shaders must never be cutout (#2499); plain Texture checks bMasked (#2335).
                cutout = False if original_opaque_specular_shader(name) else (naming_implies_cutout(name) or original_texture_masked(name))
                ref_val = 127
            png_guid = write_png(pkg_dir, folder, diffuse, armor)
            write_material(name, folder, png_guid, cutout, ref_val / 255.0 if cls in MATERIAL_CLASSES else 0.498039216, armor)
            if cls in MATERIAL_CLASSES:
                place_props(props_file, package, stem)
            print(f"imported {ref} (npc {nid}) from {cls}, diffuse {diffuse}, {'cutout' if cutout else 'opaque'}")
    return 1 if problems else 0


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--missing-materials", action="store_true", required=True)
    ap.add_argument("--export", action="append", type=Path, required=True,
                    help="umodel export root (<root>/<package>/<Class>/<Name>.*); repeatable")
    ap.add_argument("--check", action="store_true", help="report only")
    args = ap.parse_args()
    return import_missing([e.expanduser() for e in args.export], args.check)


if __name__ == "__main__":
    sys.exit(main())
