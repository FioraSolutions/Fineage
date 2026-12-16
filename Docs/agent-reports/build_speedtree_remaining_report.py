#!/usr/bin/env python3
"""Group remaining SpeedTree .mat by (a) evaluate fail (b) no props (c) no role. One-off for run 3."""
from __future__ import annotations

import re
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
RES = REPO / "l2-unity/Assets/Resources/Data"
SPEEDTREE_GUID = "9920c1f1"
ROLE_TSV = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/staticmesh-material-shader-role.tsv"
PROPS_INDEX = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/ue2-props-index.tsv"
OUT_MD = REPO / "Docs/agent-reports/speedtree-run3-remaining-grouped.md"
OUT_TSV = REPO / "Docs/agent-reports/speedtree-run3-remaining-grouped.tsv"


def load_roles() -> dict[tuple[str, str], str]:
    roles: dict[tuple[str, str], str] = {}
    for line in ROLE_TSV.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        p, n, r = line.split("\t", 2)
        roles[(p.lower(), n.lower())] = r
    return roles


def package_from_mat(path: Path) -> str | None:
    parts = path.as_posix().split("/")
    for i, seg in enumerate(parts):
        if seg == "Data" and i + 2 < len(parts) and parts[i + 1] in ("Textures", "SysTextures"):
            return parts[i + 2]
    return None


def candidate_props(pkg: str, mat_stem: str) -> list[Path]:
    tex_root = RES / "Textures" / pkg
    if not tex_root.is_dir():
        tex_root = RES / "SysTextures" / pkg
    shader_dir = tex_root / "Shader"
    if not shader_dir.is_dir():
        return []
    out: list[Path] = []
    bases = [mat_stem]
    if mat_stem.lower().endswith("ader"):
        bases.append(mat_stem[:-4])
    for b in bases:
        for pat in (f"{b}.props.txt", f"{b}_shader.props.txt"):
            p = shader_dir / pat
            if p.is_file():
                out.append(p)
    return out


def main() -> None:
    roles = load_roles()
    evaluate: list[tuple[str, str]] = []
    no_props: list[str] = []
    no_role: list[tuple[str, str, str]] = []

    for mat in sorted(RES.rglob("*.mat")):
        text = mat.read_text(encoding="utf-8", errors="replace")
        if SPEEDTREE_GUID not in text:
            continue
        rel = mat.relative_to(REPO / "l2-unity").as_posix()
        pkg = package_from_mat(mat)
        stem = mat.stem
        if not pkg:
            no_props.append(rel + "\tno_package")
            continue
        props_list = candidate_props(pkg, stem)
        if not props_list:
            no_props.append(rel)
            continue
        props = props_list[0]
        key = (pkg.lower(), props.stem.replace(".props", "").lower())
        if key not in roles and (pkg.lower(), stem.lower()) not in roles:
            no_role.append((rel, f"{pkg}.{stem}", "no index row; props at " + props.name))
            continue
        # evaluate failures known from Unity batch
        if "Giran_CH_statue_deco01_a_spm" in stem:
            evaluate.append((rel, "TexEnvMap/Cubemap statue_cube not executed"))
        elif "genraltree1LC" in stem:
            evaluate.append((rel, "op Texture: StaticMesh Materials[] body in chain"))

    lines_md = [
        "# SpeedTree .mat remaining after run 3 rebake",
        "",
        f"Total remaining: {len(evaluate) + len(no_props) + len(no_role)}",
        "",
        "## (a) Evaluate fails",
        "",
    ]
    for path, why in evaluate:
        lines_md.append(f"- `{path}`: {why}")
    lines_md.extend(["", "## (b) No Shader props (texture/combiner-only .mat)", ""])
    for path in no_props:
        lines_md.append(f"- `{path}`")
    lines_md.extend(["", "## (c) Props exist but no role in index", ""])
    for path, id_, why in no_role:
        lines_md.append(f"- `{path}` ({id_}): {why}")

    OUT_MD.write_text("\n".join(lines_md) + "\n", encoding="utf-8")
    rows = ["category\tmat_path\tdetail\n"]
    for path, why in evaluate:
        rows.append(f"evaluate_fail\t{path}\t{why}\n")
    for path in no_props:
        rows.append(f"no_shader_props\t{path}\t\n")
    for path, id_, why in no_role:
        rows.append(f"no_role\t{path}\t{why}\n")
    OUT_TSV.write_text("".join(rows), encoding="utf-8")
    print(f"wrote {OUT_MD} and {OUT_TSV}")


if __name__ == "__main__":
    main()