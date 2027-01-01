#!/usr/bin/env python3
"""Dry-run audit: map static mesh slots that would change under committed-mat binding (#2842).

Reports slots where the default props material would replace a null slot or a URP Lit fork under
StaticMeshes/*/Materials/. Actor Skins[] overrides are applied first and are not overwritten.
"""
from __future__ import annotations

import re
import sys
from collections import Counter, defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
MAPS = ROOT / "l2-unity/Assets/Resources/Data/Maps"
SLOTS_TSV = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/World/ue2-staticmesh-material-slots.tsv"
COMMITTED_TSV = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/staticmesh-material-committed-mat.tsv"
ROLE_TSV = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/staticmesh-material-shader-role.tsv"
URP_LIT = "933532a4fcc9baf4fa0491de14d08ed7"
TREE_LEAF_GUID = "c4d8a2e17b5f4c93a6e0d1f284b7590a"

STATIC_MESH_BEGIN = re.compile(r"^Begin Actor Class=StaticMeshActor Name=(.+)$")
STATIC_MESH_LINE = re.compile(r"^StaticMesh=StaticMesh'([^']+)'$")
SKIN_LINE = re.compile(
    r"^Skins\((\d+)\)\s*=\s*(?:Material|Texture|Shader)'([^']+)'$",
    re.IGNORECASE,
)
SHADER_GUID_RE = re.compile(
    r"m_Shader: \{fileID: [-]?\d+, guid: ([0-9a-f]{32}), type: 3\}"
)


def load_committed() -> dict[tuple[str, str], str]:
    out: dict[tuple[str, str], str] = {}
    for line in COMMITTED_TSV.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        pkg, name, asset = line.split("\t", 2)
        out[(pkg.lower(), name.lower())] = asset.strip().replace("\\", "/")
    return out


def load_roles() -> dict[tuple[str, str], str]:
    out: dict[tuple[str, str], str] = {}
    for line in ROLE_TSV.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        pkg, name, role = line.split("\t", 2)
        out[(pkg.lower(), name.lower())] = role.strip()
    return out


def load_slots_by_mesh() -> dict[str, list[tuple[int, str]]]:
    """mesh_qualified -> [(slot_index, ue_material_path)]."""
    grouped: dict[str, list[tuple[int, str]]] = defaultdict(list)
    for line in SLOTS_TSV.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        cells = line.split("\t")
        if len(cells) < 8:
            continue
        mesh_q = mesh_slot_key(cells[0].strip())
        slot = int(cells[5])
        ue_ref = cells[7].strip()
        grouped[mesh_q].append((slot, ue_ref))
    for mesh_q in grouped:
        grouped[mesh_q].sort(key=lambda x: x[0])
    return grouped


def mesh_slot_key(mesh_ref: str) -> str:
    parts = mesh_ref.split(".")
    if len(parts) >= 2:
        return parts[0].lower() + "." + ".".join(parts[1:])
    return mesh_ref.lower()


def parse_ue_ref(ue_ref: str) -> tuple[str, str]:
    if "." not in ue_ref:
        return ue_ref.lower(), ue_ref.lower()
    pkg, name = ue_ref.rsplit(".", 1)
    return pkg.lower(), name.lower()


def mat_shader_guid(mat_path: Path) -> str | None:
    if not mat_path.is_file():
        return None
    text = mat_path.read_text(encoding="utf-8", errors="replace")
    m = SHADER_GUID_RE.search(text)
    return m.group(1) if m else None


def is_staticmesh_urp_lit_fork(mat_path: Path) -> bool:
    rel = mat_path.as_posix()
    if "/Data/StaticMeshes/" not in rel or "/Materials/" not in rel:
        return False
    return mat_shader_guid(mat_path) == URP_LIT


def iter_t3d_actors(t3d: Path):
    actor_name = None
    static_mesh: str | None = None
    skins: dict[int, str] = {}
    for raw in t3d.read_text(encoding="utf-8", errors="replace").splitlines():
        line = raw.strip()
        m = STATIC_MESH_BEGIN.match(line)
        if m:
            if actor_name and static_mesh:
                yield actor_name, static_mesh, dict(skins)
            actor_name = m.group(1).strip()
            static_mesh = None
            skins = {}
            continue
        if actor_name is None:
            continue
        if line.startswith("End Actor"):
            if static_mesh:
                yield actor_name, static_mesh, dict(skins)
            actor_name = None
            static_mesh = None
            skins = {}
            continue
        sm = STATIC_MESH_LINE.match(line)
        if sm:
            static_mesh = sm.group(1)
            continue
        sk = SKIN_LINE.match(line)
        if sk:
            skins[int(sk.group(1))] = sk.group(2)
    if actor_name and static_mesh:
        yield actor_name, static_mesh, skins


def load_urp_lit_fork_index() -> dict[str, Path]:
    """Short material name -> fork .mat under StaticMeshes/*/Materials/ (URP Lit only)."""
    static_root = ROOT / "l2-unity/Assets/Resources/Data/StaticMeshes"
    index: dict[str, Path] = {}
    for mat_path in static_root.glob("*/Materials/*.mat"):
        if not is_staticmesh_urp_lit_fork(mat_path):
            continue
        short = mat_path.stem.lower()
        index.setdefault(short, mat_path)
    return index


def main() -> int:
    committed = load_committed()
    roles = load_roles()
    slots_by_mesh = load_slots_by_mesh()
    urp_forks = load_urp_lit_fork_index()

    changes: list[str] = []
    skipped_override = 0
    actors_seen = 0
    non_urp_changes: list[str] = []

    for tile_dir in sorted(MAPS.iterdir()):
        if not tile_dir.is_dir() or "_" not in tile_dir.name:
            continue
        t3d = tile_dir / "Meta" / f"{tile_dir.name}.t3d"
        if not t3d.is_file():
            continue
        tile = tile_dir.name
        for actor_name, mesh_ref, skins in iter_t3d_actors(t3d):
            actors_seen += 1
            mesh_key = mesh_slot_key(mesh_ref)
            slot_rows = slots_by_mesh.get(mesh_key)
            if not slot_rows:
                continue
            mesh_pkg_folder = mesh_ref.split(".")[0]
            for slot, default_ue in slot_rows:
                if slot in skins:
                    skipped_override += 1
                    continue
                pkg, short = parse_ue_ref(default_ue)
                canonical = committed.get((pkg, short))
                if not canonical:
                    continue
                canon_path = ROOT / "l2-unity" / canonical
                if not canon_path.is_file():
                    changes.append(
                        f"{tile}\t{actor_name}\t{mesh_ref}\tslot{slot}\tMISSING_CANONICAL\t{canonical}"
                    )
                    continue
                fork_mat = urp_forks.get(short)
                would_change = fork_mat is not None
                if not would_change:
                    continue
                role = roles.get((pkg, short), "")
                leaf_note = ""
                if role == "tree_leaf":
                    guid = mat_shader_guid(canon_path)
                    if guid != TREE_LEAF_GUID:
                        leaf_note = f" [WARN: canonical not TreeLeafModulate2X guid={guid}]"
                line = (
                    f"{tile}\t{actor_name}\t{mesh_ref}\tslot{slot}\t"
                    f"{fork_mat.relative_to(ROOT) if fork_mat else '?'}\t->\t{canonical}{leaf_note}"
                )
                changes.append(line)
                if fork_mat and not is_staticmesh_urp_lit_fork(fork_mat):
                    non_urp_changes.append(line)

    by_mesh = Counter()
    by_mat = Counter()
    for row in changes:
        parts = row.split("\t")
        if len(parts) >= 4:
            by_mesh[parts[2]] += 1
        if "->" in row:
            target = row.split("->", 1)[1].strip().split()[0]
            by_mat[target] += 1

    print("=== Map static mesh committed-mat binding dry-run (#2842) ===")
    print(f"actors_scanned={actors_seen} slot_replacements={len(changes)} actor_skin_skips={skipped_override}")
    print(f"unique_meshes_affected={len(by_mesh)} unique_target_materials={len(by_mat)}")
    if by_mesh:
        print("\nTop meshes by slot replacements:")
        for mesh, count in by_mesh.most_common(25):
            print(f"  {count}\t{mesh}")
    if by_mat:
        print("\nTop target committed materials:")
        for mat, count in by_mat.most_common(25):
            print(f"  {count}\t{mat}")
    if changes:
        print("\nSample changes (first 40):")
        for row in changes[:40]:
            print(row)
        if len(changes) > 40:
            print(f"... and {len(changes) - 40} more")
    else:
        print("\nNo URP Lit StaticMeshes/Materials forks would change (unexpected if #2842 still reproduces).")

    if non_urp_changes:
        print("\nERROR: non-URP-Lit-fork replacements detected:", file=sys.stderr)
        for row in non_urp_changes[:20]:
            print(row, file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())