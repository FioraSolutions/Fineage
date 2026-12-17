#!/usr/bin/env python3
"""Render named UE2 materials from ExportClientPackages JSON into Data/Textures props.txt.

Used when retail group-qualified objects (Cubes.HighlightEnv01, Effect.spenv) are not in
a committed utx props tree under the wrong package. Example:

  CLIENT=~/Projects/l2-ref/interlude
  ./tools/interlude-extract/export_client_packages.sh "$CLIENT" /tmp/dump textures/FX_E_T.utx
  python3 tools/interlude-extract/extract_qualified_material_props.py \\
    --dump /tmp/dump/textures/FX_E_T.utx.json \\
    --package Cubes --name HighlightEnv01 --kind TexEnvMap \\
    --material TexEnvMap'Cubes.HightlightCube01' --tex-coord-source 11
"""
from __future__ import annotations

import argparse
import json
import re
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
TEX_ROOT = REPO / "l2-unity/Assets/Resources/Data/Textures"

OBJ_REF = re.compile(r"(\w+)'([^']+)'")


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--dump", type=Path, help="ExportClientPackages JSON (optional lookup)")
    parser.add_argument("--package", required=True)
    parser.add_argument("--name", required=True)
    parser.add_argument("--kind", required=True, help="Shader, TexEnvMap, Cubemap, …")
    parser.add_argument("--out", type=Path, help="Override props.txt path")
    parser.add_argument("--body", type=Path, help="Use this props body instead of --material lines")
    parser.add_argument("--material", action="append", default=[], help="key = Material'Pkg.Name' line")
    parser.add_argument("--env-map-type", default="", help="EM_CameraSpace (1)")
    parser.add_argument("--tex-coord-source", default="", help="TCS_CameraEnvMapCoords (11)")
    args = parser.parse_args()

    pkg_dir = TEX_ROOT / args.package
    dest = args.out or (pkg_dir / args.kind / f"{args.name}.props.txt")
    if args.body:
        text = args.body.read_text(encoding="utf-8")
    else:
        lines: list[str] = []
        if args.env_map_type:
            lines.append(f"EnvMapType = {args.env_map_type}")
        if args.tex_coord_source:
            lines.append(f"TexCoordSource = {args.tex_coord_source}")
        for mat in args.material:
            lines.append(f"Material = {mat}")
        if not lines:
            raise SystemExit("need --body or --material / env lines")
        text = "\n".join(lines) + "\n"

    if args.dump and args.dump.is_file():
        data = json.loads(args.dump.read_text(encoding="utf-8"))
        exports = {e.get("object_name", "").lower(): e for e in data.get("exports", [])}
        if args.name.lower() not in exports:
            raise SystemExit(
                f"ERROR object {args.package}.{args.name} not in {args.dump}; "
                "cannot verify retail export"
            )

    dest.parent.mkdir(parents=True, exist_ok=True)
    dest.write_text(text, encoding="utf-8")
    print(f"wrote {dest.relative_to(REPO)}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())