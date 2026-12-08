#!/usr/bin/env python3
"""Fail CI when armorgrp names a race-armour texture that has no material and is not a known gap.

Runtime resolves every ``<package>.<asset>`` texture of an armorgrp row through
ArmorMaterialSlots; a texture without ``SysTextures/<package>/Materials/<asset>.mat`` shows up as
a [ModelTable] error in the Unity console (~180 of them used to bury the log). The question
"which textures does armour need and which are missing" has ONE definition,
``tools/interlude/import_race_armor.py`` (armor_texture_refs / missing_armor_materials); this guard
and the importer both call it.

A missing material is acceptable only when the original client does not have the texture either;
those are listed in Docs/manifests/armor-textures-absent-in-original.txt. Anything else: run
``python3 tools/interlude/import_race_armor.py --missing-materials ...`` (see --help).

Usage:
  python3 scripts/check-armor-material-coverage.py
  python3 scripts/check-armor-material-coverage.py --self-test
"""
from __future__ import annotations

import importlib.util
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ARMORGRP = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/Armorgrp_interlude.txt"
ABSENT = ROOT / "Docs/manifests/armor-textures-absent-in-original.txt"


def load_importer():
    spec = importlib.util.spec_from_file_location("import_race_armor", ROOT / "tools/interlude/import_race_armor.py")
    mod = importlib.util.module_from_spec(spec)
    sys.modules["import_race_armor"] = mod
    spec.loader.exec_module(mod)
    return mod


def read_absent(path: Path) -> set[str]:
    names: set[str] = set()
    for raw in path.read_text(encoding="utf-8").splitlines():
        line = raw.split("#", 1)[0].strip()
        if line:
            names.add(line.split(".", 1)[-1].lower())
    return names


def check(mod, armorgrp: Path, absent_file: Path) -> list[str]:
    errors: list[str] = []
    missing = {a.lower(): a for a in mod.missing_armor_materials(armorgrp)}
    known = read_absent(absent_file)
    for low, asset in sorted(missing.items()):
        if low not in known:
            errors.append(
                f"armorgrp texture '{asset}' has no material under SysTextures/{mod.RACE_META[mod.race_from_asset(asset)][1]}/Materials "
                "and is not listed as absent in the original client; import it with "
                "tools/interlude/import_race_armor.py --missing-materials")
    refs = {a.lower() for a in mod.armor_texture_refs(armorgrp)}
    for low in sorted(known):
        if low not in refs:
            errors.append(f"{absent_file.name}: '{low}' is not an armorgrp texture any more; delete the line")
        elif low not in missing:
            errors.append(f"{absent_file.name}: '{low}' has a material now; delete the line")
    return errors


def self_test(mod) -> None:
    with tempfile.TemporaryDirectory() as tmp:
        tmp_path = Path(tmp)
        saved = mod.TEX_ROOT
        mod.TEX_ROOT = tmp_path / "SysTextures"
        try:
            (mod.TEX_ROOT / "MElf" / "Materials").mkdir(parents=True)
            (mod.TEX_ROOT / "MElf" / "Materials" / "melf_m001_t00_u.mat").write_text("x")  # odd casing is fine
            grp = tmp_path / "Armorgrp.txt"
            grp.write_text("tag\tid\tm_Elf_t[0]\tm_Elf_t[1]\tm_Elf_add_t[0]\n"
                           "a\t1\tMElf.MElf_m001_t00_u\tMElf.MElf_m001_t01_u\tNone\n"
                           "a\t2\tLineageAccessoryTex.cap_t00\tMElf.MElf_m001_t00_u\tMElf.MElf_m002_t00_l\n")
            none = tmp_path / "none.txt"
            none.write_text("# nothing absent\n")
            errs = check(mod, grp, none)
            assert len(errs) == 2 and "MElf_m001_t01_u" in errs[0] and "MElf_m002_t00_l" in errs[1], errs
            listed = tmp_path / "listed.txt"
            listed.write_text("MElf.MElf_m001_t01_u  # gone\nMElf.MElf_m002_t00_l\nMElf.MElf_m001_t00_u\nMElf.Nope_t00\n")
            errs = check(mod, grp, listed)
            assert len(errs) == 2 and any("m001_t00_u" in e and "has a material" in e for e in errs) \
                and any("nope_t00" in e for e in errs), errs
        finally:
            mod.TEX_ROOT = saved
    print("check-armor-material-coverage self-test OK")


def main() -> int:
    mod = load_importer()
    if "--self-test" in sys.argv:
        self_test(mod)
        return 0
    errors = check(mod, ARMORGRP, ABSENT)
    for e in errors:
        print("check-armor-material-coverage: " + e, file=sys.stderr)
    if errors:
        print(f"check-armor-material-coverage: {len(errors)} problem(s)", file=sys.stderr)
        return 1
    total = len(mod.armor_texture_refs(ARMORGRP))
    print(f"check-armor-material-coverage OK: {total} armorgrp race-armour textures, "
          f"{len(read_absent(ABSENT))} documented as absent in the original")
    return 0


if __name__ == "__main__":
    sys.exit(main())
