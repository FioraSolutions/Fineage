#!/usr/bin/env python3
"""Write StaticMesh/*.props.txt from committed Meta TSVs (no retail .usx on disk).

Uses ue2-staticmesh-material-slots.tsv for qualified Material= refs and slot order, and
ue2-staticmesh-collision-index.tsv for per-slot EnableCollision and UseSimple*Collision tail.
Only writes meshes that have a committed FBX under Assets/Resources/Data/StaticMeshes/<pkg>/.
"""
from __future__ import annotations

import argparse
import re
import sys
import uuid
from collections import defaultdict
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
SLOTS_TSV = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/World/ue2-staticmesh-material-slots.tsv"
COLLISION_TSV = (
    REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/StaticMeshes/ue2-staticmesh-collision-index.tsv"
)
STATIC_MESHES = REPO / "l2-unity/Assets/Resources/Data"
META_TEMPLATE = (
    REPO
    / "l2-unity/Assets/Resources/Data/StaticMeshes/Oren_HDT_S/StaticMesh/badak.props.txt.meta"
)


def parse_collision(path: Path) -> dict[str, dict]:
    out: dict[str, dict] = {}
    lines = path.read_text(encoding="utf-8").splitlines()
    if not lines:
        return out
    header = lines[0].split("\t")
    has_cm = len(header) >= 8 and header[6].lower() == "hascollisionmodel"
    for line in lines[1:]:
        if not line.strip():
            continue
        cols = line.split("\t")
        if len(cols) < 7:
            continue
        full_ref = cols[0]
        slots_raw = cols[7] if has_cm else cols[6]
        slots: list[tuple[str, bool]] = []
        if slots_raw:
            for item in slots_raw.split(","):
                if not item:
                    continue
                name, _, ec = item.rpartition(":")
                if not _:
                    raise SystemExit(f"bad collision slot {item!r} in {full_ref}")
                slots.append((name, ec == "1"))
        out[full_ref.lower()] = {
            "use_simple_box": cols[3] == "1",
            "use_simple_line": cols[4] == "1",
            "use_simple_karma": cols[5] == "1",
            "slots": slots,
        }
    return out


def parse_slots(path: Path) -> dict[str, list[tuple[int, str, str]]]:
    """mesh_ref -> [(slot_index, material_class, material_path)]"""
    out: dict[str, list[tuple[int, str, str]]] = defaultdict(list)
    for line in path.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        cols = line.split("\t")
        if len(cols) < 8:
            continue
        mesh_ref, _pkg, _sway, _freq, _angle, slot_s, mat_class, mat_path = cols[:8]
        out[mesh_ref.lower()].append((int(slot_s), mat_class.strip(), mat_path.strip()))
    for key in out:
        out[key].sort(key=lambda x: x[0])
    return out


def mesh_name_from_ref(mesh_ref: str) -> str:
    return mesh_ref.split(".")[-1]


def package_folder_name(mesh_ref: str) -> str:
    parts = mesh_ref.split(".")
    return parts[-2] if len(parts) >= 2 else parts[0]


def find_pkg_dir(pkg_name: str) -> Path | None:
    root = STATIC_MESHES / "StaticMeshes"
    direct = root / pkg_name
    if direct.is_dir():
        return direct
    lower = pkg_name.lower()
    for child in root.iterdir():
        if child.is_dir() and child.name.lower() == lower:
            return child
    return None


def find_fbx_path(pkg_dir: Path, mesh_name: str) -> Path | None:
    direct = pkg_dir / f"{mesh_name}.fbx"
    if direct.is_file():
        return direct
    lower = mesh_name.lower()
    for fbx in pkg_dir.glob("*.fbx"):
        if fbx.stem.lower() == lower:
            return fbx
    return None


def render_props(
    slot_rows: list[tuple[int, str, str]],
    collision: dict | None,
) -> str:
    if not slot_rows:
        raise ValueError("no slot rows")
    max_idx = max(i for i, _, _ in slot_rows)
    by_idx = {i: (cls, path) for i, cls, path in slot_rows}
    if len(by_idx) != len(slot_rows):
        raise ValueError("duplicate slot_index in material-slots rows")
    count = max_idx + 1
    lines = [f"Materials[{count}] =", "{"]
    for i in range(count):
        lines.append(f"    Materials[{i}] =")
        lines.append("    {")
        if i not in by_idx:
            lines.append("        Material = None")
            lines.append("        EnableCollision = false")
        else:
            mat_class, mat_path = by_idx[i]
            lines.append(f"        Material = {mat_class}'{mat_path}'")
            ec = True
            if collision and i < len(collision["slots"]):
                ec = collision["slots"][i][1]
            lines.append(f"        EnableCollision = {'true' if ec else 'false'}")
        lines.append("    }")
    lines.append("}")
    ub = collision["use_simple_box"] if collision else False
    ul = collision["use_simple_line"] if collision else False
    uk = collision["use_simple_karma"] if collision else False
    lines.append(f"UseSimpleLineCollision = {'true' if ul else 'false'}")
    lines.append(f"UseSimpleBoxCollision = {'true' if ub else 'false'}")
    lines.append(f"UseSimpleKarmaCollision = {'true' if uk else 'false'}")
    lines.append("UseVertexColor = false")
    lines.append("InternalVersion = 0")
    lines.append("")
    return "\n".join(lines)


def clone_meta(dest: Path) -> None:
    meta = dest.with_suffix(dest.suffix + ".meta")
    if meta.is_file():
        return
    if not META_TEMPLATE.is_file():
        raise SystemExit(f"meta template missing: {META_TEMPLATE}")
    text = META_TEMPLATE.read_text(encoding="utf-8")
    text = re.sub(r"^guid: .+$", f"guid: {uuid.uuid4().hex}", text, count=1, flags=re.M)
    meta.write_text(text, encoding="utf-8")


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument(
        "--mesh-packages",
        help="comma-separated static mesh package folder names (e.g. GL_CV_S,SSQ_dungeon_S)",
    )
    ap.add_argument("--rewrite", action="store_true", help="overwrite existing props")
    ap.add_argument("--check", action="store_true", help="exit 1 if any expected props missing")
    ap.add_argument("--dry-run", action="store_true")
    args = ap.parse_args(argv)

    if not SLOTS_TSV.is_file() or not COLLISION_TSV.is_file():
        print("missing meta TSV", file=sys.stderr)
        return 2

    collision_by_ref = parse_collision(COLLISION_TSV)
    slots_by_ref = parse_slots(SLOTS_TSV)

    pkg_filter: set[str] | None = None
    if args.mesh_packages:
        pkg_filter = {p.strip().lower() for p in args.mesh_packages.split(",") if p.strip()}

    written = 0
    missing_collision: list[str] = []
    missing_slots: list[str] = []
    skipped_existing = 0

    targets: set[str] = set()
    sm_root = STATIC_MESHES / "StaticMeshes"
    for pkg_dir in sorted(sm_root.iterdir()):
        if not pkg_dir.is_dir():
            continue
        if pkg_filter and pkg_dir.name.lower() not in pkg_filter:
            continue
        for fbx in pkg_dir.glob("*.fbx"):
            mesh = fbx.stem
            pkg_key = pkg_dir.name.lower()
            for ref in slots_by_ref:
                if ref.endswith("." + mesh.lower()) and package_folder_name(ref).lower() == pkg_key:
                    targets.add(ref)
                    break
            else:
                # fallback: package.mesh
                targets.add(f"{pkg_dir.name}.{mesh}".lower())

    for mesh_ref_l in sorted(targets):
        pkg_name = package_folder_name(mesh_ref_l)
        mesh_name = mesh_name_from_ref(mesh_ref_l)
        pkg_dir = find_pkg_dir(pkg_name)
        if pkg_dir is None:
            continue
        fbx_path = find_fbx_path(pkg_dir, mesh_name)
        if fbx_path is None:
            continue
        mesh_name = fbx_path.stem

        slot_rows = slots_by_ref.get(mesh_ref_l)
        if not slot_rows:
            missing_slots.append(mesh_ref_l)
            continue
        coll = collision_by_ref.get(mesh_ref_l)
        if coll is None:
            missing_collision.append(mesh_ref_l)
            continue

        dest_dir = pkg_dir / "StaticMesh"
        dest = dest_dir / f"{mesh_name}.props.txt"
        if dest.is_file() and not args.rewrite:
            skipped_existing += 1
            continue

        body = render_props(slot_rows, coll)
        if args.dry_run:
            print(f"would write {dest.relative_to(REPO)} ({len(slot_rows)} slot rows)")
            written += 1
            continue
        dest_dir.mkdir(parents=True, exist_ok=True)
        dest.write_text(body, encoding="utf-8")
        clone_meta(dest)
        written += 1

    print(f"props written: {written}, skipped existing: {skipped_existing}")
    if missing_slots:
        print(f"WARNING: {len(missing_slots)} meshes missing material-slots rows", file=sys.stderr)
    if missing_collision:
        print(f"WARNING: {len(missing_collision)} meshes missing collision-index rows", file=sys.stderr)

    if args.check:
        gaps = 0
        for pkg_dir in sorted(sm_root.iterdir()):
            if not pkg_dir.is_dir():
                continue
            if pkg_filter and pkg_dir.name.lower() not in pkg_filter:
                continue
            for fbx in pkg_dir.glob("*.fbx"):
                dest = pkg_dir / "StaticMesh" / f"{fbx.stem}.props.txt"
                if not dest.is_file():
                    print(f"MISSING {dest.relative_to(REPO)}", file=sys.stderr)
                    gaps += 1
        return 1 if gaps else 0

    return 0


if __name__ == "__main__":
    raise SystemExit(main())