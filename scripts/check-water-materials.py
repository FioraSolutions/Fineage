#!/usr/bin/env python3
"""Fail CI when an original water material stops rendering through L2/World/Water*.

Regression #2014: `FX_E_T/Shader/WaterShader01.mat` shipped with Unity's default
shader for the imported texture (SpeedTree8_PBRLit). `L2Ue2MaterialChain` refuses
to retarget `L2/World/Water*` materials, so nothing ever replaced it and the sea
drew as one flat colour while the water shader sat unused.

The guard is structural, not per-file: every material whose name is one of the
original water Shader/FinalBlend chains must reference a shader in the
`L2/World/Water*` family, and every surface under a map's `L2WaterVolumes` must
use such a material. A water chain material bound to anything else is a red build.

Run with --fix to rebind the water materials from their committed props via
`L2WaterMaterial` semantics (shader + slots + UV/pan parameters).
"""
from __future__ import annotations

import re
import struct
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "l2-unity/Assets"
SHARED = ASSETS / "Scripts/Fineage.Game/Rendering/L2Ue2ChainMaterialBind.cs"
WATER_BIND = ASSETS / "Scripts/Fineage.Game/Rendering/L2WaterMaterial.cs"
SHADER = ASSETS / "Resources/Data/Shaders/World/L2WaterModulate2X.shader"
HEADER = ASSETS / "Resources/Data/Shaders/World/L2WaterCommon.hlsl"
PROPS_INDEX = (
    ASSETS / "StreamingAssets/Data/Meta/Materials/ue2-props-index.tsv"
)
SHADER_GUID = "a1f6c8e24b7d4e90c3a5d8f172b40691"
WATER_PREFIX = "L2/World/Water"

# Original water Shader/FinalBlend basenames (see L2WaterMaterial.KnownWaterMaterials).
WATER_MATERIALS = {
    "WaterShader01",
    "WaterShaderPan01",
    "WaterFinal",
    "ssq_water_01sh",
    "elf_water_01sh",
    "evil_fallwater_sh",
    "z_water01",
    "interior_b_orc_water01_op",
}

SHADER_REF = re.compile(r"m_Shader: \{fileID: -?\d+, guid: ([0-9a-f]{32})")
GUID_IN_META = re.compile(r"^guid: ([0-9a-f]{32})", re.MULTILINE)


def fail(messages: list[str]) -> int:
    for message in messages:
        print("water-materials: " + message, file=sys.stderr)
    return 1


def shader_guids() -> dict[str, str]:
    """guid -> shader name, from every `.shader`/`.shadergraph` meta in Assets."""
    names: dict[str, str] = {}
    for meta in ASSETS.rglob("*.shader.meta"):
        match = GUID_IN_META.search(meta.read_text(encoding="utf-8", errors="replace"))
        if match:
            names[match.group(1)] = meta.name[: -len(".meta")]
    for meta in ASSETS.rglob("*.shadergraph.meta"):
        match = GUID_IN_META.search(meta.read_text(encoding="utf-8", errors="replace"))
        if match:
            names[match.group(1)] = meta.name[: -len(".meta")]
    return names


def shader_name_by_guid() -> dict[str, str]:
    """guid -> declared shader name for the project and the URP package cache.

    A water material bound to a package shader must be reported by name (that is
    how #2014 read: "SpeedTree8_PBRLit"), not by raw guid. CI has no Library, so
    the package shaders that actually appear in the tree are also mapped from
    their known guids.
    """
    names: dict[str, str] = {}
    for shader in ASSETS.rglob("*.shader"):
        text = shader.read_text(encoding="utf-8", errors="replace")
        declared = re.search(r'^\s*Shader\s+"([^"]+)"', text, re.MULTILINE)
        meta = Path(str(shader) + ".meta")
        if not declared or not meta.exists():
            continue
        match = GUID_IN_META.search(meta.read_text(encoding="utf-8", errors="replace"))
        if match:
            names[match.group(1)] = declared.group(1)

    cache = ROOT / "l2-unity/Library/PackageCache"
    if cache.is_dir():
        for meta in list(cache.rglob("*.shader.meta")) + list(cache.rglob("*.shadergraph.meta")):
            asset = Path(str(meta)[: -len(".meta")])
            match = GUID_IN_META.search(meta.read_text(encoding="utf-8", errors="replace"))
            if not match:
                continue
            declared = None
            if asset.suffix == ".shader":
                text = asset.read_text(encoding="utf-8", errors="replace")
                found = re.search(r'^\s*Shader\s+"([^"]+)"', text, re.MULTILINE)
                declared = found.group(1) if found else None
            names[match.group(1)] = declared or asset.stem

    names.setdefault("933532a4fcc9baf4fa0491de14d08ed7", "Universal Render Pipeline/Lit")
    names.setdefault("9920c1f1781549a46ba081a2a15a16ec", "SpeedTree8_PBRLit")
    return names


def check_shared_path() -> list[str]:
    problems = []
    if not SHARED.exists():
        return [str(SHARED.relative_to(ROOT)) + " is missing; water chain classification is gone"]
    if not WATER_BIND.exists():
        return [str(WATER_BIND.relative_to(ROOT)) + " is missing; water has no shared binding path"]
    classifier = SHARED.read_text(encoding="utf-8", errors="replace")
    for token in ("KnownWaterMaterials", "IsWaterChain", "L2WaterMaterial.Bind"):
        if token not in classifier:
            problems.append(SHARED.name + " lost " + token)
    for material in sorted(WATER_MATERIALS):
        if '"' + material + '"' not in classifier:
            problems.append(SHARED.name + " no longer lists the original water material " + material)
    binder = WATER_BIND.read_text(encoding="utf-8", errors="replace")
    for token in ('ShaderName = "L2/World/Water', "IsWaterShader", "public static bool Bind"):
        if token not in binder:
            problems.append(WATER_BIND.name + " lost " + token)
    return problems


def check_header() -> list[str]:
    problems = []
    if not HEADER.exists():
        return [HEADER.name + " is missing"]
    text = HEADER.read_text(encoding="utf-8", errors="replace")
    if "_L2BspAmbient" not in text:
        problems.append(HEADER.name + " no longer reads the BSP ambient the original water uses")
    if "L2_WaterSample" not in text:
        problems.append(HEADER.name + " lost the shared water sample entry point")
    shader = SHADER.read_text(encoding="utf-8", errors="replace")
    if "L2_WaterSample(" not in shader:
        problems.append(SHADER.name + " does not sample through L2_WaterSample")
    return problems


def water_materials() -> list[Path]:
    found = []
    for mat in ASSETS.rglob("*.mat"):
        if mat.stem in WATER_MATERIALS:
            found.append(mat)
    return found


def check_materials(shader_by_guid: dict[str, str]) -> tuple[list[str], list[Path]]:
    problems: list[str] = []
    offenders: list[Path] = []
    for mat in water_materials():
        rel = mat.relative_to(ROOT)
        text = mat.read_text(encoding="utf-8", errors="replace")
        match = SHADER_REF.search(text)
        if not match:
            problems.append(str(rel) + " has no shader reference")
            offenders.append(mat)
            continue
        name = shader_by_guid.get(match.group(1))
        if name is None:
            problems.append(str(rel) + " references shader guid " + match.group(1)
                            + " which is not an L2 world shader")
            offenders.append(mat)
            continue
        if not name.startswith(WATER_PREFIX):
            problems.append(str(rel) + " is an original water material but uses shader \""
                            + name + "\"; only " + WATER_PREFIX + "* draws L2 water")
            offenders.append(mat)
    return problems, offenders


def material_guid(mat: Path) -> str | None:
    meta = Path(str(mat) + ".meta")
    if not meta.exists():
        return None
    match = GUID_IN_META.search(meta.read_text(encoding="utf-8", errors="replace"))
    return match.group(1) if match else None


def check_volume_surfaces(shader_by_guid: dict[str, str]) -> list[str]:
    """Every L2WaterVolumes renderer must draw through the water shader family."""
    problems = []
    mat_by_guid = {material_guid(m): m for m in water_materials() if material_guid(m)}
    maps = ASSETS / "Resources/Data/Maps"
    if not maps.is_dir():
        return ["Resources/Data/Maps is missing"]
    for prefab in maps.rglob("StaticMeshes.prefab"):
        text = prefab.read_text(encoding="utf-8", errors="replace")
        rel = prefab.relative_to(ROOT)
        # A L2WaterVolumes GameObject block runs until the next `--- !u!` doc.
        for block in re.split(r"^--- ", text, flags=re.MULTILINE):
            if "m_Name: L2WaterVolumes\n" not in block + "\n":
                continue
            match = re.search(r"m_GameObject: \{fileID: (-?\d+)\}", block)
            if not match:
                continue
            owner = match.group(1)
            # The MeshRenderer for that GameObject carries the material list.
            renderer = None
            for doc in re.split(r"^--- ", text, flags=re.MULTILINE):
                if not doc.startswith("!u!23 "):
                    continue
                if "m_GameObject: {fileID: " + owner + "}" in doc:
                    renderer = doc
                    break
            if renderer is None:
                problems.append(str(rel) + " L2WaterVolumes has no MeshRenderer in the prefab")
                continue
            refs = re.findall(r"m_Materials:\s*\n((?:\s*-\s*\{[^\n]*\n)+)", renderer)
            guids = re.findall(r"guid: ([0-9a-f]{32})", refs[0]) if refs else []
            if not guids:
                problems.append(str(rel) + " L2WaterVolumes has no material reference")
                continue
            bad = []
            for guid in guids:
                mat = mat_by_guid.get(guid)
                if mat is None:
                    bad.append(guid + " (not an original water material)")
                    continue
                shader = SHADER_REF.search(mat.read_text(encoding="utf-8", errors="replace"))
                name = shader_by_guid.get(shader.group(1)) if shader else None
                if name is None or not name.startswith(WATER_PREFIX):
                    bad.append(mat.name + " on " + str(name))
            if bad:
                problems.append(str(rel) + " L2WaterVolumes is bound to " + ", ".join(bad))
    return problems


UV_LIMIT = 1024.0
VERTEX_COUNT = re.compile(r"m_VertexCount: (\d+)")
TYPELESS = re.compile(r"_typelessdata: ([0-9a-f]*)")


def check_volume_uvs() -> list[str]:
    """WaterVolume meshes carry material tiles, never brush texels.

    The builder once wrote (P - Base) . TextureU without dividing by the
    material's U/V size: UVs up to ~250000, a 256-texel ocean tile every 2 cm,
    smallest mip, flat static sea. Layout written by L2InterludeWaterVolumes:
    position3, normal3, tangent4, uv2 (48 bytes per vertex).
    """
    problems = []
    for asset in sorted((ASSETS / "Resources/Data/Maps").glob("*/*_Water.asset")):
        text = asset.read_text(encoding="utf-8", errors="replace")
        count = VERTEX_COUNT.search(text)
        data = TYPELESS.search(text)
        rel = asset.relative_to(ROOT)
        if not count or not data:
            problems.append(str(rel) + " has no vertex data")
            continue
        vertices = int(count.group(1))
        raw = bytes.fromhex(data.group(1))
        if vertices == 0 or len(raw) != vertices * 48:
            problems.append(str(rel) + " vertex layout is not position/normal/tangent/uv (" + str(len(raw)) + " bytes for "
                            + str(vertices) + " vertices); the guard cannot read its UVs")
            continue
        for i in range(vertices):
            u, v = struct.unpack_from("<2f", raw, i * 48 + 40)
            if max(abs(u), abs(v)) >= UV_LIMIT:
                problems.append(str(rel) + " uv[" + str(i) + "] = (" + format(u, ".1f") + ", " + format(v, ".1f")
                                + ") is a brush texel coordinate; UVs must be divided by the material U/V size "
                                "(L2BrushTexCoords)")
                break
    return problems


def main(argv: list[str]) -> int:
    if "--fix" in argv:
        return fail(["rebinding runs through L2WaterMaterialCli.RunCli in the Unity editor "
                     "(Unity -batchmode -executeMethod L2WaterMaterialCli.RunCli); "
                     "this guard only verifies the result"])
    shader_by_guid = shader_name_by_guid()
    if not shader_by_guid:
        return fail(["no shader declarations found under l2-unity/Assets"])
    problems: list[str] = []
    problems += check_shared_path()
    problems += check_header()
    material_problems, offenders = check_materials(shader_by_guid)
    problems += material_problems
    problems += check_volume_surfaces(shader_by_guid)
    problems += check_volume_uvs()
    if problems:
        return fail(problems)
    print("water-materials: " + str(len(water_materials()))
          + " original water material(s) on " + WATER_PREFIX + "*; volume surfaces bound")
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
