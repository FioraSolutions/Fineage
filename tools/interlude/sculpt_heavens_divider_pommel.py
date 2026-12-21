#!/usr/bin/env python3
"""Sculpt a 3D pommel for Heaven's Divider (itemId 6372, heavens_divider_m00_wp.fbx).

Issue #2631: in the original Interlude LineageWeapons.ukx, the pommel under the handle
(connected component 1: vertices 69..76, polygons 128..133) is a flat 2D 6-triangle card
at Z = +0.00007 m (Z = +0.00347 UU, dZ = 0) sticking out of the open handle end.

This tool replaces ONLY that flat 2D pommel component with a closed, manifold 3D faceted
dome with beveled steel sides that caps the handle end, while leaving the entire blade,
crossguard, handle (component 0), sockets (Sword_Base / Sword_Tip), material binding, and
Unity mesh fileID untouched.

Usage:
  python3 tools/interlude/sculpt_heavens_divider_pommel.py          # apply in-place
  python3 tools/interlude/sculpt_heavens_divider_pommel.py --check  # verify already sculpted
"""
from __future__ import annotations

import math
import sys
from collections import Counter
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(REPO / "tools" / "interlude"))
from fbx_meter_patch import Node, parse, serialize  # noqa: E402

MODEL_PATH = REPO / "l2-unity/Assets/Resources/Data/Animations/LineageWeapons/Models/heavens_divider_m00_wp.fbx"

# Pommel texture center in heavens_divider_t00_wp.png (U in [0.76, 0.97], V in [0.49, 0.57])
DOME_CENTER_UV = (0.869, 0.528)
BASE_CENTER_UV = (0.869, 0.489)
SIDE_UV_INSET = 0.14  # pull side-bevel UVs slightly inward into painted metal to avoid black-border bleed


def _parse_polys(raw_idx):
    polys, poly = [], []
    for idx in raw_idx:
        if idx < 0:
            poly.append(~idx)
            polys.append(poly)
            poly = []
        else:
            poly.append(idx)
    return polys


def _components(nv: int, polys):
    adj = {i: set() for i in range(nv)}
    for p in polys:
        for u, v in zip(p, p[1:] + p[:1]):
            adj[u].add(v)
            adj[v].add(u)
    seen = set()
    comps = []
    for i in range(nv):
        if i in seen:
            continue
        stack = [i]
        comp = []
        while stack:
            u = stack.pop()
            if u in seen:
                continue
            seen.add(u)
            comp.append(u)
            stack.extend(adj[u] - seen)
        comps.append(comp)
    comps.sort(key=len)
    return comps


def _face_normal(pts, i0: int, i1: int, i2: int):
    p0, p1, p2 = pts[i0], pts[i1], pts[i2]
    ax, ay, az = p1[0] - p0[0], p1[1] - p0[1], p1[2] - p0[2]
    bx, by, bz = p2[0] - p0[0], p2[1] - p0[1], p2[2] - p0[2]
    nx, ny, nz = ay * bz - az * by, az * bx - ax * bz, ax * by - ay * bx
    ln = math.sqrt(nx * nx + ny * ny + nz * nz) or 1.0
    return (nx / ln, ny / ln, nz / ln)


def _normalize(v):
    ln = math.sqrt(v[0] * v[0] + v[1] * v[1] + v[2] * v[2]) or 1.0
    return (v[0] / ln, v[1] / ln, v[2] / ln)


def _inset_uv(uv, center=DOME_CENTER_UV, t=SIDE_UV_INSET):
    return (uv[0] + (center[0] - uv[0]) * t, uv[1] + (center[1] - uv[1]) * t)


def check_sculpted(path: Path) -> list[str]:
    problems = []
    version, nodes, _orig, _foff = parse(str(path))
    root = Node("", [], nodes, wide=version >= 7500)
    geom = next((o for o in root.first("Objects").children if o.name == "Geometry"), None)
    if geom is None:
        return ["missing Geometry node"]
    verts_flat = geom.first("Vertices").props[0].value
    polys = _parse_polys(geom.first("PolygonVertexIndex").props[0].value)
    nv = len(verts_flat) // 3
    pts = [(verts_flat[3 * i], verts_flat[3 * i + 1], verts_flat[3 * i + 2]) for i in range(nv)]
    comps = _components(nv, polys)
    if len(comps) != 2:
        problems.append(f"expected 2 connected components, got {len(comps)}")
        return problems
    pommel = set(comps[0])
    zs = [pts[i][2] for i in pommel]
    z_span = max(zs) - min(zs)
    if z_span < 0.015:
        problems.append(f"pommel Z thickness too small ({z_span:.5f} m < 0.015 m)")
    edges = Counter()
    for p in polys:
        if set(p).issubset(pommel):
            for a, b in zip(p, p[1:] + p[:1]):
                edges[tuple(sorted((a, b)))] += 1
    non_manifold = [e for e, c in edges.items() if c != 2]
    if non_manifold:
        problems.append(f"pommel has {len(non_manifold)} non-manifold/open edges")
    return problems


def sculpt(path: Path) -> None:
    version, nodes, orig, footer_off = parse(str(path))
    footer = orig[footer_off:] if isinstance(footer_off, int) else footer_off
    root = Node("", [], nodes, wide=version >= 7500)
    geom = next(o for o in root.first("Objects").children if o.name == "Geometry")

    verts_flat = list(geom.first("Vertices").props[0].value)
    polys = _parse_polys(geom.first("PolygonVertexIndex").props[0].value)
    nv = len(verts_flat) // 3
    pts = [(verts_flat[3 * i], verts_flat[3 * i + 1], verts_flat[3 * i + 2]) for i in range(nv)]

    comps = _components(nv, polys)
    assert len(comps) == 2 and len(comps[0]) == 8, f"Expected original 8-vert flat pommel, got {[len(c) for c in comps]}"
    pommel_verts = set(comps[0])
    assert pommel_verts == set(range(69, 77)), f"Unexpected pommel vertex indices: {sorted(pommel_verts)}"
    pommel_polys = {pi for pi, p in enumerate(polys) if set(p) & pommel_verts}
    assert pommel_polys == set(range(128, 134)), f"Unexpected pommel polygon indices: {sorted(pommel_polys)}"

    uv_layer = geom.first("LayerElementUV")
    uvs_flat = list(uv_layer.first("UV").props[0].value)
    uv_idx = list(uv_layer.first("UVIndex").props[0].value)
    uvs = [(uvs_flat[2 * i], uvs_flat[2 * i + 1]) for i in range(len(uvs_flat) // 2)]

    norm_layer = geom.first("LayerElementNormal")
    norms_flat = list(norm_layer.first("Normals").props[0].value)

    smooth_layer = geom.first("LayerElementSmoothing")
    smooth_vals = list(smooth_layer.first("Smoothing").props[0].value)

    vert_uv_index = {}
    corner = 0
    for pi, p in enumerate(polys):
        for k, v in enumerate(p):
            if v in pommel_verts:
                vert_uv_index[v] = uv_idx[corner + k]
        corner += len(p)

    # Preserve component 0 (blade, crossguard, handle) untouched
    old_to_new = {}
    new_pts = []
    for i in range(nv):
        if i not in pommel_verts:
            old_to_new[i] = len(new_pts)
            new_pts.append(pts[i])

    new_polys = []
    new_uv_idx = []
    new_norms = []
    new_smooth = []

    corner = 0
    for pi, p in enumerate(polys):
        n_c = len(p)
        if pi not in pommel_polys:
            new_polys.append([old_to_new[v] for v in p])
            new_uv_idx.extend(uv_idx[corner : corner + n_c])
            new_norms.extend(norms_flat[3 * corner : 3 * (corner + n_c)])
            new_smooth.append(smooth_vals[pi])
        corner += n_c

    # Perimeter loop (CCW viewed from +Z), matching original Interlude silhouette
    ring_spec = [
        (-0.13059, 0.00020, 0.0110, BASE_CENTER_UV),       # 0: base center (caps handle Z=±0.01055)
        (pts[74][0], pts[74][1], 0.0068, vert_uv_index[74]),  # 1: base-right
        (pts[76][0], pts[76][1], 0.0032, vert_uv_index[76]),  # 2: flare-right
        (pts[75][0], pts[75][1], 0.0038, vert_uv_index[75]),  # 3: shoulder-right
        (pts[73][0], pts[73][1], 0.0034, vert_uv_index[73]),  # 4: tip-right
        (pts[72][0], pts[72][1], 0.0034, vert_uv_index[72]),  # 5: tip-left
        (pts[69][0], pts[69][1], 0.0038, vert_uv_index[69]),  # 6: shoulder-left
        (pts[70][0], pts[70][1], 0.0032, vert_uv_index[70]),  # 7: flare-left
        (pts[71][0], pts[71][1], 0.0068, vert_uv_index[71]),  # 8: base-left
    ]

    new_uvs = list(uvs)
    base_center_uv_i = len(new_uvs)
    new_uvs.append(BASE_CENTER_UV)
    dome_center_uv_i = len(new_uvs)
    new_uvs.append(DOME_CENTER_UV)

    ring_uv_indices = [base_center_uv_i if isinstance(sp[3], tuple) else sp[3] for sp in ring_spec]
    side_uv_indices = []
    for ui in ring_uv_indices:
        side_uv_indices.append(len(new_uvs))
        new_uvs.append(_inset_uv(new_uvs[ui]))

    front_ring, back_ring = [], []
    for x, y, zh, _ in ring_spec:
        front_ring.append(len(new_pts))
        new_pts.append((x, y, +zh))
    for x, y, zh, _ in ring_spec:
        back_ring.append(len(new_pts))
        new_pts.append((x, y, -zh))

    front_center = len(new_pts)
    new_pts.append((-0.1465, 0.00020, +0.0135))
    back_center = len(new_pts)
    new_pts.append((-0.1465, 0.00020, -0.0135))

    N = len(ring_spec)

    # Smooth vertex normals for front dome and back dome separately (crisp bevel edge at rim)
    front_tris = [(front_center, front_ring[i], front_ring[(i + 1) % N], i) for i in range(N)]
    back_tris = [(back_center, back_ring[(i + 1) % N], back_ring[i], i) for i in range(N)]

    def smooth_normals(tris):
        acc = {}
        for v0, v1, v2, _ in tris:
            n = _face_normal(new_pts, v0, v1, v2)
            for v in (v0, v1, v2):
                prev = acc.get(v, (0.0, 0.0, 0.0))
                acc[v] = (prev[0] + n[0], prev[1] + n[1], prev[2] + n[2])
        return {v: _normalize(val) for v, val in acc.items()}

    fn_map = smooth_normals(front_tris)
    bn_map = smooth_normals(back_tris)

    for v0, v1, v2, i in front_tris:
        j = (i + 1) % N
        new_polys.append([v0, v1, v2])
        new_uv_idx.extend([dome_center_uv_i, ring_uv_indices[i], ring_uv_indices[j]])
        for v in (v0, v1, v2):
            new_norms.extend(fn_map[v])
        new_smooth.append(2)

    for v0, v1, v2, i in back_tris:
        j = (i + 1) % N
        new_polys.append([v0, v1, v2])
        new_uv_idx.extend([dome_center_uv_i, ring_uv_indices[j], ring_uv_indices[i]])
        for v in (v0, v1, v2):
            new_norms.extend(bn_map[v])
        new_smooth.append(4)

    # Side bevel wall with crisp outward normals and inset metallic UVs
    for i in range(N):
        j = (i + 1) % N
        for v0, v1, v2, u0, u1, u2 in (
            (front_ring[i], back_ring[i], back_ring[j], side_uv_indices[i], side_uv_indices[i], side_uv_indices[j]),
            (front_ring[i], back_ring[j], front_ring[j], side_uv_indices[i], side_uv_indices[j], side_uv_indices[j]),
        ):
            n = _face_normal(new_pts, v0, v1, v2)
            new_polys.append([v0, v1, v2])
            new_uv_idx.extend([u0, u1, u2])
            new_norms.extend(n * 3)
            new_smooth.append(8)

    geom.first("Vertices").props[0].value = [c for pt in new_pts for c in pt]
    new_raw_idx = []
    for p in new_polys:
        new_raw_idx.extend(p[:-1])
        new_raw_idx.append(~p[-1])
    geom.first("PolygonVertexIndex").props[0].value = new_raw_idx

    edges_node = geom.first("Edges")
    if edges_node is not None:
        seen_e = set()
        edge_indices = []
        c_idx = 0
        for p in new_polys:
            m = len(p)
            for k in range(m):
                e = tuple(sorted((p[k], p[(k + 1) % m])))
                if e not in seen_e:
                    seen_e.add(e)
                    edge_indices.append(c_idx + k)
            c_idx += m
        edges_node.props[0].value = edge_indices

    uv_layer.first("UV").props[0].value = [c for u in new_uvs for c in u]
    uv_layer.first("UVIndex").props[0].value = new_uv_idx
    norm_layer.first("Normals").props[0].value = new_norms
    smooth_layer.first("Smoothing").props[0].value = new_smooth

    path.write_bytes(serialize(version, nodes, footer))


def main() -> int:
    if "--check" in sys.argv:
        problems = check_sculpted(MODEL_PATH)
        if problems:
            print("FAIL:", "; ".join(problems), file=sys.stderr)
            return 1
        print(f"OK: {MODEL_PATH.name} has sculpted 3D closed manifold pommel")
        return 0
    sculpt(MODEL_PATH)
    problems = check_sculpted(MODEL_PATH)
    if problems:
        print("FAIL after sculpt:", "; ".join(problems), file=sys.stderr)
        return 1
    print(f"Sculpted {MODEL_PATH.name} successfully")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
