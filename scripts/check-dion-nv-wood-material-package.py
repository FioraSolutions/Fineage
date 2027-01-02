#!/usr/bin/env python3
"""Dion North Village wood trims must use dion_northvillage_t Modulate2X, not Dion_V_SX URP Lit forks.

Refs #3544: baked 20_22 prefabs and Dion_NorthVillage_S/Materials forks for di_wood* must not
reference dion_v_tx albedo or stock URP Lit when dion_northvillage_t committed rows exist.
"""
from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
NV_FORKS = ROOT / "l2-unity/Assets/Resources/Data/StaticMeshes/Dion_NorthVillage_S/Materials"
NV_COMMITTED = ROOT / "l2-unity/Assets/Resources/Data/Textures/dion_northvillage_t/Materials"
STATIC_MESH_MOD2X = "6461d5134e88a394a853599c274eba57"
URP_LIT = "933532a4fcc9baf4fa0491de14d08ed7"
NV_DI_WOOD_PNG = "72a3991ca4e5d422ca4a6bd093799ecc"
WOOD_STEMS = ("di_wood", "di_wood02", "di_wood01c")
STEM_ALBEDO = {
    "di_wood": NV_DI_WOOD_PNG,
    "di_wood02": "6d763d8a311fd41eda4b64c31e1724c1",
    "di_wood01c": "54641e03474b34679b646783791d7f47",
}

SHADER_GUID_RE = re.compile(
    r"m_Shader: \{fileID: \d+, guid: ([0-9a-f]{32}), type: 3\}"
)
ALBEDO_GUID_RE = re.compile(
    r"- _BaseMap:\s*\n\s*m_Texture: \{fileID: \d+, guid: ([0-9a-f]{32}), type: 3\}"
)
def assert_modulate2x_nv_albedo(mat_path: Path, label: str, errors: list[str]) -> None:
    if not mat_path.is_file():
        errors.append(f"missing {label}: {mat_path.relative_to(ROOT)}")
        return
    text = mat_path.read_text(encoding="utf-8", errors="replace")
    sm = SHADER_GUID_RE.search(text)
    if sm is None or sm.group(1) != STATIC_MESH_MOD2X:
        errors.append(f"{mat_path.relative_to(ROOT)} must use StaticMeshModulate2X ({STATIC_MESH_MOD2X})")
    am = ALBEDO_GUID_RE.search(text)
    if am is None:
        errors.append(f"{mat_path.relative_to(ROOT)} missing _BaseMap")
    elif mat_path.stem in STEM_ALBEDO and am.group(1) != STEM_ALBEDO[mat_path.stem]:
        errors.append(
            f"{mat_path.relative_to(ROOT)} {mat_path.stem} albedo guid must be {STEM_ALBEDO[mat_path.stem]}"
        )


def check_forks(errors: list[str]) -> None:
    for stem in WOOD_STEMS:
        fork = NV_FORKS / f"{stem}.mat"
        committed = NV_COMMITTED / f"{stem}.mat"
        assert_modulate2x_nv_albedo(fork, f"{stem} fork", errors)
        assert_modulate2x_nv_albedo(committed, f"{stem} committed", errors)
        if fork.is_file():
            text = fork.read_text(encoding="utf-8", errors="replace")
            sm = SHADER_GUID_RE.search(text)
            if sm is not None and sm.group(1) == URP_LIT:
                errors.append(f"{fork.relative_to(ROOT)} still on URP Lit")


def self_test() -> None:
    sample = f"m_Shader: {{fileID: 4800000, guid: {STATIC_MESH_MOD2X}, type: 3}}\n"
    assert SHADER_GUID_RE.search(sample) is not None
    print("check-dion-nv-wood-material-package: self-test ok")


def main() -> int:
    if len(sys.argv) > 1 and sys.argv[1] == "--self-test":
        self_test()
        return 0
    errors: list[str] = []
    check_forks(errors)
    if errors:
        print("check-dion-nv-wood-material-package:", file=sys.stderr)
        for e in errors:
            print("  " + e, file=sys.stderr)
        return 1
    print("check-dion-nv-wood-material-package: ok")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())