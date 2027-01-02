#!/usr/bin/env python3
"""List baseline weapons whose mesh stale-marker fallback flips vs retail FBX axis (Refs #3021)."""
from __future__ import annotations

import csv
import json
import math
import os
import subprocess
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
BASELINE = REPO / "scripts/weapon-prefab-shrunk-markers-baseline.txt"
CATALOG = REPO / "l2-unity/docs/interlude-ref/weapon-blade-axis.tsv"
MODELS = REPO / "l2-unity/Assets/Resources/Data/Animations/LineageWeapons/Models"
BLENDER = Path("/tmp/blade_analyze.py")


def load_degenerate() -> list[str]:
    section = "degenerate"
    out: list[str] = []
    for raw in BASELINE.read_text(encoding="utf-8").splitlines():
        line = raw.strip()
        if line.startswith("# section:"):
            section = line.split(":", 1)[1].strip()
            continue
        if not line or line.startswith("#"):
            continue
        if section == "degenerate":
            out.append(line)
    return out


def load_catalog() -> dict[str, dict]:
    rows: dict[str, dict] = {}
    with CATALOG.open(encoding="utf-8") as f:
        for row in csv.DictReader(f, delimiter="\t"):
            rows[row["mesh_stem"]] = row
    return rows


def norm(v: list[float]) -> list[float]:
    L = math.sqrt(sum(x * x for x in v))
    return [x / L for x in v] if L > 1e-9 else [0, 0, 0]


def analyze_bounds_orient(fbx: Path, ref_along: list[float]) -> tuple[list[float], list[float]]:
    env = {**os.environ, "FINEAGE_WEAPON_FBX": str(fbx)}
    proc = subprocess.run(
        ["blender", "-b", "--python", str(BLENDER)],
        capture_output=True,
        text=True,
        env=env,
    )
    lines = [ln for ln in proc.stdout.splitlines() if ln.startswith("{")]
    data = json.loads(lines[-1])
    dom = data["dominant"]
    mn, mx = data["min"], data["max"]
    cy, cz, cx = (mn["y"] + mx["y"]) / 2, (mn["z"] + mx["z"]) / 2, (mn["x"] + mx["x"]) / 2
    if dom == "x":
        a, b = [mn["x"], cy, cz], [mx["x"], cy, cz]
    elif dom == "z":
        a, b = [cx, cy, mn["z"]], [cx, cy, mx["z"]]
    else:
        a, b = [cx, mn["y"], cz], [cx, mx["y"], cz]
    bounds_along = [a[i] - b[i] for i in range(3)]
    old_d = (
        [a[i] - b[i] for i in range(3)]
        if sum(x * x for x in a) > sum(x * x for x in b)
        else [b[i] - a[i] for i in range(3)]
    )
    old = norm(old_d)
    sign = math.copysign(1.0, sum(bounds_along[i] * ref_along[i] for i in range(3)))
    new = norm(bounds_along) if sign >= 0 else norm([-x for x in bounds_along])
    return old, new


def main() -> int:
    cat = load_catalog()
    degenerate = load_degenerate()
    flips: list[str] = []
    missing: list[str] = []
    unchanged = 0
    for stem in degenerate:
        if stem not in cat:
            missing.append(stem)
            continue
        row = cat[stem]
        if not row.get("along_x"):
            missing.append(stem)
            continue
        ref = norm([float(row["along_x"]), float(row["along_y"]), float(row["along_z"])])
        fbx = MODELS / f"{stem}.fbx"
        if not fbx.is_file():
            missing.append(stem)
            continue
        old, new = analyze_bounds_orient(fbx, ref)
        dot_old = sum(old[i] * ref[i] for i in range(3))
        dot_new = sum(new[i] * ref[i] for i in range(3))
        if dot_new < 0.99:
            flips.append(f"{stem} (new·retail={dot_new:.3f})")
        elif dot_old < 0.99 <= dot_new:
            flips.append(f"{stem} FIXED from old·retail={dot_old:.3f}")
        else:
            unchanged += 1

    print(f"degenerate={len(degenerate)} catalog_miss={len(missing)} unchanged_old_ok={unchanged}")
    print("direction changes (stale-marker mesh fallback vs retail, this PR):")
    for line in sorted(flips):
        print(" ", line)
    if missing[:10]:
        print(f"missing catalog/fbx (first 10): {', '.join(missing[:10])}")
    Path("/opt/cursor/artifacts/weapon-axis-fallback-impact.txt").write_text(
        "\n".join(flips), encoding="utf-8"
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())