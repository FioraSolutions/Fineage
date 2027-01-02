#!/usr/bin/env python3
"""Apply alpha cutout to committed world materials for retail bMasked (not bAlphaTexture-only)."""
from __future__ import annotations

import re
import sys
from collections import defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
if str(ROOT / "scripts" / "lib") not in sys.path:
    sys.path.insert(0, str(ROOT / "scripts" / "lib"))

from world_texture_surface import (  # noqa: E402
    load_committed_rows,
    load_flag_rows,
    load_static_mesh_roles,
    masked_cutout_keys,
)

PROPS_ROOT = ROOT / "l2-unity/Assets/Resources/Data/Textures"
URP_LIT = "933532a4fcc9baf4fa0491de14d08ed7"
STATIC_MESH = "6461d5134e88a394a853599c274eba57"
CUTOFF = "0.49803922"
CUTOUT_QUEUE = "2450"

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


def ob_masked_shader_stems_by_pkg() -> dict[str, set[str]]:
    """OB_Masked Shader object stems per texture package (package-qualified, no global name collisions)."""
    out: dict[str, set[str]] = defaultdict(set)
    for path in PROPS_ROOT.rglob("Shader/*.props.txt"):
        text = path.read_text(encoding="utf-8", errors="replace")
        if "OutputBlending = OB_Masked" not in text:
            continue
        pkg = path.relative_to(PROPS_ROOT).parts[0].lower()
        stem = path.name[: -len(".props.txt")].lower()
        out[pkg].add(stem)
    return out


def strip_alphatest_keyword(text: str) -> str:
    if "  m_ValidKeywords:\n  - _ALPHATEST_ON" in text:
        return text.replace(
            "  m_ValidKeywords:\n  - _ALPHATEST_ON",
            "  m_ValidKeywords: []",
            1,
        )
    text = text.replace("  - _ALPHATEST_ON\n", "")
    return re.sub(r"^  m_ValidKeywords:\s*$", "  m_ValidKeywords: []", text, flags=re.MULTILINE)


def revert_alpha_texture_only_cutout(text: str) -> str:
    """Strip mistaken cutout from bAlphaTexture-only bare materials."""
    sm = SHADER_RE.search(text)
    if not sm or sm.group(1) not in (URP_LIT, STATIC_MESH):
        return text
    if "_ALPHATEST_ON" not in text and f"m_CustomRenderQueue: {CUTOUT_QUEUE}" not in text:
        return text
    text = ALPHA_CLIP_RE.sub(r"\g<1>0", text, count=1)
    qm = QUEUE_RE.search(text)
    if qm and qm.group(2) == CUTOUT_QUEUE:
        text = QUEUE_RE.sub(r"\g<1>-1", text, count=1)
    text = strip_alphatest_keyword(text)
    if "RenderType: TransparentCutout" in text:
        text = re.sub(
            r"  stringTagMap:\n    RenderType: TransparentCutout",
            "  stringTagMap:\n    RenderType: Opaque",
            text,
            count=1,
        )
    elif TAGMAP_EMPTY_RE.search(text):
        text = TAGMAP_EMPTY_RE.sub("  stringTagMap:\n    RenderType: Opaque", text, count=1)
    return text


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

    text = QUEUE_RE.sub(rf"\g<1>{CUTOUT_QUEUE}", text, count=1)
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


def iter_mat_paths(
    cutout_keys: set[tuple[str, str]],
    ob_masked_by_pkg: dict[str, set[str]],
) -> list[tuple[str, str, Path]]:
    """Canonical committed mats only (staticmesh-material-committed-mat.tsv → Textures/.../Materials)."""
    static_mesh = load_static_mesh_roles()
    flags = load_flag_rows()
    paths: list[tuple[str, str, Path]] = []
    seen: set[Path] = set()

    for pkg, name, mat_path in load_committed_rows():
        key = (pkg, name)
        if key not in static_mesh or not mat_path.is_file():
            continue
        bm, ba, _ = flags.get(key, (False, False, False))
        ob_pkg = ob_masked_by_pkg.get(pkg, set())
        is_ob_shader = name in ob_pkg
        if not (key in cutout_keys or is_ob_shader or (ba and not bm)):
            continue
        resolved = mat_path.resolve()
        if resolved in seen:
            continue
        seen.add(resolved)
        paths.append((pkg, name, resolved))
    return paths


def main() -> int:
    dry = "--dry-run" in sys.argv
    flags = load_flag_rows()
    cutout_keys = masked_cutout_keys(flags)
    ob_masked_by_pkg = ob_masked_shader_stems_by_pkg()
    paths = iter_mat_paths(cutout_keys, ob_masked_by_pkg)
    patched = skipped = reverted = 0
    for tex_pkg, name, path in paths:
        key = (tex_pkg, name)
        bm, ba, two = flags.get(key, (False, False, False))
        is_ob_shader = name in ob_masked_by_pkg.get(tex_pkg, set())
        is_masked_cutout = key in cutout_keys or is_ob_shader
        text = path.read_text(encoding="utf-8")
        sm = SHADER_RE.search(text)
        if not sm:
            skipped += 1
            continue
        if sm.group(1) not in (URP_LIT, STATIC_MESH):
            skipped += 1
            continue
        if ba and not bm and not is_ob_shader:
            new_text = revert_alpha_texture_only_cutout(text)
            if new_text != text:
                reverted += 1
                if not dry:
                    path.write_text(new_text, encoding="utf-8")
            else:
                skipped += 1
            continue
        if not is_masked_cutout:
            skipped += 1
            continue
        am = ALPHA_CLIP_RE.search(text)
        qm = QUEUE_RE.search(text)
        if (
            am
            and float(am.group(2)) >= 0.5
            and "_ALPHATEST_ON" in text
            and qm
            and qm.group(2) == CUTOUT_QUEUE
        ):
            skipped += 1
            continue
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
        f"apply-world-bmasked-cutout-materials: patched={patched} reverted_ba_only={reverted} skipped={skipped}"
        + (" (dry-run)" if dry else "")
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())