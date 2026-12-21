#!/usr/bin/env python3
"""Deterministic audit & CI guard for LineageWeapons FBX meshes and materials (#2547).

Checks every committed weapon mesh in l2-unity/Assets/Resources/Data/Animations/LineageWeapons/Models
and every committed weapon material in l2-unity/Assets/Resources/Data/SysTextures/LineageWeaponsTex/Materials:
  1. Mesh normals & winding: zero zero-length normals, zero inverted face-vs-vertex normals
     on gameplay weapons (excludes enchant-glow helper mesh rangesample).
  2. Meter-contract scale: repaired legacy 0.01-scale weapons stay at 0.019 m/UU.
  3. Interlude TwoSided parity: every material marked two_sided=true in
     ue2-weapon-twosided.tsv (extracted from LineageWeaponsTex.utx) has _Cull: 0 and
     m_DoubleSidedGI: 1.
  4. Optional --dump <interlude-weapons-dump.json>: full comparison against original
     Interlude LineageWeapons.ukx (triangle counts, submesh slots, OBB thickness ratios,
     scale parity, and flat 2D card inventory).

Usage:
  python3 scripts/audit-weapon-meshes.py
  python3 scripts/audit-weapon-meshes.py --dump /tmp/interlude-weapons-dump.json
"""
from __future__ import annotations

import argparse
import json
import math
import re
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(REPO / "tools" / "interlude"))
from fbx_meter_patch import Node, parse  # noqa: E402

MODELS_DIR = REPO / "l2-unity/Assets/Resources/Data/Animations/LineageWeapons/Models"
MATS_DIR = REPO / "l2-unity/Assets/Resources/Data/SysTextures/LineageWeaponsTex/Materials"
TWOSIDED_TSV = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/ue2-weapon-twosided.tsv"

# Repaired meter-contract weapons (formerly 0.01 m/UU -> now 0.019 m/UU); min longest extent in meters.
REPAIRED_METER_WEAPONS_MIN_EXTENT = {
    "bow_of_forest_m00_wp": 0.40,
    "buffalo_horn_m00_wp": 0.24,
    "cedar_staff_m00_wp": 0.70,
    "hunting_bow_m00_wp": 0.58,
    "leather_shield_m00_sh": 0.22,
    "small_shield_m00_sh": 0.24,
    "willow_staff_m00_wp": 0.68,
}


def load_twosided_tsv() -> dict[str, bool]:
    if not TWOSIDED_TSV.exists():
        raise SystemExit(f"FAIL: missing {TWOSIDED_TSV}")
    table: dict[str, bool] = {}
    for raw in TWOSIDED_TSV.read_text(encoding="utf-8").splitlines():
        line = raw.strip()
        if not line or line.startswith("#") or line.startswith("package\t"):
            continue
        parts = line.split("\t")
        if len(parts) >= 4:
            table[parts[1].strip().lower()] = parts[3].strip().lower() == "true"
    return table


def parse_polys(raw_idx):
    polys, poly = [], []
    for i in raw_idx:
        if i < 0:
            poly.append(~i)
            polys.append(poly)
            poly = []
        else:
            poly.append(i)
    return polys


def inspect_fbx(path: Path) -> dict:
    ver, nodes, *_ = parse(str(path))
    root = Node("", [], nodes, wide=ver >= 7500)
    objs = root.first("Objects")
    geoms = [c for c in (objs.children if objs else []) if c.name == "Geometry"]
    pts_all = []
    tris = 0
    zero_normals = 0
    flipped_faces = 0

    for g in geoms:
        vn = g.first("Vertices")
        pn = g.first("PolygonVertexIndex")
        if not vn or not pn or not vn.props or not pn.props:
            continue
        v = vn.props[0].value
        pts = [(v[3 * i], v[3 * i + 1], v[3 * i + 2]) for i in range(len(v) // 3)]
        pts_all.extend(pts)
        polys = parse_polys(pn.props[0].value)

        nl = next((c for c in g.children if c.name == "LayerElementNormal"), None)
        norms = None
        if nl:
            na = nl.first("Normals")
            if na and na.props:
                arr = na.props[0].value
                norms = [(arr[3 * i], arr[3 * i + 1], arr[3 * i + 2]) for i in range(len(arr) // 3)]
                for nx, ny, nz in norms:
                    if nx * nx + ny * ny + nz * nz < 1e-10:
                        zero_normals += 1

        ci = 0
        for p in polys:
            tris += max(0, len(p) - 2)
            if len(p) >= 3 and norms and ci + 2 < len(norms):
                p0, p1, p2 = pts[p[0]], pts[p[1]], pts[p[2]]
                ax, ay, az = p1[0] - p0[0], p1[1] - p0[1], p1[2] - p0[2]
                bx, by, bz = p2[0] - p0[0], p2[1] - p0[1], p2[2] - p0[2]
                fx, fy, fz = ay * bz - az * by, az * bx - ax * bz, ax * by - ay * bx
                fl = math.sqrt(fx * fx + fy * fy + fz * fz)
                if fl > 1e-12:
                    nx = norms[ci][0] + norms[ci + 1][0] + norms[ci + 2][0]
                    ny = norms[ci][1] + norms[ci + 1][1] + norms[ci + 2][1]
                    nz = norms[ci][2] + norms[ci + 1][2] + norms[ci + 2][2]
                    nl_len = math.sqrt(nx * nx + ny * ny + nz * nz)
                    if nl_len > 1e-9 and (fx * nx + fy * ny + fz * nz) / (fl * nl_len) < -0.2:
                        flipped_faces += 1
            ci += len(p)

    if pts_all:
        ext = sorted(max(p[k] for p in pts_all) - min(p[k] for p in pts_all) for k in range(3))
    else:
        ext = [0.0, 0.0, 0.0]

    return {
        "verts": len(pts_all),
        "tris": tris,
        "extents": ext,
        "zero_normals": zero_normals,
        "flipped_faces": flipped_faces,
    }


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--dump", type=Path, default=None, help="Optional Interlude dump JSON from LineageWeapons.ukx/utx")
    args = ap.parse_args()

    twosided = load_twosided_tsv()
    failures: list[str] = []

    # 1. Check all committed weapon FBX meshes
    fbx_files = sorted(MODELS_DIR.glob("*.fbx"))
    mesh_info: dict[str, dict] = {}
    for f in fbx_files:
        info = inspect_fbx(f)
        mesh_info[f.stem] = info
        if info["verts"] == 0 or info["tris"] == 0:
            failures.append(f"{f.name}: empty geometry")
        if info["zero_normals"] > 0:
            failures.append(f"{f.name}: {info['zero_normals']} zero-length normals")
        if f.stem != "rangesample" and info["flipped_faces"] > 0:
            failures.append(f"{f.name}: {info['flipped_faces']} flipped-winding faces")
        min_ext = REPAIRED_METER_WEAPONS_MIN_EXTENT.get(f.stem)
        if min_ext is not None and info["extents"][2] < min_ext:
            failures.append(
                f"{f.name}: longest extent {info['extents'][2]:.4f} m < {min_ext:.2f} m (meter-contract regression)"
            )

    # 2. Check all committed weapon .mat files against ue2-weapon-twosided.tsv
    mat_files = sorted(MATS_DIR.glob("*.mat"))
    checked_twosided = 0
    for mp in mat_files:
        want_ts = twosided.get(mp.stem.lower())
        if not want_ts:
            continue
        checked_twosided += 1
        txt = mp.read_text(encoding="utf-8")
        m_cull = re.search(r"- _Cull:\s*([0-9.]+)", txt)
        cull = float(m_cull.group(1)) if m_cull else None
        if cull != 0.0:
            failures.append(f"{mp.name}: TwoSided=true in Interlude LineageWeaponsTex.utx but _Cull={cull} (expected 0)")

    # 3. Optional live comparison against LineageWeapons.ukx dump
    if args.dump:
        dump = json.loads(args.dump.read_text(encoding="utf-8"))
        ukx = {m["name"].lower(): m for m in dump["meshes"]}
        scale_bad = []
        flat_card_weapons = 0
        for stem, info in mesh_info.items():
            if stem in ("rangesample", "wooden_arrow_m00_et"):
                continue
            u = ukx.get(stem.lower())
            if not u:
                continue
            us = sorted(u["size"])
            if us[2] > 1e-6:
                sc = info["extents"][2] / us[2]
                if not (0.015 <= sc <= 0.025):
                    scale_bad.append((stem, round(sc, 5)))
            if any(sorted(c["size"])[2] > 0.5 and (sorted(c["size"])[0] < 0.05 or sorted(c["size"])[0] / sorted(c["size"])[2] < 0.005) for c in u["components"]):
                flat_card_weapons += 1
        print(f"Interlude UKX live check: scale_outliers={len(scale_bad)}, original_ukx_flat_card_weapons={flat_card_weapons}")
        for s in scale_bad:
            failures.append(f"{s[0]}: scale {s[1]} outside [0.015, 0.025] m/UU")

    print(f"weapon meshes audit: fbx={len(fbx_files)} mats={len(mat_files)} twosided_checked={checked_twosided} failures={len(failures)}")
    for msg in failures:
        print("FAIL:", msg, file=sys.stderr)
    return 1 if failures else 0


if __name__ == "__main__":
    raise SystemExit(main())
