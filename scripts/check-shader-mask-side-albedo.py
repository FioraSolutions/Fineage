#!/usr/bin/env python3
"""Committed world Shader materials (*_mask / *_side and OB_Masked static_mesh) need diffuse PNGs and albedo.

Fails when props name a diffuse texture that is missing from disk, from ue2-texture-index.tsv,
or when the committed .mat has no _BaseMap/_MainTex while the PNG exists (rebake regression).
"""
from __future__ import annotations

import re
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(REPO / "scripts" / "lib"))
from shader_world_diffuse import (  # noqa: E402
    diffuse_short_name,
    diffuse_texture_reference,
    iter_world_shader_albedo_rebake_props,
)

TEX_ROOT = REPO / "l2-unity/Assets/Resources/Data/Textures"
COMMITTED = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/staticmesh-material-committed-mat.tsv"
TEXTURE_INDEX = (
    REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/ue2-texture-index.tsv"
)
ROLE_TSV = (
    REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/staticmesh-material-shader-role.tsv"
)

TEX_FID_RE = re.compile(
    r"- _(?:BaseMap|MainTex):\s*\n\s*m_Texture: \{fileID: (?P<fid>-?\d+)",
    re.MULTILINE,
)


def load_index() -> set[tuple[str, str]]:
    keys: set[tuple[str, str]] = set()
    for line in TEXTURE_INDEX.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        name, pkg, _path = line.split("\t", 2)
        keys.add((name.lower(), pkg.lower()))
    return keys


def load_roles() -> dict[tuple[str, str], str]:
    roles: dict[tuple[str, str], str] = {}
    for line in ROLE_TSV.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        pkg, name, role = line.split("\t", 2)
        roles[(pkg.lower(), name.lower())] = role.strip()
    return roles


def committed_mat(package: str, shader_stem: str) -> Path | None:
    want = (package.lower(), shader_stem.lower())
    for line in COMMITTED.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        pkg, name, asset = line.split("\t", 2)
        if (pkg.lower(), name.lower()) == want:
            return REPO / "l2-unity" / asset.strip().replace("\\", "/")
    return None


def mat_has_albedo(mat_path: Path) -> bool:
    text = mat_path.read_text(encoding="utf-8", errors="replace")
    for m in TEX_FID_RE.finditer(text):
        if m.group("fid") != "0":
            return True
    return False


def self_test() -> None:
    assert diffuse_short_name("dion_punish_t.execution_tx.hope_gray09") == "hope_gray09"


def check() -> list[str]:
    errors: list[str] = []
    index = load_index()
    roles = load_roles()
    for props_path in iter_world_shader_albedo_rebake_props(TEX_ROOT, ROLE_TSV):
        package = props_path.parts[props_path.parts.index("Textures") + 1]
        shader_stem = props_path.name[: -len(".props.txt")]
        role = roles.get((package.lower(), shader_stem.lower()))
        if role != "static_mesh":
            continue
        body = props_path.read_text(encoding="utf-8", errors="replace")
        ref = diffuse_texture_reference(body, shader_package=package, textures_root=TEX_ROOT)
        if not ref:
            errors.append(f"{package}.{shader_stem}: Shader props missing Diffuse Texture'...'")
            continue
        diffuse_stem = diffuse_short_name(ref)
        png = TEX_ROOT / package / f"{diffuse_stem}.png"
        if not png.is_file():
            errors.append(
                f"{package}.{shader_stem}: diffuse PNG missing at "
                f"{png.relative_to(REPO)} (props reference {ref})"
            )
            continue
        if (diffuse_stem.lower(), package.lower()) not in index:
            errors.append(
                f"{package}.{shader_stem}: {diffuse_stem} not in ue2-texture-index.tsv; "
                "run tools/interlude-extract/build_ue2_material_gap.py"
            )
        mat_path = committed_mat(package, shader_stem)
        if mat_path is None or not mat_path.is_file():
            errors.append(f"{package}.{shader_stem}: committed .mat missing")
            continue
        if not mat_has_albedo(mat_path):
            errors.append(
                f"{package}.{shader_stem}: {mat_path.relative_to(REPO)} has no _BaseMap/_MainTex "
                f"but {diffuse_stem}.png exists — rebake material"
            )
    return errors


def main() -> int:
    if "--self-test" in sys.argv:
        self_test()
        print("check-shader-mask-side-albedo: self-test ok")
        return 0
    errors = check()
    if errors:
        print(f"check-shader-mask-side-albedo: {len(errors)} problem(s)", file=sys.stderr)
        for e in errors[:40]:
            print(e, file=sys.stderr)
        if len(errors) > 40:
            print(f"... and {len(errors) - 40} more", file=sys.stderr)
        return 1
    print("check-shader-mask-side-albedo: ok")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())