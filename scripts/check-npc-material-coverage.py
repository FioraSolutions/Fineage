#!/usr/bin/env python3
"""Fail CI when npcgrp names an NPC texture that has no actor material and is not a known gap.

Spawn-time NPC skin binding resolves every loadable npcgrp row's texture list through
ArmorMaterialSlots -> LoadArmorMaterial (``SysTextures/<pkg>/Materials/<asset>``). A texture without
that .mat is a [ModelTable] / [NpcSpawnSkin] error in the Unity console. The question "which textures
do loadable npcgrp rows need and which are missing" has ONE definition,
``tools/interlude/import_npc_materials.py`` (npc_texture_refs / missing_npc_materials); this guard and
the importer both call it.

Known gaps live in Docs/manifests/npc-textures-unresolved.txt. Anything else: run
``python3 tools/interlude/import_npc_materials.py --missing-materials --export <umodel export>``.

Usage:
  python3 scripts/check-npc-material-coverage.py
  python3 scripts/check-npc-material-coverage.py --self-test
"""
from __future__ import annotations

import importlib.util
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
MANIFEST = ROOT / "Docs/manifests/npc-textures-unresolved.txt"


def load_importer():
    spec = importlib.util.spec_from_file_location("import_npc_materials", ROOT / "tools/interlude/import_npc_materials.py")
    mod = importlib.util.module_from_spec(spec)
    sys.modules["import_npc_materials"] = mod
    spec.loader.exec_module(mod)
    return mod


def read_known(path: Path) -> set[str]:
    names: set[str] = set()
    for raw in path.read_text(encoding="utf-8").splitlines():
        line = raw.split("#", 1)[0].strip()
        if line:
            names.add(line)
    return names


def check(refs: dict[str, str], missing: dict[str, str], known: set[str], name: str) -> list[str]:
    errors: list[str] = []
    for ref, nid in sorted(missing.items()):
        if ref not in known:
            errors.append(f"npcgrp texture '{ref}' (npc {nid}) has no material under SysTextures and is not listed in "
                          f"{name}; import it with tools/interlude/import_npc_materials.py --missing-materials")
    for ref in sorted(known):
        if ref not in refs:
            errors.append(f"{name}: '{ref}' is not a resolved npcgrp texture any more; delete the line")
        elif ref not in missing:
            errors.append(f"{name}: '{ref}' has a material now; delete the line")
    return errors


def self_test(mod) -> None:
    with tempfile.TemporaryDirectory() as tmp:
        t = Path(tmp)
        sysr, anim = t / "SysTextures", t / "Animations"
        (sysr / "LineageMonstersTex" / "Materials").mkdir(parents=True)
        (sysr / "LineageMonstersTex" / "Materials" / "Orc_T00.mat").write_text("x")  # odd casing resolves
        (anim / "LineageMonsters" / "orc_m00").mkdir(parents=True)
        (anim / "LineageMonsters" / "orc_m00" / "orc_m00.prefab").write_text("x")
        folders = t / "folders.tsv"
        folders.write_text("ukx\tfolder\nlineagemonsters\tLineageMonsters\n")
        grp = t / "npcgrp.txt"
        grp.write_text(
            "npc_begin\tnpc_id=1\tmesh_name=[LineageMonsters.orc_m00]\ttexture_name={[LineageMonstersTex.orc_t00];[LineageMonstersTex.orc_t01]}\tx=1\n"
            "npc_begin\tnpc_id=2\tmesh_name=[LineageMonsters.orc_m00]\ttexture_name={[LineageMonstersTex.orc_t09]}\tx=1\n"  # 2nd row of a mesh: not resolved
            "npc_begin\tnpc_id=3\tmesh_name=[LineageMonsters.nope_m00]\ttexture_name={[LineageMonstersTex.nope_t00]}\tx=1\n"  # no prefab
        )
        refs = mod.npc_texture_refs(grp, folders, anim)
        assert refs == {
            "LineageMonstersTex.orc_t00": "1",
            "LineageMonstersTex.orc_t01": "1",
            "LineageMonstersTex.orc_t09": "2",
        }, refs
        missing = mod.missing_npc_materials(grp, folders, anim, sysr)
        assert missing == {
            "LineageMonstersTex.orc_t01": "1",
            "LineageMonstersTex.orc_t09": "2",
        }, missing
        errs = check(refs, missing, set(), "m.txt")
        assert len(errs) == 2 and any("orc_t01" in e for e in errs) and any("orc_t09" in e for e in errs), errs
        assert check(refs, missing, {"LineageMonstersTex.orc_t01", "LineageMonstersTex.orc_t09"}, "m.txt") == []
        errs = check(refs, missing, {"LineageMonstersTex.orc_t01", "LineageMonstersTex.orc_t00", "X.gone"}, "m.txt")
        assert len(errs) == 3 and any("orc_t00" in e and "has a material" in e for e in errs) \
            and any("X.gone" in e for e in errs), errs
    assert mod.naming_implies_cutout("orc_t01") and not mod.naming_implies_cutout("orc_t00")
    assert mod.props_cutout("AlphaTest = true\nAlphaRef = 160\n") == (True, 160)
    assert mod.props_cutout("Opacity = None\nAlphaTest = false\n")[0] is False
    assert mod.props_cutout("Opacity = Texture'a.b'\n")[0] is True
    assert mod.float32_text(160 / 255) == "0.627451"
    print("check-npc-material-coverage self-test OK")


def main() -> int:
    mod = load_importer()
    if "--self-test" in sys.argv:
        self_test(mod)
        return 0
    refs = mod.npc_texture_refs()
    missing = {r: n for r, n in refs.items() if not mod.has_material(r)}
    errors = check(refs, missing, read_known(MANIFEST), MANIFEST.name)
    for e in errors:
        print("check-npc-material-coverage: " + e, file=sys.stderr)
    if errors:
        print(f"check-npc-material-coverage: {len(errors)} problem(s)", file=sys.stderr)
        return 1
    print(f"check-npc-material-coverage OK: {len(refs)} npcgrp NPC textures, {len(read_known(MANIFEST))} documented gaps")
    return 0


if __name__ == "__main__":
    sys.exit(main())
