#!/usr/bin/env python3
"""CI: committed StaticMesh FBX must carry geometry for every named UE2 Materials[] slot.

Uses ue2-staticmesh-collision-index.tsv (same order as runtime) and shipped-tile mesh refs
from TileStreamingManifest (same scope as check-tile-staticmesh-parity.py).

Refs #2726.
"""
from __future__ import annotations

import argparse
import importlib.util
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
INDEX = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/StaticMeshes/ue2-staticmesh-collision-index.tsv"
STATIC_MESHES = REPO / "l2-unity/Assets/Resources/Data/StaticMeshes"

sys.path.insert(0, str(REPO / "tools" / "interlude"))
from fbx_meter_patch import Node, parse  # noqa: E402

_PARITY_SPEC = importlib.util.spec_from_file_location(
    "check_tile_staticmesh_parity",
    REPO / "scripts/check-tile-staticmesh-parity.py",
)
parity = importlib.util.module_from_spec(_PARITY_SPEC)
assert _PARITY_SPEC.loader is not None
sys.modules["check_tile_staticmesh_parity"] = parity
_PARITY_SPEC.loader.exec_module(parity)


def _s(x):
    x = getattr(x, "value", x)
    return x.decode() if isinstance(x, bytes) else x


def polygons(indices):
    out, poly = [], []
    for i in indices:
        if i < 0:
            poly.append(~i)
            out.append(poly)
            poly = []
        else:
            poly.append(i)
    return out


def material_poly_counts(geom: Node) -> list[int]:
    pn = geom.first("PolygonVertexIndex")
    if not pn or not pn.props:
        return []
    polys = polygons(pn.props[0].value)
    layer = geom.first("LayerElementMaterial")
    if layer is None:
        return [len(polys)]
    ref = layer.first("ReferenceInformationType")
    mapping = layer.first("MappingInformationType")
    mats = layer.first("Materials")
    mi = layer.first("MaterialIndices")
    if ref is None or mapping is None or mats is None or not mats.props:
        return []
    mat_data = mats.props[0].value
    if _s(mapping.props[0]) == "ByPolygon" and _s(ref.props[0]) == "IndexToDirect":
        indices = mi.props[0].value if mi is not None and mi.props else mat_data
        if len(indices) != len(polys):
            return []
        max_id = max(indices) if indices else -1
        counts = [0] * (max_id + 1)
        for ix in indices:
            if ix >= 0:
                counts[ix] += 1
        return counts
    if _s(mapping.props[0]) == "AllSame":
        return [len(polys)]
    return []


def geometry_polygon_count(geom: Node) -> int:
    pn = geom.first("PolygonVertexIndex")
    if not pn or not pn.props:
        return 0
    return len(polygons(pn.props[0].value))


def fbx_slot_counts(fbx: Path) -> list[int]:
    version, nodes, _, _ = parse(str(fbx))
    root = Node("", [], nodes, wide=version >= 7500)
    objects = root.first("Objects")
    best: list[int] = []
    best_polys = -1
    for obj in objects.children if objects else []:
        if obj.name != "Geometry":
            continue
        poly_count = geometry_polygon_count(obj)
        geom_counts = material_poly_counts(obj)
        if poly_count > best_polys and geom_counts:
            best_polys = poly_count
            best = geom_counts
    return best


def load_collision_slots() -> dict[str, list[str]]:
    out: dict[str, list[str]] = {}
    for raw in INDEX.read_text(encoding="utf-8").splitlines()[1:]:
        if not raw.strip():
            continue
        cols = raw.split("\t")
        full_ref = cols[0]
        slots_raw = cols[7] if len(cols) > 7 else cols[6]
        names: list[str] = []
        for item in slots_raw.split(","):
            if not item:
                continue
            name = item.rsplit(":", 1)[0]
            names.append(name)
        out[full_ref.lower()] = names
    return out


def package_folder(package: str) -> Path | None:
    for child in STATIC_MESHES.iterdir():
        if child.is_dir() and child.name.lower() == package.lower():
            return child
    return None


def check_mesh(full_ref: str, slots: list[str], folder: Path) -> list[str]:
    mesh_name = full_ref.split(".", 1)[1]
    fbx = folder / f"{mesh_name}.fbx"
    if not fbx.is_file():
        return []
    try:
        counts = fbx_slot_counts(fbx)
    except Exception as exc:  # pragma: no cover
        return [f"{fbx.relative_to(REPO)}: parse failed: {exc}"]
    if len(counts) != len(slots):
        return [
            f"{fbx.relative_to(REPO)}: FBX material groups={len(counts)} UE2 slots={len(slots)}"
        ]
    problems = []
    for i, name in enumerate(slots):
        if not name:
            continue
        if i >= len(counts) or counts[i] == 0:
            problems.append(f"{fbx.relative_to(REPO)}: empty slot {i} ({name})")
    return problems


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--self-test", action="store_true")
    args = parser.parse_args()
    if args.self_test:
        gate = REPO / "l2-unity/Assets/Resources/Data/StaticMeshes/Castle_Kent_s/Main_Gate_Tower.fbx"
        counts = fbx_slot_counts(gate)
        assert len(counts) == 25 and counts[17] == 34, counts
        print("self-test ok")
        return 0

    index = load_collision_slots()
    problems: list[str] = []
    checked = 0
    seen: set[str] = set()
    tiles = parity.load_shipped_tile_ids()

    for key in parity.collect_sma_refs(tiles, parity.MAPS):
        ref = key.ue2_ref
        if ref.lower() in seen:
            continue
        seen.add(ref.lower())
        folder = package_folder(key.package)
        if folder is None:
            continue
        slots = index.get(ref.lower())
        if not slots:
            continue
        fbx = folder / f"{key.mesh_name}.fbx"
        if not fbx.is_file():
            continue
        checked += 1
        problems.extend(check_mesh(ref, slots, folder))

    for line in problems:
        print("FAIL", line)
    print(f"ue2 staticmesh fbx slot geometry: checked={checked} failed={len(problems)}")
    if problems:
        print(
            "Re-export the mesh from retail .usx (tools/interlude/run_mac_tile_bake.sh meshes) "
            "or repair with tools/interlude/graft_castle_kent_in_wall_panel.py when kit geometry matches.",
            file=sys.stderr,
        )
    return 1 if problems else 0


if __name__ == "__main__":
    raise SystemExit(main())