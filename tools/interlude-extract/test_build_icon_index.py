#!/usr/bin/env python3
"""Every Interlude item icon must resolve; the ones that cannot are enumerated, not skipped."""
from __future__ import annotations

import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import build_icon_index as icons  # noqa: E402

REPO = Path(__file__).resolve().parents[2]


class IconIndexTests(unittest.TestCase):
    def setUp(self) -> None:
        self.stems = sorted({p.stem for p in icons.ICONS.glob("*.png")})
        self.resolvable = {stem.lower() for stem in self.stems}

    def test_object_name_is_package_agnostic(self) -> None:
        self.assertEqual(icons.object_name("icon.item_normal52"), "item_normal52")
        self.assertEqual(icons.object_name("BranchIcon.Icon.g_rune_is_lv01"), "g_rune_is_lv01")
        self.assertEqual(icons.object_name("item_normal52"), "item_normal52")

    def test_every_interlude_icon_reference_resolves_or_is_enumerated(self) -> None:
        enumerated = {
            reference
            for reference, _name, _tables in (
                line.split("\t") for line in
                icons.EXCEPTIONS.read_text(encoding="utf-8").splitlines()
                if line and not line.startswith("#") and "\t" in line
            )
        }
        unresolved = []
        for reference in icons.references():
            if icons.object_name(reference).lower() in self.resolvable:
                continue
            if reference not in enumerated:
                unresolved.append(reference)
        self.assertEqual([], unresolved,
                         "icon references that resolve to nothing and are not enumerated")

    def test_no_two_icon_files_differ_only_by_case(self) -> None:
        # A case-sensitive Linux build cannot choose between them, so this is a hard error.
        self.assertEqual([], icons.collisions(self.stems))

    def test_no_finder_copy_icon_stems(self) -> None:
        bad = [s for s in self.stems if icons.FINDER_COPY_STEM.search(s)]
        self.assertEqual([], bad, "Finder-copy icon names (foo 1.png) must not be indexed (#2034)")

    def test_the_manifest_lists_every_icon(self) -> None:
        lines = icons.MANIFEST.read_text(encoding="utf-8").splitlines()
        listed = {line.split("\t")[1] for line in lines if line and not line.startswith("#")}
        self.assertEqual({s.lower() for s in self.stems}, listed)

    def test_the_manifest_matches_a_fresh_build(self) -> None:
        self.assertEqual(icons.manifest_lines(self.stems),
                         icons.MANIFEST.read_text(encoding="utf-8").splitlines())

    def test_runtime_exception_table_matches_docs_extract(self) -> None:
        self.assertTrue(icons.RUNTIME_EXCEPTIONS.is_file())
        self.assertEqual(
            icons.EXCEPTIONS.read_text(encoding="utf-8"),
            icons.RUNTIME_EXCEPTIONS.read_text(encoding="utf-8"),
        )

    def test_the_classic_tables_are_not_part_of_the_interlude_exception_set(self) -> None:
        # Classic is a separate source (base dictionary), not Interlude data. Its later-chronicle
        # names must never appear as enumerated Interlude exceptions.
        classic_only = {
            icons.object_name(ref).lower()
            for ref in icons.references(icons.CLASSIC_TABLES)
        } - {
            icons.object_name(ref).lower()
            for ref in icons.references(icons.ITEM_TABLES)
        }
        exceptions = {
            icons.object_name(line.split("\t")[0]).lower()
            for line in icons.EXCEPTIONS.read_text(encoding="utf-8").splitlines()
            if line and not line.startswith("#") and "\t" in line
        }
        self.assertTrue(classic_only, "Classic tables should contribute non-Interlude names")
        self.assertEqual(set(), classic_only & exceptions)

    def test_a_case_collision_is_reported_not_taken_first(self) -> None:
        stems = ["Item_Normal52", "item_normal52"]
        clashes = icons.collisions(stems)
        self.assertEqual([("item_normal52", ["Item_Normal52", "item_normal52"])], clashes)
        lines = icons.manifest_lines(stems)
        self.assertIn("!Item_Normal52\t!item_normal52", lines)
        self.assertIn("!item_normal52\t!item_normal52", lines)


if __name__ == "__main__":
    unittest.main()
