#!/usr/bin/env python3
"""Lossless retail FBX Sword_Tip/Sword_Base blade frame for LineageWeapons (Refs #3021).

Writes l2-unity/docs/interlude-ref/weapon-blade-axis.tsv and a copy under StreamingAssets for runtime.
along_* = normalize(retail Sword_Tip - Sword_Base) when both sockets exist and span > 1mm; else empty.
"""
from __future__ import annotations

import argparse
import csv
import json
import math
import os
import re
import subprocess
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
MODELS = REPO / "l2-unity/Assets/Resources/Data/Animations/LineageWeapons/Models"
DOC_TSV = REPO / "l2-unity/docs/interlude-ref/weapon-blade-axis.tsv"
RUNTIME_TSV = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/weapon-blade-axis.tsv"
WEAPONGRP = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Weapongrp_interlude.txt"

BLENDER = Path("/tmp/blade_analyze.py")


def item_id_by_mesh_stem() -> dict[str, int]:
    out: dict[str, int] = {}
    if not WEAPONGRP.is_file():
        return out
    for line in WEAPONGRP.read_text(encoding="utf-8").splitlines():
        if line.startswith("tag\t") or not line.strip():
            continue
        cols = line.split("\t")
        if len(cols) < 22:
            continue
        try:
            item_id = int(cols[1])
        except ValueError:
            continue
        mesh_field = cols[21] if len(cols) > 21 else ""
        m = re.search(r"LineageWeapons\.(\S+)", mesh_field)
        if m:
            out[m.group(1)] = item_id
    return out


def analyze_fbx(fbx: Path) -> dict | None:
    env = {**os.environ, "FINEAGE_WEAPON_FBX": str(fbx)}
    proc = subprocess.run(
        ["blender", "-b", "--python", str(BLENDER)],
        capture_output=True,
        text=True,
        env=env,
    )
    lines = [ln for ln in proc.stdout.splitlines() if ln.startswith("{")]
    if not lines:
        return None
    data = json.loads(lines[-1])
    tip_sock = data["socks"].get("Sword_Tip")
    base_sock = data["socks"].get("Sword_Base")
    along = None
    span_sock = 0.0
    if tip_sock and base_sock:
        dx = [tip_sock[i] - base_sock[i] for i in range(3)]
        span_sock = math.sqrt(sum(x * x for x in dx))
        if span_sock > 1e-3:
            along = [dx[i] / span_sock for i in range(3)]
    return {
        "dominant": data["dominant"],
        "min_x": data["min"]["x"],
        "max_x": data["max"]["x"],
        "min_y": data["min"]["y"],
        "max_y": data["max"]["y"],
        "min_z": data["min"]["z"],
        "max_z": data["max"]["z"],
        "grip_x": data["grip_vertex"][0],
        "grip_y": data["grip_vertex"][1],
        "grip_z": data["grip_vertex"][2],
        "tip_x": tip_sock[0] if tip_sock else "",
        "tip_y": tip_sock[1] if tip_sock else "",
        "tip_z": tip_sock[2] if tip_sock else "",
        "base_x": base_sock[0] if base_sock else "",
        "base_y": base_sock[1] if base_sock else "",
        "base_z": base_sock[2] if base_sock else "",
        "socket_span_m": span_sock,
        "along_x": along[0] if along else "",
        "along_y": along[1] if along else "",
        "along_z": along[2] if along else "",
        "mesh_bounds_span_m": data["blade_span_m"],
    }


def write_tsv(rows: list[dict], path: Path) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    fields = [
        "mesh_stem",
        "item_id",
        "dominant",
        "min_x",
        "max_x",
        "min_y",
        "max_y",
        "min_z",
        "max_z",
        "grip_x",
        "grip_y",
        "grip_z",
        "tip_x",
        "tip_y",
        "tip_z",
        "base_x",
        "base_y",
        "base_z",
        "socket_span_m",
        "along_x",
        "along_y",
        "along_z",
        "mesh_bounds_span_m",
    ]
    with path.open("w", encoding="utf-8", newline="") as f:
        w = csv.DictWriter(f, fieldnames=fields, delimiter="\t", lineterminator="\n")
        w.writeheader()
        for row in rows:
            w.writerow(row)


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--dry-run", action="store_true")
    args = parser.parse_args()
    if not BLENDER.is_file():
        print("missing blender helper", file=sys.stderr)
        return 1
    item_map = item_id_by_mesh_stem()
    rows: list[dict] = []
    for fbx in sorted(MODELS.glob("*_wp.fbx")):
        stem = fbx.stem
        analyzed = analyze_fbx(fbx)
        if analyzed is None:
            print("skip", stem, file=sys.stderr)
            continue
        row = {"mesh_stem": stem, "item_id": item_map.get(stem, "")}
        row.update(analyzed)
        rows.append(row)
    if args.dry_run:
        print(f"would write {len(rows)} rows")
        return 0
    write_tsv(rows, DOC_TSV)
    write_tsv(rows, RUNTIME_TSV)
    print(f"wrote {len(rows)} rows to {DOC_TSV.relative_to(REPO)}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())