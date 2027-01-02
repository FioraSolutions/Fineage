#!/usr/bin/env python3
"""Bind _BaseMap/_MainTex on committed world Shader materials when diffuse PNG + .meta exist.

Use after import_world_shader_diffuse_textures.py and build_ue2_material_gap.py. Does not
substitute placeholders: skips materials whose diffuse PNG is still absent.
"""
from __future__ import annotations

import re
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(REPO / "scripts" / "lib"))
from shader_world_diffuse import (  # noqa: E402
    diffuse_short_name,
    diffuse_texture_reference,
    iter_world_shader_albedo_rebake_props,
)

TEX_ROOT = REPO / "l2-unity/Assets/Resources/Data/Textures"
ROLE_TSV = (
    REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/staticmesh-material-shader-role.tsv"
)
COMMITTED = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/staticmesh-material-committed-mat.tsv"
STATIC_MESH_MOD2X = "6461d5134e88a394a853599c274eba57"
CUTOFF = "0.49803922"

GUID_RE = re.compile(r"^guid:\s*([0-9a-f]{32})\s*$", re.MULTILINE | re.IGNORECASE)
SHADER_RE = re.compile(
    r"m_Shader: \{fileID: \d+, guid: ([0-9a-f]{32}), type: 3\}"
)
TEX_SLOT_RE = re.compile(
    r"(- _(?:BaseMap|MainTex):\s*\n\s*m_Texture: )\{fileID: [^}]+\}",
    re.MULTILINE,
)
MATERIAL_BLOCK_NAME_RE = re.compile(
    r"(^--- !u!21 &\d+\r?\nMaterial:.*?\n  m_Name:[ \t]*)[^\n]*",
    re.MULTILINE | re.DOTALL,
)


def patch_material_name(text: str, shader_stem: str) -> str:
    def repl(m: re.Match[str]) -> str:
        prefix = m.group(1).rstrip(" \t")
        return f"{prefix} {shader_stem}"

    return MATERIAL_BLOCK_NAME_RE.sub(repl, text, count=1)


def meta_guid(png: Path) -> str | None:
    meta = png.with_suffix(png.suffix + ".meta")
    if not meta.is_file():
        return None
    m = GUID_RE.search(meta.read_text(encoding="utf-8", errors="replace"))
    return m.group(1) if m else None


def committed_mat(package: str, shader_stem: str) -> Path | None:
    want = (package.lower(), shader_stem.lower())
    for line in COMMITTED.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        pkg, name, asset = line.split("\t", 2)
        if (pkg.lower(), name.lower()) == want:
            return REPO / "l2-unity" / asset.strip().replace("\\", "/")
    return None


def patch_mat_cutout_only(mat_path: Path, shader_stem: str, two_sided: bool) -> bool:
    """StaticMeshModulate2X + alpha cutout when diffuse PNG is not imported yet."""
    text = mat_path.read_text(encoding="utf-8", errors="replace")
    new_text = SHADER_RE.sub(
        f"m_Shader: {{fileID: 4800000, guid: {STATIC_MESH_MOD2X}, type: 3}}", text, count=1
    )
    new_text = patch_material_name(new_text, shader_stem)
    if "_ALPHATEST_ON" not in new_text:
        if "  m_ValidKeywords: []" in new_text:
            new_text = new_text.replace(
                "  m_ValidKeywords: []",
                "  m_ValidKeywords:\n  - _ALPHATEST_ON",
                1,
            )
        elif "  m_InvalidKeywords:" in new_text and "_ALPHATEST_ON" in new_text:
            new_text = re.sub(
                r"  m_ValidKeywords:\s*\n(?:  - [^\n]+\n)*",
                "  m_ValidKeywords:\n  - _ALPHATEST_ON\n",
                new_text,
                count=1,
            )
            new_text = re.sub(r"^\s*-\s*_ALPHATEST_ON\s*\n", "", new_text, flags=re.M)
    new_text = re.sub(r"^(\s*-\s*_AlphaClip:\s*)\d+", r"\g<1>1", new_text, count=1, flags=re.M)
    new_text = re.sub(
        rf"^(\s*-\s*_Cutoff:\s*)[0-9.eE+-]+",
        rf"\g<1>{CUTOFF}",
        new_text,
        count=1,
        flags=re.M,
    )
    new_text = re.sub(r"^(\s*m_CustomRenderQueue:\s*)-?\d+", r"\g<1>2450", new_text, count=1, flags=re.M)
    if "RenderType: TransparentCutout" not in new_text:
        new_text = new_text.replace(
            "stringTagMap:\n    RenderType: Opaque",
            "stringTagMap:\n    RenderType: TransparentCutout",
            1,
        )
    if two_sided:
        new_text = re.sub(
            r"^(\s*m_DoubleSidedGI:\s*)\d+",
            r"\g<1>1",
            new_text,
            count=1,
            flags=re.M,
        )
        new_text = re.sub(
            r"^(\s*-\s*_Cull:\s*)\d+",
            r"\g<1>0",
            new_text,
            count=1,
            flags=re.M,
        )
    new_text = re.sub(r"^(\s*-\s*_ZWrite:\s*)\d+", r"\g<1>0", new_text, count=1, flags=re.M)
    if new_text == text:
        return False
    mat_path.write_text(new_text, encoding="utf-8")
    return True


def patch_mat(mat_path: Path, shader_stem: str, tex_guid: str, two_sided: bool) -> bool:
    text = mat_path.read_text(encoding="utf-8", errors="replace")
    binding = f"{{fileID: 2800000, guid: {tex_guid}, type: 3}}"
    new_text = SHADER_RE.sub(
        f"m_Shader: {{fileID: 4800000, guid: {STATIC_MESH_MOD2X}, type: 3}}", text, count=1
    )
    new_text = patch_material_name(new_text, shader_stem)
    new_text = TEX_SLOT_RE.sub(rf"\g<1>{binding}", new_text)
    if two_sided:
        new_text = re.sub(
            r"^(\s*m_DoubleSidedGI:\s*)\d+",
            r"\g<1>1",
            new_text,
            count=1,
            flags=re.M,
        )
        new_text = re.sub(
            r"^(\s*-\s*_Cull:\s*)\d+",
            r"\g<1>0",
            new_text,
            count=1,
            flags=re.M,
        )
    if "_ALPHATEST_ON" not in new_text:
        new_text = new_text.replace(
            "  m_ValidKeywords: []",
            "  m_ValidKeywords:\n  - _ALPHATEST_ON",
            1,
        )
    new_text = re.sub(r"^(\s*-\s*_AlphaClip:\s*)\d+", r"\g<1>1", new_text, count=1, flags=re.M)
    new_text = re.sub(
        rf"^(\s*-\s*_Cutoff:\s*)[0-9.eE+-]+",
        rf"\g<1>{CUTOFF}",
        new_text,
        count=1,
        flags=re.M,
    )
    new_text = re.sub(r"^(\s*m_CustomRenderQueue:\s*)-?\d+", r"\g<1>2450", new_text, count=1, flags=re.M)
    if new_text == text:
        return False
    mat_path.write_text(new_text, encoding="utf-8")
    return True


def parse_package_filter(argv: list[str]) -> str | None:
    for i, arg in enumerate(argv):
        if arg == "--package" and i + 1 < len(argv):
            return argv[i + 1]
    return None


def main() -> int:
    dry = "--dry-run" in sys.argv
    cutout_only = "--cutout-only" in sys.argv
    only_package = parse_package_filter(sys.argv)
    patched = skipped = 0
    for props_path in iter_world_shader_albedo_rebake_props(TEX_ROOT, ROLE_TSV):
        package = props_path.parts[props_path.parts.index("Textures") + 1]
        if only_package is not None and package.lower() != only_package.lower():
            continue
        shader_stem = props_path.name[: -len(".props.txt")]
        body = props_path.read_text(encoding="utf-8", errors="replace")
        ref = diffuse_texture_reference(body, shader_package=package, textures_root=TEX_ROOT)
        if not ref:
            raise SystemExit(
                f"ERROR {package}.{shader_stem}: Shader props have no resolvable Diffuse "
                f"({props_path.relative_to(REPO)})"
            )
        diffuse_stem = diffuse_short_name(ref)
        png = TEX_ROOT / package / f"{diffuse_stem}.png"
        two_sided = bool(re.search(r"^TwoSided\s*=\s*true", body, re.M | re.I))
        if not png.is_file():
            mat_path = committed_mat(package, shader_stem)
            if cutout_only and mat_path is not None and mat_path.is_file():
                if dry:
                    print(f"would cutout-only {mat_path.relative_to(REPO)}")
                    patched += 1
                elif patch_mat_cutout_only(mat_path, shader_stem, two_sided):
                    print(f"cutout-only {mat_path.relative_to(REPO)}")
                    patched += 1
                else:
                    skipped += 1
            else:
                print(f"skip {package}.{shader_stem}: missing {png.relative_to(REPO)}", file=sys.stderr)
                skipped += 1
            continue
        guid = meta_guid(png)
        if not guid:
            print(f"skip {package}.{shader_stem}: no meta for {png.name}", file=sys.stderr)
            skipped += 1
            continue
        mat_path = committed_mat(package, shader_stem)
        if mat_path is None or not mat_path.is_file():
            print(f"skip {package}.{shader_stem}: no committed .mat", file=sys.stderr)
            skipped += 1
            continue
        if dry:
            print(f"would patch {mat_path.relative_to(REPO)} <- {diffuse_stem}.png")
            patched += 1
            continue
        if patch_mat(mat_path, shader_stem, guid, two_sided):
            print(f"patched {mat_path.relative_to(REPO)}")
            patched += 1
        else:
            skipped += 1
    print(f"rebake-world-shader-material-albedo: patched={patched} skipped={skipped}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())