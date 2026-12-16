#!/usr/bin/env python3
"""Write or rewrite StaticMesh/*.props.txt Materials[] from ExportPackageProperties JSON.

Preserves any trailing umodel fields already present in the committed file
(UseSimpleLineCollision, InternalVersion, …). Only the Materials[] block is replaced.
Material object paths are fully qualified (same rules as qualify_staticmesh_props_materials).
"""
from __future__ import annotations

import argparse
import re
import sys
import uuid
from pathlib import Path

from qualify_staticmesh_props_materials import (
    QualifyError,
    DEFAULT_DUMP_DIRS,
    STATIC_MESHES,
    _TOKEN,
    find_dump,
    load_dump,
    material_tokens_for_mesh,
    qualified_token,
)

REPO = Path(__file__).resolve().parents[2]
META_TEMPLATE_FALLBACK = (
    REPO / "l2-unity/Assets/Resources/Data/Textures/interior_a_t/Shader/interior_A_d_assassin_knife1.props.txt.meta"
)
_TAIL_START = re.compile(r"^UseSimpleLineCollision\s*=", re.MULTILINE)


def _bool_line(name: str, value: bool) -> str:
    return f"        {name} = {'true' if value else 'false'}"


def _find_staticmesh_export(doc: dict, mesh_name: str, props_text: str | None) -> dict:
    matches = [
        exp
        for exp in doc.get("exports") or []
        if str(exp.get("name")) == mesh_name and str(exp.get("class")) == "StaticMesh"
    ]
    if len(matches) == 1:
        return matches[0]
    if props_text is not None and len(matches) > 1:
        slots = len(re.findall(r"Material\s*=\s*(?:None|[A-Za-z_][A-Za-z0-9_]*'[^']*')", props_text))
        tokens = material_tokens_for_mesh(doc, mesh_name, expected_slots=slots, props_text=props_text)
        if tokens:
            pass
        filtered = [m for m in matches if _export_material_count(m) == slots]
        if len(filtered) == 1:
            return filtered[0]
    lens = sorted({_export_material_count(m) for m in matches})
    raise QualifyError(
        f"expected one StaticMesh export {mesh_name} in {doc.get('package')}, found {len(matches)} "
        f"(Materials[] lengths {lens})"
    )


def _export_material_count(exp: dict) -> int:
    for prop in exp.get("properties") or []:
        if prop.get("name") == "Materials" and prop.get("type") == "Array":
            return len(prop.get("subproperties") or [])
    return 0


def render_materials_block(doc: dict, exp: dict) -> str:
    mesh_name = str(exp.get("name"))
    for prop in exp.get("properties") or []:
        if prop.get("name") != "Materials" or prop.get("type") != "Array":
            continue
        slots = prop.get("subproperties") or []
        lines = [f"Materials[{len(slots)}] =", "{"]
        for i, block in enumerate(slots):
            if not isinstance(block, list):
                raise QualifyError(f"bad Materials[{i}] in {mesh_name}")
            lines.append(f"    Materials[{i}] =")
            lines.append("    {")
            for sub in block:
                name = str(sub.get("name"))
                if name == "Material":
                    ue = int(sub.get("index"))
                    tok = qualified_token(doc, ue)
                    if tok is None:
                        lines.append("        Material = None")
                    else:
                        mc = _TOKEN.match(tok)
                        if not mc:
                            raise QualifyError(f"bad token {tok!r}")
                        lines.append(f"        Material = {mc.group(1)}'{mc.group(2)}'")
                elif sub.get("type") == "Bool":
                    lines.append(_bool_line(name, bool(sub.get("value"))))
                else:
                    raise QualifyError(
                        f"unsupported Materials[] field {name!r} ({sub.get('type')}) on "
                        f"{doc.get('package')}.{mesh_name}"
                    )
            lines.append("    }")
        lines.append("}")
        lines.append("")
        return "\n".join(lines)
    raise QualifyError(f"StaticMesh {mesh_name} has no Materials[] in dump")


def preserve_props_tail(old_text: str) -> str:
    m = _TAIL_START.search(old_text)
    if not m:
        return ""
    return old_text[m.start() :].lstrip("\n")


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
    ap.add_argument("--rewrite-all", action="store_true", help="rewrite every *.props.txt next to an FBX")
    ap.add_argument("--dry-run", action="store_true")
    args = ap.parse_args(argv)

    dump_dirs = list(args.dump_dir or []) + DEFAULT_DUMP_DIRS
    written = 0
    errors: list[str] = []
    for pkg_dir in sorted(args.props_root.iterdir()):
        if not pkg_dir.is_dir():
            continue
        dump = find_dump(pkg_dir.name, dump_dirs)
        if dump is None:
            continue
        doc = load_dump(dump)
        for fbx in sorted(pkg_dir.glob("*.fbx")):
            mesh = fbx.stem
            dest = pkg_dir / "StaticMesh" / f"{mesh}.props.txt"
            if dest.is_file() and not args.rewrite_all:
                continue
            old_text = dest.read_text(encoding="utf-8") if dest.is_file() else ""
            try:
                exp = _find_staticmesh_export(doc, mesh, old_text or None)
                body = render_materials_block(doc, exp)
                tail = preserve_props_tail(old_text)
                new_text = body + (tail if tail else "")
            except QualifyError as exc:
                errors.append(f"{pkg_dir.name}/{mesh}: {exc}")
                continue
            if not args.dry_run:
                dest.parent.mkdir(parents=True, exist_ok=True)
                dest.write_text(new_text, encoding="utf-8")
                clone_meta(dest)
            print(f"{'would write' if args.dry_run else 'wrote'} {dest.relative_to(REPO)}")
            written += 1
    for line in errors[:30]:
        print(line, file=sys.stderr)
    print(f"{'would write' if args.dry_run else 'wrote'} {written} file(s); {len(errors)} error(s)", file=sys.stderr)
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())