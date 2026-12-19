#!/usr/bin/env python3
"""CI guard: L2ActorMaterialSetup (C#) and tools/interlude Python tables stay aligned (#2335 / #2499)."""

from __future__ import annotations

import importlib.util
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ACTOR_SETUP_CS = ROOT / "l2-unity/Assets/Scripts/Fineage.Game/Rendering/L2ActorMaterialSetup.cs"
TABLES_PY = ROOT / "tools/interlude/l2_actor_material_tables.py"


def load_tables():
    spec = importlib.util.spec_from_file_location("l2_actor_material_tables", TABLES_PY)
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


def csharp_table_relative(const_name: str) -> str:
    text = ACTOR_SETUP_CS.read_text(encoding="utf-8")
    m = re.search(
        rf'public const string {re.escape(const_name)}\s*=\s*"([^"]+)";',
        text,
    )
    if not m:
        raise AssertionError(f"{ACTOR_SETUP_CS}: missing public const string {const_name}")
    return m.group(1)


def self_test(mod) -> None:
    assert mod.naming_implies_cutout("dryad_t01")
    assert mod.naming_implies_cutout("a_guard_MElf_m00_t00_h")
    assert not mod.naming_implies_cutout("dryad_t00")
    assert mod.naming_implies_cutout("orc_t01") and not mod.naming_implies_cutout("orc_t00")
    assert mod.original_opaque_specular_shader("claymore_t00_wp")
    assert not mod.original_opaque_specular_shader("dryad_t00")
    print("check-l2-actor-material-setup-parity: self-test ok")


def main() -> int:
    mod = load_tables()
    if "--self-test" in sys.argv:
        self_test(mod)
        return 0

    errors: list[str] = []
    pairs = (
        ("OpaqueSpecularShaderTableRelative", mod.OPAQUE_SPECULAR_SHADER_TABLE_RELATIVE),
        ("MaskedTextureTableRelative", mod.MASKED_TEXTURE_TABLE_RELATIVE),
    )
    for const_name, py_rel in pairs:
        cs_rel = csharp_table_relative(const_name)
        if cs_rel != py_rel:
            errors.append(
                f"C# {const_name}={cs_rel!r} != Python {py_rel!r}; keep tools/interlude/l2_actor_material_tables.py in sync"
            )

    if not mod.OPAQUE_SPECULAR_SHADER_TABLE.is_file():
        errors.append(f"missing opaque specular table {mod.OPAQUE_SPECULAR_SHADER_TABLE}")
    else:
        row_count = sum(
            1
            for line in mod.OPAQUE_SPECULAR_SHADER_TABLE.read_text(encoding="utf-8").splitlines()
            if line and not line.startswith("package\t")
        )
        if row_count < 300:
            errors.append(f"opaque specular table has only {row_count} data rows (expected >= 300)")

    try:
        mod.reset_caches_for_tests()
        assert mod.original_opaque_specular_shader("a_fighterguild_master_MHuman_m00_t00_h")
        assert mod.original_opaque_specular_shader("iron_golem_t01")
    except (FileNotFoundError, ValueError) as exc:
        errors.append(str(exc))

    for e in errors:
        print("check-l2-actor-material-setup-parity: " + e, file=sys.stderr)
    if errors:
        print(f"check-l2-actor-material-setup-parity: {len(errors)} problem(s)", file=sys.stderr)
        return 1
    print("check-l2-actor-material-setup-parity: ok")
    return 0


if __name__ == "__main__":
    sys.exit(main())