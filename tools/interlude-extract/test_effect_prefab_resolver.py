#!/usr/bin/env python3
"""Unit tests for effect_prefab_resolver (duplicate Interlude effect prefab stems)."""
from __future__ import annotations

import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

sys.path.insert(0, str(Path(__file__).resolve().parent))
import effect_prefab_resolver as resolver  # noqa: E402

_INTERLUDE_UC_A = (
    "class demo_effect extends Emitter;\r\n"
    "// Reference: Texture'lineageeffect.tex.fake'\r\n"
    "// Reference: StaticMesh'lineageeffect.dec.demo_effect'\r\n"
    "defaultproperties\r\n{\r\n}\r\n"
)
_INTERLUDE_UC_B = (
    "class demo_effect extends Emitter;\r\n"
    "// Reference: Texture'lineageeffect.tex.other'\r\n"
    "// Reference: StaticMesh'lineageeffect.dec.demo_effect'\r\n"
    "defaultproperties\r\n{\r\n     Begin Object Name=Extra\r\n     End Object\r\n}\r\n"
)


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

    def test_distinct_interlude_uc_payloads_error_without_canonical_pin(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            resources = Path(tmp)
            effects = resources / "Data" / "Effects"
            for folder in ("pkg_visual_10", "pkg_visual_20"):
                stem = f"{folder}/demo_effect/demo_effect"
                prefab_dir = effects / folder / "demo_effect"
                prefab_dir.mkdir(parents=True)
                (prefab_dir / "demo_effect.prefab").write_text("prefab", encoding="utf-8")
                uc_body = _INTERLUDE_UC_A if folder == "pkg_visual_10" else _INTERLUDE_UC_B
                (effects / folder / "demo_effect.uc").write_text(uc_body, encoding="utf-8")
            paths = [
                "Data/Effects/pkg_visual_10/demo_effect/demo_effect",
                "Data/Effects/pkg_visual_20/demo_effect/demo_effect",
            ]
            with mock.patch.object(resolver, "RESOURCES", resources), mock.patch.object(
                resolver, "EFFECTS", effects
            ), mock.patch.object(resolver, "_manifest_folders", return_value={}), mock.patch.object(
                resolver, "_placement_folders", return_value={}
            ), mock.patch.object(
                resolver, "_canonical", return_value={}
            ):
                with self.assertRaises(resolver.EffectPrefabResolveError) as ctx:
                    resolver.choose_prefab_resource_path("demo_effect", paths)
        self.assertIn("distinct Interlude .uc payloads", str(ctx.exception))

    def test_identical_interlude_uc_payloads_pick_deterministic_path(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            resources = Path(tmp)
            effects = resources / "Data" / "Effects"
            paths: list[str] = []
            for folder in ("z_pkg", "a_pkg"):
                prefab_dir = effects / folder / "demo_effect"
                prefab_dir.mkdir(parents=True)
                (prefab_dir / "demo_effect.prefab").write_text("prefab", encoding="utf-8")
                (effects / folder / "demo_effect.uc").write_text(_INTERLUDE_UC_A, encoding="utf-8")
                paths.append(f"Data/Effects/{folder}/demo_effect/demo_effect")
            with mock.patch.object(resolver, "RESOURCES", resources), mock.patch.object(
                resolver, "EFFECTS", effects
            ), mock.patch.object(resolver, "_manifest_folders", return_value={}), mock.patch.object(
                resolver, "_placement_folders", return_value={}
            ), mock.patch.object(resolver, "_canonical", return_value={}):
                chosen = resolver.choose_prefab_resource_path("demo_effect", paths)
        self.assertEqual("Data/Effects/a_pkg/demo_effect/demo_effect", chosen)

    def test_at_fatal_strike_ta_canonical_pin_aligns_with_v190_package(self) -> None:
        scanned = resolver.scan_prefab_paths()
        chosen = resolver.choose_prefab_resource_path("at_fatal_strike_ta", scanned["at_fatal_strike_ta"])
        self.assertIn("at_fatal_strike_v190", chosen)


if __name__ == "__main__":
    unittest.main()