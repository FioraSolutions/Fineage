#!/usr/bin/env python3
"""Copy canonical committed .mat assets onto matching URP Lit forks under StaticMeshes/*/Materials.

Preserves each fork's .meta GUID so map prefabs keep stable material references.
"""
from __future__ import annotations

import re
import shutil
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
COMMITTED = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/staticmesh-material-committed-mat.tsv"
STATIC_MESHES = REPO / "l2-unity/Assets/Resources/Data/StaticMeshes"
URP_LIT_GUID = "933532a4fcc9baf4fa0491de14d08ed7"
SHADER_GUID_RE = re.compile(
    r"m_Shader: \{fileID: \d+, guid: ([0-9a-f]{32}), type: 3\}"
)


def mesh_folder_for_package(pkg: str) -> str | None:
    """Map texture package (dion_northvillage_t) to StaticMeshes folder (Dion_NorthVillage_S)."""
    want = pkg.lower()
    for child in STATIC_MESHES.iterdir():
        if not child.is_dir() or len(child.name) < 3 or child.name[-2:] != "_S":
            continue
        derived = (child.name[:-2] + "_t").lower()
        if derived == want:
            return child.name
    return None


def committed_rows_for_package(pkg: str) -> dict[str, Path]:
    want = pkg.lower()
    out: dict[str, Path] = {}
    for line in COMMITTED.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        row_pkg, name, asset = line.split("\t", 2)
        if row_pkg.lower() != want:
            continue
        out[name.lower()] = REPO / "l2-unity" / asset.strip().replace("\\", "/")
    return out


def is_urp_lit_fork(mat_path: Path) -> bool:
    if not mat_path.is_file():
        return False
    text = mat_path.read_text(encoding="utf-8", errors="replace")
    m = SHADER_GUID_RE.search(text)
    return m is not None and m.group(1) == URP_LIT_GUID


def sync_package(texture_package: str, mesh_folder: str | None = None) -> int:
    mesh_folder = mesh_folder or mesh_folder_for_package(texture_package)
    if not mesh_folder:
        raise SystemExit(f"no StaticMeshes folder for package {texture_package}")
    fork_dir = STATIC_MESHES / mesh_folder / "Materials"
    if not fork_dir.is_dir():
        raise SystemExit(f"missing fork dir {fork_dir}")

    rows = committed_rows_for_package(texture_package)
    synced = 0
    missing = 0
    for fork_mat in sorted(fork_dir.glob("*.mat")):
        if not is_urp_lit_fork(fork_mat):
            continue
        stem = fork_mat.stem.lower()
        canonical = rows.get(stem)
        if canonical is None or not canonical.is_file():
            print(f"missing committed row for {texture_package}.{fork_mat.stem}", file=sys.stderr)
            missing += 1
            continue
        shutil.copy2(canonical, fork_mat)
        synced += 1
        print(f"synced {fork_mat.relative_to(REPO)} <- {canonical.relative_to(REPO)}")
    print(f"sync-staticmesh-package-forks: package={texture_package} synced={synced} missing={missing}")
    return 1 if missing > 0 else 0


def main() -> int:
    if len(sys.argv) < 2:
        print("usage: sync-staticmesh-package-forks.py <texture_package> [MeshFolder]", file=sys.stderr)
        return 2
    pkg = sys.argv[1]
    mesh = sys.argv[2] if len(sys.argv) > 2 else None
    return sync_package(pkg, mesh)


if __name__ == "__main__":
    raise SystemExit(main())