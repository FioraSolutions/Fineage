#!/usr/bin/env python3
"""Unit tests for effect_prefab_resolver (duplicate Interlude effect prefab stems)."""
from __future__ import annotations

import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import effect_prefab_resolver as resolver  # noqa: E402


class EffectPrefabResolverTests(unittest.TestCase):
    def test_braveheart_wh_heal_ca_resolves_to_v1012_not_late_chronicle_folder(self) -> None:
        scanned = resolver.scan_prefab_paths()
        chosen = resolver.choose_prefab_resource_path("wh_heal_ca", scanned["wh_heal_ca"])
        self.assertIn("wh_heal_v1012", chosen)
        self.assertNotIn("/wh_heal/wh_heal_ca/", chosen)

    def test_shortest_path_legacy_differs_from_interlude_choice(self) -> None:
        scanned = resolver.scan_prefab_paths()
        paths = scanned["wh_heal_ca"]
        shortest = resolver.legacy_shortest_path(paths)
        chosen = resolver.choose_prefab_resource_path("wh_heal_ca", paths)
        self.assertNotEqual(shortest, chosen)

    def test_build_index_matches_choose_for_duplicates(self) -> None:
        scanned = resolver.scan_prefab_paths()
        index = resolver.build_effect_prefab_index()
        for key, paths in scanned.items():
            if len(paths) < 2:
                continue
            self.assertEqual(resolver.choose_prefab_resource_path(key, paths), index[key], key)

    def test_mo_war_cry_stays_on_v78_package(self) -> None:
        scanned = resolver.scan_prefab_paths()
        ca = resolver.choose_prefab_resource_path("mo_war_cry_ca", scanned["mo_war_cry_ca"])
        ta = resolver.choose_prefab_resource_path("mo_war_cry_ta", scanned["mo_war_cry_ta"])
        self.assertIn("mo_war_cry_v78", ca)
        self.assertIn("mo_war_cry_v78", ta)

    def test_non_interlude_duplicate_raises_without_interlude_uc(self) -> None:
        with self.assertRaises(resolver.EffectPrefabResolveError):
            resolver.choose_prefab_resource_path(
                "fake_emitter",
                [
                    "Data/Effects/fake/fake_emitter/fake_emitter",
                    "Data/Effects/fake2/fake_emitter/fake_emitter",
                ],
            )


if __name__ == "__main__":
    unittest.main()