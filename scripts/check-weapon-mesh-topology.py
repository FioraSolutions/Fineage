#!/usr/bin/env python3
"""CI guard: LineageWeapons FBX keep the original single-sided geometry with full UV coverage.

Issue #2452: a solidify pass thickened weapon meshes. It doubled the vertices and left the
UVIndex / normal / smoothing layers sized for the original polygons, so the added shell
sampled garbage UVs (inflated meshes, black spikes). Original weapons are single-sided and
render with double-sided materials (_Cull 0); they must not carry a solidify shell.

For every Geometry in l2-unity/Assets/Resources/Data/Animations/LineageWeapons/Models:
  * UVIndex (IndexToDirect) covers every polygon corner, and every index is in range;
  * ByPolygonVertex normal / smoothing layers cover every polygon corner;
  * no Python solidify shell: polygons alternating original (vertices < n/2) and shell
    copy (vertices >= n/2), which is how weapon_mesh_solidify.py wrote its output;
  * no Blender solidify shell: an offset duplicate of the surface whose boundary is
    stitched with side quads (rim edges shared by 3+ polygons).

Usage:
  python3 scripts/check-weapon-mesh-topology.py            # check committed models
  python3 scripts/check-weapon-mesh-topology.py --self-test
"""
from __future__ import annotations

import subprocess
import sys
import tempfile
from collections import Counter
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(REPO / "tools" / "interlude"))
from fbx_meter_patch import Node, parse  # noqa: E402

MODELS = "l2-unity/Assets/Resources/Data/Animations/LineageWeapons/Models"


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


def python_solidify_shell(polys, nv: int) -> bool:
    if nv % 2 or len(polys) < 2 or len(polys) % 2:
        return False
    half = nv // 2
    return all(
        max(polys[k]) < half and min(polys[k + 1]) >= half
        for k in range(0, len(polys), 2)
    )


def blender_solidify_shell(verts, polys) -> bool:
    nv = len(verts) // 3
    if nv < 4 or nv % 2 or len(polys) < 4:
        return False
    half = nv // 2
    edges = Counter()
    boundary = set()
    for p in polys:
        for a, b in zip(p, p[1:] + p[:1]):
            edges[tuple(sorted((a, b)))] += 1
    rim = [e for e, c in edges.items() if c >= 3]
    if not rim:
        return False
    # Every rim edge must join an original vertex with its shell copy (i <-> i + half),
    # or run along the shell; count pairs (i, i+half) that exist at all.
    pos = [tuple(round(verts[3 * i + k], 6) for k in range(3)) for i in range(nv)]
    first = set(pos[:half])
    dup = sum(1 for q in pos[half:] if q not in first)
    stitched = sum(1 for a, b in rim if abs(a - b) == half)
    return stitched >= max(3, len(rim) // 2) and dup >= half // 2


def check_geometry(geom: Node) -> list[str]:
    problems = []
    vn, pn = geom.first("Vertices"), geom.first("PolygonVertexIndex")
    if not vn or not pn or not vn.props or not pn.props:
        return problems
    verts = vn.props[0].value
    polys = polygons(pn.props[0].value)
    nv = len(verts) // 3
    corners = sum(len(p) for p in polys)
    if any(v >= nv for p in polys for v in p):
        problems.append("polygon vertex index out of range")
    for layer in geom.children:
        if layer.name == "LayerElementUV":
            ref = layer.first("ReferenceInformationType")
            uvi = layer.first("UVIndex")
            uv = layer.first("UV")
            if ref is not None and _s(ref.props[0]) == "IndexToDirect":
                if uvi is None or not uvi.props:
                    problems.append("UV layer without UVIndex")
                    continue
                idx = uvi.props[0].value
                if len(idx) != corners:
                    problems.append(f"UVIndex covers {len(idx)} of {corners} polygon corners")
                nuv = len(uv.props[0].value) // 2 if uv is not None and uv.props else 0
                if idx and (min(idx) < 0 or max(idx) >= nuv):
                    problems.append("UVIndex out of range")
            elif uv is not None and uv.props and len(uv.props[0].value) != 2 * corners:
                problems.append("direct UV array does not cover every polygon corner")
        elif layer.name in ("LayerElementNormal", "LayerElementSmoothing"):
            mp = layer.first("MappingInformationType")
            if mp is None or _s(mp.props[0]) != "ByPolygonVertex":
                continue
            ref = layer.first("ReferenceInformationType")
            indexed = ref is not None and _s(ref.props[0]) == "IndexToDirect"
            if indexed:
                arr = layer.first("NormalsIndex") or layer.first("Smoothing")
                count = len(arr.props[0].value) if arr is not None and arr.props else 0
            else:
                arr = layer.first("Normals") or layer.first("Smoothing")
                count = len(arr.props[0].value) if arr is not None and arr.props else 0
                if layer.name == "LayerElementNormal":
                    count //= 3
            if count != corners:
                problems.append(f"{layer.name} covers {count} of {corners} polygon corners")
    if python_solidify_shell(polys, nv):
        problems.append("Python solidify shell (original + offset copy)")
    elif blender_solidify_shell(verts, polys):
        problems.append("Blender solidify shell (rim stitched offset copy)")
    return problems


def check_file(path: Path) -> list[str]:
    version, nodes, _orig, _footer = parse(str(path))
    root = Node("", [], nodes, wide=version >= 7500)
    objects = root.first("Objects")
    problems = []
    for obj in objects.children if objects else []:
        if obj.name == "Geometry":
            problems.extend(check_geometry(obj))
    return problems


def self_test() -> int:
    """Old solidified blobs from git history must fail; restored files must pass."""
    cases = [
        ("3b59b59851", "training_gloves_m00_wp", True),   # Python solidify
        ("086ddf4144", "fist_blade_m00_wp", True),               # Blender 5.2 solidify
        ("3b59b59851^", "training_gloves_m00_wp", False),  # original
        ("b887822c90", "fist_blade_m00_wp", False),        # original
    ]
    failed = 0
    with tempfile.TemporaryDirectory() as tmp:
        for rev, name, expect_bad in cases:
            rel = f"{MODELS}/{name}.fbx"
            blob = subprocess.run(["git", "show", f"{rev}:{rel}"], cwd=REPO, capture_output=True)
            if blob.returncode:
                print(f"self-test: cannot read {rev}:{rel}")
                return 1
            p = Path(tmp) / f"{name}.fbx"
            p.write_bytes(blob.stdout)
            bad = bool(check_file(p))
            status = "ok" if bad == expect_bad else "FAIL"
            if bad != expect_bad:
                failed += 1
            print(f"self-test {status}: {rev}:{name} expect_bad={expect_bad} problems={check_file(p)}")
    return 1 if failed else 0


def main() -> int:
    if "--self-test" in sys.argv:
        return self_test()
    files = sorted((REPO / MODELS).glob("*.fbx"))
    bad = 0
    for f in files:
        problems = check_file(f)
        if problems:
            bad += 1
            print(f"FAIL {f.name}: " + "; ".join(problems))
    print(f"weapon mesh topology: checked={len(files)} failed={bad}")
    if bad:
        print(
            "Weapon FBX must keep original geometry with UVIndex on every polygon corner; "
            "do not solidify/thicken weapon meshes (#2452). Re-export from LineageWeapons PSK "
            "with tools/interlude/weapon_pskx_to_fbx.py.",
            file=sys.stderr,
        )
    return 1 if bad else 0


if __name__ == "__main__":
    raise SystemExit(main())
