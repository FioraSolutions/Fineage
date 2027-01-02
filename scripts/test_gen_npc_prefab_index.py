#!/usr/bin/env python3
"""Unit tests for scripts/gen_npc_prefab_index.py"""
from __future__ import annotations

import importlib.util
import json
import os
import shutil
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

REPO = Path(__file__).resolve().parents[1]
SCRIPT = REPO / "scripts" / "gen_npc_prefab_index.py"


def load_module():
    spec = importlib.util.spec_from_file_location("gen_npc_prefab_index", SCRIPT)
    mod = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    spec.loader.exec_module(mod)
    return mod


class FindAssetSubdirectoryTests(unittest.TestCase):
    def setUp(self) -> None:
        self.mod = load_module()
        self.tmp = tempfile.mkdtemp()

    def tearDown(self) -> None:
        shutil.rmtree(self.tmp, ignore_errors=True)

    def test_exact_case_match(self) -> None:
        os.makedirs(os.path.join(self.tmp, "a_fighterguild_master_MHuman_m00"))
        name = self.mod.find_asset_subdirectory_name(
            self.tmp, "a_fighterguild_master_MHuman_m00"
        )
        self.assertEqual(name, "a_fighterguild_master_MHuman_m00")

    def test_case_insensitive_match(self) -> None:
        os.makedirs(os.path.join(self.tmp, "a_fighterguild_master_MHuman_m00"))
        name = self.mod.find_asset_subdirectory_name(
            self.tmp, "a_fighterguild_master_Mhuman_m00"
        )
        self.assertEqual(name, "a_fighterguild_master_MHuman_m00")

    def test_ambiguous_case_only_folders_raise(self) -> None:
        def fake_listdir(_path: str) -> list[str]:
            return ["asset_stem_A", "asset_stem_a"]

        def fake_isdir(path: str) -> bool:
            if path == self.tmp:
                return True
            base = os.path.basename(path)
            return base in ("asset_stem_A", "asset_stem_a")

        with mock.patch.object(self.mod.os.path, "isdir", fake_isdir):
            with self.assertRaises(self.mod.AmbiguousAssetFolderError) as ctx:
                self.mod.find_asset_subdirectory_name(
                    self.tmp, "ASSET_STEM_a", listdir=fake_listdir
                )
        self.assertEqual(ctx.exception.matches, ["asset_stem_A", "asset_stem_a"])

    def test_missing_subdirectory_returns_none(self) -> None:
        os.makedirs(self.tmp, exist_ok=True)
        self.assertIsNone(self.mod.find_asset_subdirectory_name(self.tmp, "missing_m00"))


class FixtureIndexTests(unittest.TestCase):
    def setUp(self) -> None:
        self.mod = load_module()
        self.root = tempfile.mkdtemp()
        self.res = os.path.join(self.root, "Resources")
        self.meta = os.path.join(self.root, "Meta")
        os.makedirs(self.meta, exist_ok=True)
        os.makedirs(os.path.join(self.res, "Data", "Animations", "LineageNPCs"), exist_ok=True)

        with open(os.path.join(self.meta, "ImportedMeshFolders.tsv"), "w", encoding="utf-8") as f:
            f.write("ukx\tfolder\troot\nlineagenpcs\tLineageNPCs\tAnimations\n")

        self.mod.RES = self.res + "/"
        self.mod.META = self.meta + "/"
        self.mod.FOLDERS_TSV = os.path.join(self.meta, "ImportedMeshFolders.tsv")
        self.mod.NPCGRP_RUNTIME = os.path.join(self.meta, "Npcgrp.txt")
        self.mod.NPCGRP_TSV = os.path.join(self.meta, "npcgrp.tsv")
        self.mod.OUT_JSON = os.path.join(self.meta, "NpcPrefabIndex.json")
        self.mod.MISSING_ALLOWLIST = os.path.join(self.meta, "NpcPrefabIndex.missingMeshes.allowlist.json")

        with open(self.mod.NPCGRP_TSV, "w", encoding="utf-8") as f:
            f.write("id\tclass\tmesh\n1\tc\tLineageNPCs.case_npc_m00\n")
        with open(self.mod.NPCGRP_RUNTIME, "w", encoding="utf-8") as f:
            f.write("npc_begin\tmesh_name=[LineageNPCs.flat_npc_m00]\tnpc_end\n")

    def tearDown(self) -> None:
        shutil.rmtree(self.root, ignore_errors=True)

    def _write_minimal_npc_prefab(self, rel_path: str, asset: str) -> None:
        folder = os.path.join(self.res, os.path.dirname(rel_path))
        os.makedirs(folder, exist_ok=True)
        prefab = os.path.join(self.res, rel_path + ".prefab")
        with open(prefab, "w", encoding="utf-8") as f:
            f.write(
                "--- !u!1 &1\n"
                "GameObject:\n"
                "  m_Name: %s\n"
                "--- !u!114 &2\n"
                "MonoBehaviour:\n  m_Script: {fileID: 0, guid: %s, type: 3}\n"
                % (asset, self.mod.NPC_GUID)
            )

    def test_mesh_without_prefab_is_missing_no_prefab(self) -> None:
        built = self.mod.build_index()
        self.assertEqual(built["missingNoPrefab"], ["LineageNPCs.case_npc_m00", "LineageNPCs.flat_npc_m00"])
        self.assertEqual(built["entries"], [])

    def test_case_folder_and_flat_layout_indexed(self) -> None:
        os.makedirs(
            os.path.join(self.res, "Data", "Animations", "LineageNPCs", "a_npc_MHuman_m00")
        )
        self._write_minimal_npc_prefab(
            "Data/Animations/LineageNPCs/a_npc_MHuman_m00/a_npc_MHuman_m00", "a_npc_MHuman_m00"
        )
        self._write_minimal_npc_prefab(
            "Data/Animations/LineageNPCs/flat_npc_m00", "flat_npc_m00"
        )
        with open(self.mod.NPCGRP_TSV, "w", encoding="utf-8") as f:
            f.write("id\tclass\tmesh\n1\tc\tLineageNPCs.a_npc_Mhuman_m00\n")
        built = self.mod.build_index()
        entries = {row["mesh"]: row["path"] for row in built["entries"]}
        self.assertEqual(
            entries["LineageNPCs.a_npc_Mhuman_m00"],
            "Data/Animations/LineageNPCs/a_npc_MHuman_m00/a_npc_MHuman_m00",
        )
        self.assertEqual(entries["LineageNPCs.flat_npc_m00"], "Data/Animations/LineageNPCs/flat_npc_m00")
        self.assertEqual(built["missingNoPrefab"], [])

    def test_build_index_output_is_deterministic(self) -> None:
        self._write_minimal_npc_prefab(
            "Data/Animations/LineageNPCs/flat_npc_m00", "flat_npc_m00"
        )
        first = json.dumps(self.mod.build_index(), indent=2, sort_keys=True)
        second = json.dumps(self.mod.build_index(), indent=2, sort_keys=True)
        self.assertEqual(first, second)

    def test_prefers_anim_tween_package_when_classic_and_c6_prefabs_exist(self) -> None:
        stem = "a_teleporter_FHuman_m00"
        mesh = "LineageNPCs." + stem
        for pkg in ("LineageNPCs", "LineageNPCs4"):
            rel = f"Data/Animations/{pkg}/{stem}/{stem}"
            self._write_minimal_npc_prefab(rel, stem)

        with open(os.path.join(self.meta, "ImportedMeshFolders.tsv"), "w", encoding="utf-8") as f:
            f.write(
                "ukx\tfolder\troot\n"
                "lineagenpcs\tLineageNPCs\tAnimations\n"
                "lineagenpcs\tLineageNPCs4\tAnimations\n"
            )

        with open(os.path.join(self.meta, "AnimTween.txt"), "w", encoding="utf-8") as f:
            f.write("LineageNPCs4\ta_teleporter_FHuman_anim\tWait\t51\t30\t0\t0.20\n")

        with open(self.mod.NPCGRP_TSV, "w", encoding="utf-8") as f:
            f.write("id\tclass\tmesh\n1\tc\t%s\n" % mesh)
        with open(self.mod.NPCGRP_RUNTIME, "w", encoding="utf-8") as f:
            f.write("npc_begin\tmesh_name=[%s]\tnpc_end\n" % mesh)

        built = self.mod.build_index()
        entries = {row["mesh"]: row["path"] for row in built["entries"]}
        self.assertEqual(
            entries[mesh],
            "Data/Animations/LineageNPCs4/a_teleporter_FHuman_m00/a_teleporter_FHuman_m00",
        )


def main() -> int:
    suite = unittest.defaultTestLoader.loadTestsFromModule(sys.modules[__name__])
    result = unittest.TextTestRunner(verbosity=2).run(suite)
    return 0 if result.wasSuccessful() else 1


if __name__ == "__main__":
    raise SystemExit(main())