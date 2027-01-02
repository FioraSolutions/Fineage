#!/usr/bin/env python3
"""Apply URP Lit / StaticMeshModulate2X alpha cutout to committed world materials for retail bMasked/bAlphaTexture."""
from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
MASKED_TSV = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/ue2-texture-masked.tsv"
FLAGS_TSV = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/ue2-world-texture-flags.tsv"
COMMITTED_TSV = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/staticmesh-material-committed-mat.tsv"
ROLE_TSV = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/staticmesh-material-shader-role.tsv"
PROPS_ROOT = ROOT / "l2-unity/Assets/Resources/Data/Textures"
MESH_MAT_ROOT = ROOT / "l2-unity/Assets/Resources/Data/StaticMeshes"

URP_LIT = "933532a4fcc9baf4fa0491de14d08ed7"
STATIC_MESH = "6461d5134e88a394a853599c274eba57"
CUTOFF = "0.49803922"

ALPHA_CLIP_RE = re.compile(r"^(\s*-\s*_AlphaClip:\s*)([0-9.eE+-]+)\s*$", re.MULTILINE)
CUTOFF_RE = re.compile(r"^(\s*-\s*_Cutoff:\s*)([0-9.eE+-]+)\s*$", re.MULTILINE)
QUEUE_RE = re.compile(r"^(\s*m_CustomRenderQueue:\s*)(-?\d+)\s*$", re.MULTILINE)
DS_GI_RE = re.compile(r"^(\s*m_DoubleSidedGI:\s*)([01])\s*$", re.MULTILINE)
VALID_KW_RE = re.compile(r"^  m_ValidKeywords:\s*$", re.MULTILINE)
TAGMAP_EMPTY_RE = re.compile(
    r"^  stringTagMap:\s*\{\}\s*$",
    re.MULTILINE,
)
TAGMAP_OPAQUE_RE = re.compile(
    r"^  stringTagMap:\s*\n    RenderType: Opaque\s*$",
    re.MULTILINE,
)
SHADER_RE = re.compile(r"m_Shader: \{fileID: \d+, guid: ([0-9a-f]{32}), type: 3\}")


def load_masked_names() -> set[str]:
    names: set[str] = set()
    for line in MASKED_TSV.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        _pkg, tex = line.split("\t", 1)
        names.add(tex.strip())
    return names


def load_surface_cutout_flags() -> tuple[set[tuple[str, str]], dict[tuple[str, str], bool]]:
    cutout: set[tuple[str, str]] = set()
    two_sided: dict[tuple[str, str], bool] = {}
    if not FLAGS_TSV.is_file():
        return cutout, two_sided
    for line in FLAGS_TSV.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        pkg, tex, bm, ba, two = line.split("\t")
        key = (pkg.lower(), tex.lower())
        if bm == "1" or ba == "1":
            cutout.add(key)
        if two == "1":
            two_sided[key] = True
    return cutout, two_sided


def ob_masked_shader_stems() -> set[str]:
    out: set[str] = set()
    for path in PROPS_ROOT.rglob("Shader/*.props.txt"):
        text = path.read_text(encoding="utf-8", errors="replace")
        if "OutputBlending = OB_Masked" not in text:
            continue
        stem = path.name[: -len(".props.txt")]
        out.add(stem)
    return out


def load_texture_package_by_name() -> dict[str, str]:
    out: dict[str, str] = {}
    for line in ROLE_TSV.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        pkg, name, _role = line.split("\t", 2)
        key = name.lower()
        if key in out and out[key] != pkg.lower():
            continue
        out[key] = pkg.lower()
    return out


def committed_mat_paths_for_names(names: set[str]) -> list[Path]:
    paths: list[Path] = []
    want = {n.lower() for n in names}
    for line in COMMITTED_TSV.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        _pkg, name, asset = line.split("\t", 2)
        if name.lower() not in want:
            continue
        p = ROOT / "l2-unity" / asset.strip().replace("\\", "/")
        if p.is_file():
            paths.append(p)
    return paths


def mirror_static_mesh_mats(names: set[str]) -> list[Path]:
    out: list[Path] = []
    for mesh_pkg in MESH_MAT_ROOT.iterdir():
        if not mesh_pkg.is_dir():
            continue
        mat_dir = mesh_pkg / "Materials"
        if not mat_dir.is_dir():
            continue
        for name in names:
            p = mat_dir / f"{name}.mat"
            if p.is_file():
                out.append(p)
    return out


def package_from_mat_path(path: Path) -> str | None:
    rel = path.relative_to(ROOT / "l2-unity")
    parts = rel.parts
    # Assets/Resources/Data/Textures/<pkg>/Materials/<mat>
    if len(parts) >= 6 and parts[3] == "Textures":
        return parts[4].lower()
    # Assets/Resources/Data/StaticMeshes/<pkg>/Materials/<mat>
    if len(parts) >= 6 and parts[3] == "StaticMeshes":
        return parts[4].lower()
    return None


def patch_cutout(text: str, two_sided: bool = False) -> str:
    sm = SHADER_RE.search(text)
    if not sm or sm.group(1) not in (URP_LIT, STATIC_MESH):
        return text

    if "_ALPHATEST_ON" not in text:
        if VALID_KW_RE.search(text):
            text = VALID_KW_RE.sub("  m_ValidKeywords:\n  - _ALPHATEST_ON", text, count=1)
        elif "  m_ValidKeywords: []" in text:
            text = text.replace("  m_ValidKeywords: []", "  m_ValidKeywords:\n  - _ALPHATEST_ON", 1)

    text = ALPHA_CLIP_RE.sub(r"\g<1>1", text, count=1)
    if CUTOFF_RE.search(text):
        text = CUTOFF_RE.sub(rf"\g<1>{CUTOFF}", text, count=1)
    else:
        text = ALPHA_CLIP_RE.sub(
            rf"\g<0>\n    - _Cutoff: {CUTOFF}",
            text,
            count=1,
        )

    text = QUEUE_RE.sub(r"\g<1>2450", text, count=1)
    if two_sided:
        text = DS_GI_RE.sub(r"\g<1>1", text, count=1)

    if TAGMAP_EMPTY_RE.search(text):
        text = TAGMAP_EMPTY_RE.sub("  stringTagMap:\n    RenderType: TransparentCutout", text, count=1)
    elif TAGMAP_OPAQUE_RE.search(text):
        text = TAGMAP_OPAQUE_RE.sub("  stringTagMap:\n    RenderType: TransparentCutout", text, count=1)
    elif "RenderType: TransparentCutout" not in text:
        text = QUEUE_RE.sub(
            r"\g<0>\n  stringTagMap:\n    RenderType: TransparentCutout",
            text,
            count=1,
        )

    return text


def main() -> int:
    dry = "--dry-run" in sys.argv
    masked = load_masked_names()
    shaders = ob_masked_shader_stems()
    surface_cutout, surface_two = load_surface_cutout_flags()
    texture_pkg_by_name = load_texture_package_by_name()
    names = masked | shaders | {tex for _pkg, tex in surface_cutout}
    paths = committed_mat_paths_for_names(names)
    paths.extend(mirror_static_mesh_mats(names))
    seen: set[Path] = set()
    patched = skipped = 0
    for path in paths:
        path = path.resolve()
        if path in seen:
            continue
        seen.add(path)
        stem = path.stem.lower()
        tex_pkg = texture_pkg_by_name.get(stem) or package_from_mat_path(path)
        is_masked_name = stem in {n.lower() for n in masked}
        is_shader = stem in {n.lower() for n in shaders}
        is_surface = tex_pkg is not None and (tex_pkg, stem) in surface_cutout
        if not (is_masked_name or is_shader or is_surface):
            skipped += 1
            continue
        text = path.read_text(encoding="utf-8")
        sm = SHADER_RE.search(text)
        if not sm or sm.group(1) not in (URP_LIT, STATIC_MESH):
            skipped += 1
            continue
        am = ALPHA_CLIP_RE.search(text)
        qm = QUEUE_RE.search(text)
        if (
            am
            and float(am.group(2)) >= 0.5
            and "_ALPHATEST_ON" in text
            and qm
            and qm.group(2) == "2450"
        ):
            skipped += 1
            continue
        two = False
        if tex_pkg and (tex_pkg, stem) in surface_two:
            two = True
        new_text = patch_cutout(text, two_sided=two)
        if new_text == text:
            skipped += 1
            continue
        if dry:
            print("would patch", path.relative_to(ROOT))
        else:
            path.write_text(new_text, encoding="utf-8")
        patched += 1
    print(
        f"apply-world-bmasked-cutout-materials: patched={patched} skipped={skipped}"
        + (" (dry-run)" if dry else "")
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())