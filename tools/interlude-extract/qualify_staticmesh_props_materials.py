#!/usr/bin/env python3
"""Rewrite StaticMesh *.props.txt Material refs from the hosting .usx import table.

umodel dumps often write ``Texture'Etc.O_metal'`` or ``Texture'mw17'`` — the UE2 group
or short name without the owning texture package. The lossless package dump
(``ExportPackageProperties`` JSON) still has each Materials[] slot's object index;
walking ``package_index`` (same as ``lobby_mesh_resolve.object_path``) yields the
committed form ``Class'Package.Group.Name'`` or ``Class'Package.Name'``.

Usage:
  qualify_staticmesh_props_materials.py --dump-dir ~/Projects/l2-ref/interlude/StaticMeshes \\
      --props-root l2-unity/Assets/Resources/Data/StaticMeshes
  qualify_staticmesh_props_materials.py --export-missing --client ref/l2-interlude-client/Lineage II
"""
from __future__ import annotations

import argparse
import json
import re
import subprocess
import sys
from collections import Counter
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
DEFAULT_DUMP_DIRS = [
    Path.home() / "Projects/l2-ref/interlude/StaticMeshes",
    REPO / "l2-unity/docs/interlude-ref/world",
]
STATIC_MESHES = REPO / "l2-unity/Assets/Resources/Data/StaticMeshes"
_MATERIAL_LINE = re.compile(
    r"(Material\s*=\s*)(?:None|([A-Za-z_][A-Za-z0-9_]*)'([^']*)')",
    re.IGNORECASE,
)
_TOKEN = re.compile(r"^([A-Za-z_][A-Za-z0-9_]*)'(.+)'$", re.IGNORECASE)


class QualifyError(Exception):
    """Unrecoverable qualification failure; message names package, mesh, slot, and .usx path."""


def load_dump(path: Path) -> dict:
    return json.loads(path.read_text(encoding="utf-8"))


def find_dump(package_folder: str, dump_dirs: list[Path]) -> Path | None:
    stem = package_folder.lower()
    for root in dump_dirs:
        if not root.is_dir():
            continue
        for path in root.iterdir():
            if not path.is_file() or path.suffix.lower() != ".json":
                continue
            if path.stem.lower() == stem or path.name.lower() == f"{stem}.usx.json":
                return path
    return None


def import_at_ue(doc: dict, ue_index: int) -> dict:
    for imp in doc.get("imports") or []:
        if -(int(imp["import_index"]) + 1) == ue_index:
            return imp
    raise QualifyError(f"import UE index {ue_index} not in package {doc.get('package')}")


def export_at_ue(doc: dict, ue_index: int) -> dict:
    if ue_index <= 0:
        raise QualifyError(f"expected export ref, got {ue_index}")
    idx = ue_index - 1
    for exp in doc.get("exports") or []:
        if int(exp["export_index"]) == idx:
            return exp
    raise QualifyError(f"export UE index {ue_index} not in package {doc.get('package')}")


def group_of_export(doc: dict, exp: dict) -> str:
    from material_props import Dump

    return Dump(doc, Path(".")).group_of(exp)


def qualified_token(doc: dict, ue_index: int) -> str | None:
    from lobby_mesh_resolve import ResolveError, by_ue_index, object_path

    if ue_index == 0:
        return None
    table = by_ue_index(doc)
    if ue_index < 0:
        imp = import_at_ue(doc, ue_index)
        cls = str(imp.get("class_name") or "Object")
        try:
            path = object_path(imp, table)
        except ResolveError as exc:
            raise QualifyError(str(exc)) from exc
        return f"{cls}'{path}'"
    exp = export_at_ue(doc, ue_index)
    cls = str(exp.get("class") or "Object")
    owner = str(doc.get("package") or "")
    group = group_of_export(doc, exp)
    name = str(exp.get("name") or "")
    if group:
        path = f"{owner}.{group}.{name}"
    else:
        path = f"{owner}.{name}"
    return f"{cls}'{path}'"


def _materials_array_len(exp: dict) -> int:
    for prop in exp.get("properties") or []:
        if prop.get("name") == "Materials" and prop.get("type") == "Array":
            return len(prop.get("subproperties") or [])
    return 0


def _material_short_name(path: str) -> str:
    if not path or path.lower() == "none":
        return ""
    return path.split(".")[-1]


def _tokens_for_export(doc: dict, exp: dict, mesh_name: str) -> list[str | None]:
    for prop in exp.get("properties") or []:
        if prop.get("name") != "Materials" or prop.get("type") != "Array":
            continue
        slots = prop.get("subproperties") or []
        out: list[str | None] = []
        for block in slots:
            if not isinstance(block, list):
                continue
            mat = next((p for p in block if p.get("name") == "Material"), None)
            if mat is None:
                raise QualifyError(
                    f"Materials[] entry in {doc.get('package')} export {mesh_name} has no Material field"
                )
            ue = int(mat.get("index"))
            out.append(qualified_token(doc, ue))
        if not out:
            raise QualifyError(f"{doc.get('package')} StaticMesh {mesh_name} has empty Materials[]")
        return out
    raise QualifyError(f"StaticMesh export {mesh_name} in {doc.get('package')} has no Materials[]")


def _pick_export_by_props_hints(matches: list[dict], doc: dict, mesh_name: str, props_text: str) -> dict:
    hints: list[str] = []
    for m in _MATERIAL_LINE.finditer(props_text):
        if m.group(3):
            hints.append(_material_short_name(m.group(3)))
    best_score = -1
    best: list[dict] = []
    for exp in matches:
        tokens = _tokens_for_export(doc, exp, mesh_name)
        score = 0
        for hint, full in zip(hints, tokens):
            if not hint or full is None:
                continue
            mc = _TOKEN.match(full)
            if mc and _material_short_name(mc.group(2)).lower() == hint.lower():
                score += 1
        if score > best_score:
            best_score = score
            best = [exp]
        elif score == best_score and score > 0:
            best.append(exp)
    if best_score <= 0:
        raise QualifyError(
            f"{doc.get('package')} has {len(matches)} StaticMesh exports named {mesh_name} "
            f"with {_materials_array_len(matches[0])} Materials[] slots; "
            "props material short names do not match a single export"
        )
    if len(best) == 1:
        return best[0]
    token_sets = [_tokens_for_export(doc, exp, mesh_name) for exp in best]
    first = token_sets[0]
    if all(ts == first for ts in token_sets[1:]):
        return best[0]
    raise QualifyError(
        f"{doc.get('package')} has {len(best)} StaticMesh exports named {mesh_name} "
        "with the same props material hint but different qualified Materials[]"
    )


def material_tokens_for_mesh(
    doc: dict, mesh_name: str, expected_slots: int | None = None, props_text: str | None = None
) -> list[str | None]:
    matches = [
        exp
        for exp in doc.get("exports") or []
        if str(exp.get("name")) == mesh_name and str(exp.get("class")) == "StaticMesh"
    ]
    if expected_slots is not None:
        by_len = [exp for exp in matches if _materials_array_len(exp) == expected_slots]
        if len(by_len) == 1:
            matches = by_len
        elif len(by_len) > 1:
            matches = by_len
        elif len(matches) > 1 and len(by_len) == 0:
            lens = sorted({_materials_array_len(exp) for exp in matches})
            raise QualifyError(
                f"expected one StaticMesh export {mesh_name} in {doc.get('package')}, "
                f"found {len(matches)} (Materials[] lengths {lens}, props has {expected_slots} Material= lines)"
            )
    if len(matches) != 1:
        if len(matches) > 1 and props_text is not None:
            exp = _pick_export_by_props_hints(matches, doc, mesh_name, props_text)
            return _tokens_for_export(doc, exp, mesh_name)
        lens = sorted({_materials_array_len(exp) for exp in matches})
        raise QualifyError(
            f"expected one StaticMesh export {mesh_name} in {doc.get('package')}, "
            f"found {len(matches)} (Materials[] lengths {lens})"
        )
    return _tokens_for_export(doc, matches[0], mesh_name)


def is_material_path_qualified(path: str, hosting_package: str) -> bool:
    """Committed props form: hostingPackage.Name, Package.Group.Name, or TexturePackage.Name."""
    if not path:
        return True
    parts = path.split(".")
    if len(parts) < 2:
        return False
    if parts[0].lower() == hosting_package.lower():
        return True
    if len(parts) >= 3:
        return True
    if "_" in parts[0]:
        return True
    return False


def unqualified_path(path: str, hosting_package: str) -> bool:
    return not is_material_path_qualified(path, hosting_package)


def patch_props_text(text: str, tokens: list[str | None]) -> tuple[str, int, list[tuple[str, str]]]:
    changed = 0
    idx = 0
    diffs: list[tuple[str, str]] = []

    def repl(m: re.Match) -> str:
        nonlocal idx, changed
        if idx >= len(tokens):
            raise QualifyError(f"props has more Material= lines than dump Materials[] ({len(tokens)} slots)")
        full = tokens[idx]
        idx += 1
        if full is None:
            new_render = "None"
            old_render = m.group(0).split("=", 1)[1].strip()
            if old_render != "None":
                changed += 1
                diffs.append((old_render, "None"))
            return f"{m.group(1)}None"
        mc = _TOKEN.match(full)
        if not mc:
            raise QualifyError(f"bad qualified token {full!r}")
        old_path = m.group(3) or ""
        if m.group(2) is None:
            old_path = "None"
        new_path = mc.group(2)
        if old_path != new_path or (m.group(2) or "").lower() != mc.group(1).lower():
            changed += 1
            diffs.append((old_path or "None", new_path))
        return f"{m.group(1)}{mc.group(1)}'{new_path}'"

    new_text = _MATERIAL_LINE.sub(repl, text)
    if idx != len(tokens):
        raise QualifyError(f"dump has {len(tokens)} Materials[] slots but props has {idx} Material= lines")
    return new_text, changed, diffs


def usx_path_for_package(package: str, client: Path | None) -> str:
    if client is None:
        return f"staticmeshes/{package.lower()}.usx"
    return str(client / "staticmeshes" / f"{package.lower()}.usx")


def material_tokens_for_props_lines(doc: dict, mesh_name: str, props_text: str) -> list[str | None]:
    """Map each props Material= line to a dump Materials[] token (supports FBX-aligned subsets)."""
    expected_slots = len(_MATERIAL_LINE.findall(props_text))
    try:
        tokens = material_tokens_for_mesh(
            doc, mesh_name, expected_slots=expected_slots, props_text=props_text
        )
        if len(tokens) == expected_slots:
            return tokens
    except QualifyError:
        pass

    matches = [
        exp
        for exp in doc.get("exports") or []
        if str(exp.get("name")) == mesh_name and str(exp.get("class")) == "StaticMesh"
    ]
    if len(matches) == 1:
        export = matches[0]
    elif len(matches) > 1:
        export = _pick_export_by_props_hints(matches, doc, mesh_name, props_text)
    else:
        raise QualifyError(f"no StaticMesh export {mesh_name} in {doc.get('package')}")

    all_tokens = _tokens_for_export(doc, export, mesh_name)
    hints: list[str | None] = []
    for m in _MATERIAL_LINE.finditer(props_text):
        hints.append(_material_short_name(m.group(3)) if m.group(3) else None)
    if len(hints) != expected_slots:
        raise QualifyError(f"internal: {len(hints)} hints vs {expected_slots} Material= lines")

    out: list[str | None] = []
    used: set[int] = set()
    for hint in hints:
        if hint is None:
            out.append(None)
            continue
        found: str | None = None
        for i, tok in enumerate(all_tokens):
            if i in used or tok is None:
                continue
            mc = _TOKEN.match(tok)
            if mc and _material_short_name(mc.group(2)).lower() == hint.lower():
                found = tok
                used.add(i)
                break
        if found is None:
            raise QualifyError(
                f"props material short name '{hint}' not found in dump Materials[] "
                f"({len(all_tokens)} slots) for {mesh_name}"
            )
        out.append(found)
    return out


def qualify_props_file(
    props_path: Path,
    package_folder: str,
    dump_dirs: list[Path],
    client: Path | None,
    dry_run: bool,
) -> tuple[int, list[tuple[str, str]]]:
    mesh_name = props_path.name[: -len(".props.txt")] if props_path.name.endswith(".props.txt") else props_path.stem
    dump_path = find_dump(package_folder, dump_dirs)
    if dump_path is None:
        raise QualifyError(
            f"missing package dump for {package_folder} (mesh {mesh_name}); "
            f"run ExportClientPackages into dump-dir; .usx {usx_path_for_package(package_folder, client)}"
        )
    doc = load_dump(dump_path)
    text = props_path.read_text(encoding="utf-8")
    tokens = material_tokens_for_props_lines(doc, mesh_name, text)
    new_text, n_changed, diffs = patch_props_text(text, tokens)
    if not dry_run and new_text != text:
        props_path.write_text(new_text, encoding="utf-8")
    return n_changed, diffs


def packages_with_props(props_root: Path) -> list[str]:
    if not props_root.is_dir():
        return []
    return sorted(
        child.name
        for child in props_root.iterdir()
        if child.is_dir() and (child / "StaticMesh").is_dir() and any((child / "StaticMesh").glob("*.props.txt"))
    )


def export_missing_dumps(packages: list[str], client: Path, dump_dir: Path) -> None:
    dump_dir.mkdir(parents=True, exist_ok=True)
    missing = [p for p in packages if find_dump(p, [dump_dir]) is None]
    if not missing:
        return
    tool = Path(__file__).resolve().parent / "export_client_packages.sh"
    subprocess.run(
        [str(tool), str(client), str(dump_dir), *missing],
        check=True,
        cwd=REPO,
    )


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--dump-dir", type=Path, action="append", help="ExportPackageProperties JSON (repeatable)")
    ap.add_argument("--props-root", type=Path, default=STATIC_MESHES)
    ap.add_argument("--client", type=Path, help="Interlude client root for --export-missing and errors")
    ap.add_argument("--export-missing", action="store_true", help="dump packages that have props but no JSON")
    ap.add_argument("--packages", default="", help="comma-separated mesh package folders; default all with props")
    ap.add_argument("--dry-run", action="store_true")
    ap.add_argument("--report", type=Path, help="write TSV stats")
    args = ap.parse_args(argv)

    dump_dirs: list[Path] = []
    if args.dump_dir:
        dump_dirs.extend(args.dump_dir)
    dump_dirs.extend(DEFAULT_DUMP_DIRS)

    wanted = {p.strip().lower() for p in args.packages.split(",") if p.strip()}
    packages = packages_with_props(args.props_root)
    if wanted:
        packages = [p for p in packages if p.lower() in wanted]

    primary_dump = dump_dirs[0]
    if args.export_missing:
        if args.client is None:
            ap.error("--export-missing requires --client")
        export_missing_dumps(packages, args.client, primary_dump)

    unqualified_before = 0
    slots_rewritten = 0
    by_target: Counter[str] = Counter()
    files_changed = 0
    errors: list[str] = []

    for pkg in packages:
        props_dir = args.props_root / pkg / "StaticMesh"
        for props_path in sorted(props_dir.glob("*.props.txt")):
            mesh_name = props_path.name[: -len(".props.txt")] if props_path.name.endswith(".props.txt") else props_path.stem
            text_before = props_path.read_text(encoding="utf-8")
            for m in _MATERIAL_LINE.finditer(text_before):
                if m.group(3) and unqualified_path(m.group(3), pkg):
                    unqualified_before += 1
            try:
                n_changed, diffs = qualify_props_file(
                    props_path, pkg, dump_dirs, args.client, args.dry_run
                )
            except QualifyError as exc:
                usx = usx_path_for_package(pkg, args.client)
                errors.append(f"{pkg}.{mesh_name}: {exc} (staticmeshes/{pkg.lower()}.usx → {usx})")
                continue
            if n_changed:
                files_changed += 1
                slots_rewritten += n_changed
                for _old, new in diffs:
                    tgt = new.split(".", 1)[0]
                    by_target[tgt] += 1

    unqualified_after = 0
    for pkg in packages:
        props_dir = args.props_root / pkg / "StaticMesh"
        for props_path in sorted(props_dir.glob("*.props.txt")):
            mesh_name = props_path.name[: -len(".props.txt")] if props_path.name.endswith(".props.txt") else props_path.stem
            text_after = props_path.read_text(encoding="utf-8")
            for m in _MATERIAL_LINE.finditer(text_after):
                if m.group(3) and unqualified_path(m.group(3), pkg):
                    unqualified_after += 1
                    errors.append(
                        f"unqualified Material path {pkg}.{mesh_name}: '{m.group(3)}' (hosting package {pkg})"
                    )

    if errors:
        for line in errors[:40]:
            print(line, file=sys.stderr)
        if len(errors) > 40:
            print(f"... {len(errors) - 40} more", file=sys.stderr)

    verb = "would patch" if args.dry_run else "patched"
    print(
        f"{verb} {files_changed} props file(s); {slots_rewritten} slot(s) rewritten; "
        f"unqualified before: {unqualified_before}; after: {unqualified_after}; {len(errors)} error(s)",
        file=sys.stderr,
    )
    if args.report:
        lines = [
            "metric\tvalue",
            f"unqualified_before\t{unqualified_before}",
            f"slots_rewritten\t{slots_rewritten}",
            f"files_changed\t{files_changed}",
            f"errors\t{len(errors)}",
            f"unqualified_after\t{unqualified_after}",
        ]
        for tgt, n in sorted(by_target.items()):
            lines.append(f"resolved_to.{tgt}\t{n}")
        args.report.parent.mkdir(parents=True, exist_ok=True)
        args.report.write_text("\n".join(lines) + "\n", encoding="utf-8")

    return 1 if unqualified_after else 0


if __name__ == "__main__":
    sys.exit(main())