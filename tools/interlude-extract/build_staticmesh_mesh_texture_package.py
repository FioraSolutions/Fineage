#!/usr/bin/env python3
"""Emit staticmesh-mesh-texture-package.tsv for meshes whose UE2 texture .utx != derived *_t name.

Retail often pairs StaticMesh packages (e.g. Ruins_Renewal_s / g_ruin_t.utx) with differently named
texture packages committed under Resources/Data/Textures/. Props Materials[] Texture'ShortName' rows
are resolved via ue2-texture-index.tsv; this map feeds L2StaticMeshMaterialRole.TexturePackageForMeshPackage.
"""
from __future__ import annotations

import re
from collections import Counter, defaultdict
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
SM_ROOT = REPO / "l2-unity/Assets/Resources/Data/StaticMeshes"
TEX_ROOT = REPO / "l2-unity/Assets/Resources/Data/Textures"
TEXTURE_INDEX = (
    REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/ue2-texture-index.tsv"
)
OUT = (
    REPO
    / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/staticmesh-mesh-texture-package.tsv"
)

MAT_RE = re.compile(r"Texture'([^']+)'", re.IGNORECASE)
MIN_HITS = 3


def texture_dirs() -> dict[str, str]:
    return {p.name.lower(): p.name for p in TEX_ROOT.iterdir() if p.is_dir()}


def derived_texture_folder(mesh_pkg: str, tex_dirs: dict[str, str]) -> str:
    if mesh_pkg.endswith("_S") or mesh_pkg.endswith("_s"):
        derived = mesh_pkg[:-2] + "_t"
    elif mesh_pkg.endswith("_US") or mesh_pkg.endswith("_us"):
        derived = mesh_pkg[:-3] + "_tx"
    else:
        derived = mesh_pkg
    return tex_dirs.get(derived.lower(), derived)


def load_texture_index() -> dict[str, list[str]]:
    by_name: dict[str, list[str]] = defaultdict(list)
    for line in TEXTURE_INDEX.read_text(encoding="utf-8").splitlines():
        if not line or line.startswith("texture\t"):
            continue
        cells = line.split("\t")
        if len(cells) < 2:
            continue
        by_name[cells[0].lower()].append(cells[1])
    return by_name


def dominant_texture_package(mesh_dir: Path, by_name: dict[str, list[str]]) -> tuple[str, int, int] | None:
    pkgs: Counter[str] = Counter()
    for props_path in mesh_dir.glob("StaticMesh/*.props.txt"):
        text = props_path.read_text(encoding="utf-8", errors="replace")
        for ref in MAT_RE.findall(text):
            short = ref.split(".")[-1]
            for pkg in by_name.get(short.lower(), []):
                pkgs[pkg] += 1
    if not pkgs:
        return None
    top_pkg, top_n = pkgs.most_common(1)[0]
    return top_pkg, top_n, sum(pkgs.values())


def main() -> None:
    tex_dirs = texture_dirs()
    by_name = load_texture_index()
    rows: list[tuple[str, str]] = []

    for mesh_dir in sorted(SM_ROOT.iterdir()):
        if not mesh_dir.is_dir():
            continue
        dom = dominant_texture_package(mesh_dir, by_name)
        if dom is None:
            continue
        top_pkg, top_n, total = dom
        if top_n < MIN_HITS:
            continue
        guess = derived_texture_folder(mesh_dir.name, tex_dirs)
        if guess.lower() == top_pkg.lower():
            continue
        rows.append((mesh_dir.name, top_pkg))

    lines = ["mesh_package\ttexture_package\n"] + [f"{m}\t{t}\n" for m, t in rows]
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text("".join(lines), encoding="utf-8")
    print(f"wrote {len(rows)} rows to {OUT.relative_to(REPO)}")


if __name__ == "__main__":
    main()