#!/usr/bin/env python3
"""Committed static_mesh bare textures with retail bMasked must serialize alpha cutout."""
from __future__ import annotations

import json
import re
import sys
from collections import defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
if str(ROOT / "scripts" / "lib") not in sys.path:
    sys.path.insert(0, str(ROOT / "scripts" / "lib"))

from world_texture_surface import (  # noqa: E402
    load_bare_texture_opacity_shader_pairs,
    load_committed_rows,
    load_flag_rows,
    load_static_mesh_roles,
    masked_cutout_keys,
)

UTX_DUMP_DIR = ROOT / "l2-unity/docs/interlude-ref/packages/run8-utx-dumps"

URP_LIT = "933532a4fcc9baf4fa0491de14d08ed7"
STATIC_MESH = "6461d5134e88a394a853599c274eba57"
CUTOFF_MIN = 0.4

SHADER_RE = re.compile(r"m_Shader: \{fileID: \d+, guid: ([0-9a-f]{32}), type: 3\}")
ALPHA_CLIP_RE = re.compile(r"^\s*-\s*_AlphaClip:\s*([0-9.eE+-]+)", re.MULTILINE)
CUTOFF_RE = re.compile(r"^\s*-\s*_Cutoff:\s*([0-9.eE+-]+)", re.MULTILINE)
QUEUE_RE = re.compile(r"^\s*m_CustomRenderQueue:\s*(-?\d+)", re.MULTILINE)


def validate_utx_dumps() -> None:
    if not UTX_DUMP_DIR.is_dir():
        return
    for path in sorted(UTX_DUMP_DIR.glob("*.json")):
        try:
            json.loads(path.read_text(encoding="utf-8"))
        except json.JSONDecodeError as exc:
            raise SystemExit(f"corrupt utx dump JSON {path}: {exc}")


def check_mat(rel: str, text: str) -> list[str]:
    errs: list[str] = []
    sm = SHADER_RE.search(text)
    if not sm:
        errs.append(f"{rel}: missing shader guid")
        return errs
    if sm.group(1) not in (URP_LIT, STATIC_MESH):
        return [f"{rel}: skipped non-Modulate2X/Lit shader guid {sm.group(1)}"]
    am = ALPHA_CLIP_RE.search(text)
    if not am or float(am.group(1)) < 0.5:
        errs.append(f"{rel}: _AlphaClip must be 1")
    km = CUTOFF_RE.search(text)
    if not km or float(km.group(1)) < CUTOFF_MIN:
        errs.append(f"{rel}: _Cutoff must be >= {CUTOFF_MIN}")
    qm = QUEUE_RE.search(text)
    if not qm or qm.group(1) != "2450":
        errs.append(f"{rel}: m_CustomRenderQueue must be 2450")
    if "RenderType: TransparentCutout" not in text:
        errs.append(f"{rel}: RenderType must be TransparentCutout")
    if sm.group(1) == URP_LIT and "_ALPHATEST_ON" not in text:
        errs.append(f"{rel}: URP Lit needs _ALPHATEST_ON")
    return errs


def main() -> int:
    if "--self-test" in sys.argv:
        good = """
  m_Shader: {fileID: 4800000, guid: 6461d5134e88a394a853599c274eba57, type: 3}
  m_CustomRenderQueue: 2450
  stringTagMap:
    RenderType: TransparentCutout
  - _AlphaClip: 1
  - _Cutoff: 0.49803922
"""
        assert not check_mat("ok.mat", good)
        bad = good.replace("2450", "-1")
        assert check_mat("bad.mat", bad)
        print("check-world-bare-texture-alpha-cutout: self-test ok")
        return 0

    validate_utx_dumps()
    cutout_keys = masked_cutout_keys()
    opacity_shader_bare = set(load_bare_texture_opacity_shader_pairs())
    static_mesh = load_static_mesh_roles()
    errors: list[str] = []
    skipped_shader: list[str] = []
    per_pkg: dict[str, int] = defaultdict(int)
    checked = 0
    for pkg, name, mat_path in load_committed_rows():
        key = (pkg, name)
        if key not in cutout_keys or key not in static_mesh:
            continue
        rel = str(mat_path.relative_to(ROOT / "l2-unity"))
        if key in opacity_shader_bare:
            errors.append(
                f"{rel}: bare Texture has retail Opacity Shader pair; must not use bMasked cutout mat"
            )
            continue
        per_pkg[pkg] += 1
        if not mat_path.is_file():
            errors.append(f"{rel}: missing committed mat")
            continue
        text = mat_path.read_text(encoding="utf-8")
        mat_errs = check_mat(rel, text)
        if len(mat_errs) == 1 and "skipped non-Modulate2X" in mat_errs[0]:
            skipped_shader.append(mat_errs[0])
            continue
        checked += 1
        errors.extend(mat_errs)

    print("check-world-bare-texture-alpha-cutout per-package checked (bMasked static_mesh):")
    for pkg in sorted(per_pkg):
        print(f"  {pkg}: {per_pkg[pkg]}")
    if skipped_shader:
        print(f"skipped {len(skipped_shader)} materials (non URP Lit / StaticMeshModulate2X), e.g.:")
        for line in skipped_shader[:8]:
            print(" ", line)
        if len(skipped_shader) > 8:
            print(f"  ... and {len(skipped_shader) - 8} more")

    for pkg, name, mat_path in load_committed_rows():
        key = (pkg, name)
        if key not in opacity_shader_bare or not mat_path.is_file():
            continue
        text = mat_path.read_text(encoding="utf-8")
        rel = str(mat_path.relative_to(ROOT / "l2-unity"))
        if "_ALPHATEST_ON" in text:
            errors.append(f"{rel}: Opacity-Shader bare mat must not have _ALPHATEST_ON")
        if "m_CustomRenderQueue: 2450" in text:
            errors.append(f"{rel}: Opacity-Shader bare mat must not use cutout queue 2450")

    if errors:
        print(f"check-world-bare-texture-alpha-cutout: {len(errors)} problem(s)", file=sys.stderr)
        for e in errors[:40]:
            print(e, file=sys.stderr)
        if len(errors) > 40:
            print(f"... and {len(errors) - 40} more", file=sys.stderr)
        return 1
    print(f"check-world-bare-texture-alpha-cutout: ok ({checked} bare static_mesh bMasked mats)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())