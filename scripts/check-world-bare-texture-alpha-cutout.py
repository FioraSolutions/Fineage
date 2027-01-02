#!/usr/bin/env python3
"""Committed static_mesh bare textures with retail bMasked/bAlphaTexture must serialize alpha cutout."""
from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
FLAGS_TSV = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/ue2-world-texture-flags.tsv"
ROLE_TSV = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/staticmesh-material-shader-role.tsv"
COMMITTED_TSV = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/staticmesh-material-committed-mat.tsv"
MASKED_TSV = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/ue2-texture-masked.tsv"

URP_LIT = "933532a4fcc9baf4fa0491de14d08ed7"
STATIC_MESH = "6461d5134e88a394a853599c274eba57"
CUTOFF_MIN = 0.4

SHADER_RE = re.compile(r"m_Shader: \{fileID: \d+, guid: ([0-9a-f]{32}), type: 3\}")
ALPHA_CLIP_RE = re.compile(r"^\s*-\s*_AlphaClip:\s*([0-9.eE+-]+)", re.MULTILINE)
CUTOFF_RE = re.compile(r"^\s*-\s*_Cutoff:\s*([0-9.eE+-]+)", re.MULTILINE)
QUEUE_RE = re.compile(r"^\s*m_CustomRenderQueue:\s*(-?\d+)", re.MULTILINE)


def load_cutout_keys() -> set[tuple[str, str]]:
    keys: set[tuple[str, str]] = set()
    if FLAGS_TSV.is_file():
        for line in FLAGS_TSV.read_text(encoding="utf-8").splitlines()[1:]:
            if not line.strip():
                continue
            pkg, tex, bm, ba, _two = line.split("\t")
            if bm == "1" or ba == "1":
                keys.add((pkg.lower(), tex.lower()))
    if MASKED_TSV.is_file():
        for line in MASKED_TSV.read_text(encoding="utf-8").splitlines()[1:]:
            if not line.strip():
                continue
            pkg, tex = line.split("\t", 1)
            keys.add((pkg.lower(), tex.strip().lower()))
    return keys


def load_static_mesh_roles() -> set[tuple[str, str]]:
    roles: set[tuple[str, str]] = set()
    for line in ROLE_TSV.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        pkg, name, role = line.split("\t", 2)
        if role.strip() == "static_mesh":
            roles.add((pkg.lower(), name.lower()))
    return roles


def check_mat(rel: str, text: str) -> list[str]:
    errs: list[str] = []
    sm = SHADER_RE.search(text)
    if not sm or sm.group(1) not in (URP_LIT, STATIC_MESH):
        return errs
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

    cutout_keys = load_cutout_keys()
    static_mesh = load_static_mesh_roles()
    errors: list[str] = []
    checked = 0
    for line in COMMITTED_TSV.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        pkg, name, asset = line.split("\t", 2)
        key = (pkg.lower(), name.lower())
        if key not in cutout_keys or key not in static_mesh:
            continue
        rel = asset.strip().replace("\\", "/")
        path = ROOT / "l2-unity" / rel
        if not path.is_file():
            errors.append(f"{rel}: missing committed mat")
            continue
        checked += 1
        errors.extend(check_mat(rel, path.read_text(encoding="utf-8")))

    if errors:
        print(f"check-world-bare-texture-alpha-cutout: {len(errors)} problem(s)", file=sys.stderr)
        for e in errors[:40]:
            print(e, file=sys.stderr)
        if len(errors) > 40:
            print(f"... and {len(errors) - 40} more", file=sys.stderr)
        return 1
    print(f"check-world-bare-texture-alpha-cutout: ok ({checked} bare static_mesh cutout mats)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())