#!/usr/bin/env python3
"""Write missing StaticMesh/*.props.txt from ExportPackageProperties JSON (qualified Material paths)."""
from __future__ import annotations

import argparse
import re
import sys
import uuid
from pathlib import Path

from qualify_staticmesh_props_materials import (
    QualifyError,
    find_dump,
    load_dump,
    material_tokens_for_mesh,
    DEFAULT_DUMP_DIRS,
    STATIC_MESHES,
    _TOKEN,
)

REPO = Path(__file__).resolve().parents[2]
META_TEMPLATE_FALLBACK = (
    REPO / "l2-unity/Assets/Resources/Data/Textures/interior_a_t/Shader/interior_A_d_assassin_knife1.props.txt.meta"
)


def render_props(tokens: list) -> str:
    lines = [f"Materials[{len(tokens)}] =", "{"]
    for i, full in enumerate(tokens):
        lines += [f"    Materials[{i}] =", "    {"]
        if full is None:
            lines.append("        Material = None")
        else:
            mc = _TOKEN.match(full)
            if not mc:
                raise ValueError(f"bad token {full!r}")
            lines.append(f"        Material = {mc.group(1)}'{mc.group(2)}'")
        lines += ["        EnableCollision = true", "    }"]
    lines += [
        "}",
        "UseSimpleLineCollision = false",
        "UseSimpleBoxCollision = false",
        "UseSimpleKarmaCollision = false",
        "UseVertexColor = false",
        "InternalVersion = 0",
        "",
    ]
    return "\n".join(lines)


def clone_meta(dest: Path) -> None:
    meta = Path(str(dest) + ".meta")
    if meta.exists():
        return
    template = next(dest.parent.glob("*.props.txt.meta"), None) or META_TEMPLATE_FALLBACK
    text = re.sub(
        r"^guid: .+$",
        f"guid: {uuid.uuid4().hex}",
        template.read_text(encoding="utf-8"),
        count=1,
        flags=re.M,
    )
    meta.write_text(text, encoding="utf-8")


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--dump-dir", type=Path, action="append")
    ap.add_argument("--props-root", type=Path, default=STATIC_MESHES)
    ap.add_argument("--dry-run", action="store_true")
    args = ap.parse_args(argv)

    dump_dirs = list(args.dump_dir or []) + DEFAULT_DUMP_DIRS
    written = 0
    for pkg_dir in sorted(args.props_root.iterdir()):
        if not pkg_dir.is_dir():
            continue
        mesh_dir = pkg_dir / "StaticMesh"
        dump = find_dump(pkg_dir.name, dump_dirs)
        if dump is None:
            continue
        doc = load_dump(dump)
        for fbx in sorted(pkg_dir.glob("*.fbx")):
            mesh = fbx.stem
            dest = mesh_dir / f"{mesh}.props.txt"
            if dest.is_file():
                continue
            try:
                tokens = material_tokens_for_mesh(doc, mesh)
            except QualifyError as exc:
                print(f"SKIP {pkg_dir.name}/{mesh}: {exc}", file=sys.stderr)
                continue
            if not args.dry_run:
                mesh_dir.mkdir(parents=True, exist_ok=True)
                dest.write_text(render_props(tokens), encoding="utf-8")
                clone_meta(dest)
            print(f"{'would write' if args.dry_run else 'wrote'} {dest.relative_to(REPO)} ({len(tokens)} slots)")
            written += 1
    print(f"{'would write' if args.dry_run else 'wrote'} {written} props file(s)", file=sys.stderr)
    return 0


if __name__ == "__main__":
    sys.exit(main())