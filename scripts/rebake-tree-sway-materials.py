#!/usr/bin/env python3
"""Patch committed tree materials: L2/World/Tree* shader guid + retail _SwaySpeed (#2004).

Does not replace a full UE2 props rebake (blend/ZWrite/AlphaRef). After this script, run on Mac:

  FINEAGE_MATERIAL_PACKAGES=<comma pkgs from --print-packages> \\
    Unity -batchmode -quit -projectPath l2-unity \\
    -executeMethod L2ScopedMaterialBuilderCli.RunCli

pkgs are the texture folders that own sway mesh materials (from ue2-staticmesh-sway.tsv).
"""
from __future__ import annotations

import argparse
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
LIB = ROOT / "scripts" / "lib"
if str(LIB) not in sys.path:
    sys.path.insert(0, str(LIB))

import tree_sway_materials as tsm  # noqa: E402

SHADER_RE = re.compile(
    r"m_Shader: \{fileID: -?\d+, guid: [0-9a-f]{32}, type: 3\}",
    re.I,
)
SWAY_SPEED_RE = re.compile(r"^\s*-\s*_SwaySpeed:\s*[\d.]+\s*$", re.M)


def patch_mat(path: Path, family: str, speed: float, dry_run: bool) -> bool:
    text = path.read_text(encoding="utf-8", errors="replace")
    want_guid = tsm.shader_guid_for_family(family)
    new_text = SHADER_RE.sub(
        f"m_Shader: {{fileID: 4800000, guid: {want_guid}, type: 3}}", text, count=1
    )
    speed_line = f"    - _SwaySpeed: {speed:g}"
    if SWAY_SPEED_RE.search(new_text):
        new_text = SWAY_SPEED_RE.sub(speed_line, new_text, count=1)
    elif "    m_Floats:" in new_text:
        new_text = new_text.replace("    m_Floats:\n", f"    m_Floats:\n{speed_line}\n", 1)
    else:
        new_text = new_text.replace(
            "    m_Ints: []\n",
            f"    m_Ints: []\n    m_Floats:\n{speed_line}\n",
            1,
        )
    if new_text == text:
        return False
    if not dry_run:
        path.write_text(new_text, encoding="utf-8")
    return True


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--dry-run", action="store_true")
    parser.add_argument("--print-packages", action="store_true", help="Print FINEAGE_MATERIAL_PACKAGES list")
    args = parser.parse_args()

    expectations = tsm.load_slot_expectations(require_mat_on_disk=False)
    if args.print_packages:
        pkgs = sorted({e.texture_package for e in expectations.values()}, key=str.lower)
        print(",".join(pkgs))
        return 0

    patched = 0
    missing = 0
    for exp in expectations.values():
        path = exp.mat_path
        if path is None or not path.is_file():
            print("rebake-tree-sway: missing " + str(path), file=sys.stderr)
            missing += 1
            continue
        if patch_mat(path, exp.family, exp.sway_speed, args.dry_run):
            patched += 1
            print("rebake-tree-sway: patched " + str(path.relative_to(ROOT)))
    print(f"rebake-tree-sway: patched={patched} missing={missing} dry_run={args.dry_run}")
    return 1 if missing else 0


if __name__ == "__main__":
    raise SystemExit(main())