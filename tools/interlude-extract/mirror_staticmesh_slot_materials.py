#!/usr/bin/env python3
"""Copy committed texture-package .mat assets into StaticMeshes/<meshPkg>/Materials for slot use.

StaticMesh material slots reference texture-package shaders; many committed .mat files live only
under Data/Textures/<pkg>/Materials. L2TwoSidedMaterialsEditModeTests audits
Data/StaticMeshes/**/Materials/*.mat, so a two-sided world shader needs a mesh-package copy when
meshes in that package use it. Copies bytes unchanged and clones .meta with a fresh guid.
"""
from __future__ import annotations

import argparse
import re
import shutil
import sys
import uuid
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
RES = REPO / "l2-unity/Assets/Resources/Data"
SLOTS = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/World/ue2-staticmesh-material-slots.tsv"
PROPS_INDEX = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/ue2-props-index.tsv"
META_TEMPLATE = RES / "Textures/interior_aa_t/Materials/z_deco05.mat.meta"


def twosided_shaders() -> set[tuple[str, str]]:
    out: set[tuple[str, str]] = set()
    for line in PROPS_INDEX.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        cells = line.split("\t")
        if len(cells) < 6 or cells[2] != "Shader":
            continue
        body = RES.parent / (cells[5] + ".txt")
        if not body.is_file():
            continue
        if re.search(r"^TwoSided\s*=\s*true", body.read_text(encoding="utf-8", errors="replace"), re.M | re.I):
            out.add((cells[0].lower(), cells[1].lower()))
    return out


def apply_twosided_cull_yaml(mat_path: Path) -> None:
  text = mat_path.read_text(encoding="utf-8")
  cull_re = re.compile(r"^(\s*-\s*_Cull:\s*)([0-9.]+)", re.M)
  dsgi_re = re.compile(r"^(\s*m_DoubleSidedGI:\s*)(\d+)", re.M)
  if dsgi_re.search(text):
    text = dsgi_re.sub(r"\g<1>1", text, count=1)
  if cull_re.search(text):
    text = cull_re.sub(r"\g<1>0", text)
  mat_path.write_text(text, encoding="utf-8")


def clone_meta(dest: Path) -> None:
    meta = dest.with_suffix(dest.suffix + ".meta")
    if meta.is_file():
        return
    if not META_TEMPLATE.is_file():
        raise SystemExit(f"ERROR meta template missing: {META_TEMPLATE}")
    text = META_TEMPLATE.read_text(encoding="utf-8")
    text = re.sub(r"^guid: .+$", f"guid: {uuid.uuid4().hex}", text, count=1, flags=re.M)
    meta.write_text(text, encoding="utf-8")


def texture_mat(tex_pkg: str, shader: str) -> Path | None:
    base = RES / "Textures"
    for child in base.iterdir():
        if child.is_dir() and child.name.lower() == tex_pkg.lower():
            mat = child / "Materials" / f"{shader}.mat"
            if mat.is_file():
                return mat
    return None


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--check", action="store_true")
    ap.add_argument("--twosided-only", action="store_true", default=True)
    ap.add_argument("--no-twosided-only", action="store_false", dest="twosided_only")
    ap.add_argument("--mesh-packages", help="comma-separated static mesh package names (lowercase ok)")
    args = ap.parse_args(argv)
    mesh_filter: set[str] | None = None
    if args.mesh_packages:
        mesh_filter = {p.strip().lower() for p in args.mesh_packages.split(",") if p.strip()}
    tw = twosided_shaders()
    placed = 0
    missing_src = 0
    for line in SLOTS.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        cells = line.split("\t")
        if len(cells) < 8 or cells[6] not in ("Shader", "Texture"):
            continue
        mesh_pkg_l, mat_path = cells[1], cells[7]
        if mesh_filter is not None and mesh_pkg_l.lower() not in mesh_filter:
            continue
        if "." not in mat_path:
            continue
        tex_pkg, material_name = mat_path.split(".", 1)
        key = (tex_pkg.lower(), material_name.lower())
        if cells[6] == "Shader" and args.twosided_only and key not in tw:
            continue
        sm_root = RES / "StaticMeshes"
        mesh_pkg_dir = mesh_pkg_l
        for child in sm_root.iterdir():
            if child.is_dir() and child.name.lower() == mesh_pkg_l.lower():
                mesh_pkg_dir = child.name
                break
        dest_dir = sm_root / mesh_pkg_dir / "Materials"
        dest = dest_dir / f"{material_name}.mat"
        if dest.is_file():
            continue
        src = texture_mat(tex_pkg, material_name)
        if src is None:
            missing_src += 1
            continue
        if not args.check:
            dest_dir.mkdir(parents=True, exist_ok=True)
            shutil.copy2(src, dest)
            if cells[6] == "Shader":
                apply_twosided_cull_yaml(dest)
            clone_meta(dest)
        placed += 1
    verb = "would place" if args.check else "placed"
    print(f"{verb} {placed} StaticMeshes material mirror(s) ({missing_src} slot refs lack Textures/Materials source)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())