#!/usr/bin/env python3
"""The one Meta placement dump rule (#2064), pinned on the Python side.

The t3d is a tile's only placement dump. A tile that still carries the retired
``Meta/StaticMeshActor.json`` sidecar fails the resolver, naming the tile, both paths and
the actor diff, instead of one dump silently winning. These assertions mirror
``tools/client-domain.Tests/L2MetaDumpResolverTests.cs``; the two resolvers must agree.
"""
import os
import re
import sys
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "lib"))

import meta_dump_resolver as resolver  # noqa: E402


def _block(name, mesh, x, y, z, yaw=0, sway_yaw=None):
    body = (
        "    Begin Actor Class=StaticMeshActor Name=%s\n"
        "        StaticMesh=StaticMesh'%s'\n"
        "        Location=(X=%s,Y=%s,Z=%s)\n"
        "        Rotation=(Yaw=%d)\n"
        % (name, mesh, x, y, z, yaw)
    )
    if sway_yaw is not None:
        body += "        SwayRotationOrig=(Yaw=%d)\n" % sway_yaw
    body += "        DrawScale=1.000000\n    End Actor\n"
    return body


def _t3d(*blocks):
    return "Begin Map Name=Test\n" + "".join(blocks) + "End Map\n"


def _sidecar(*actors):
    rows = []
    for name, mesh, x, y, z, yaw in actors:
        rows.append('{"name":"%s","staticMesh":"%s","x":%s,"y":%s,"z":%s,"yaw":%d}'
                    % (name, mesh, x, y, z, yaw))
    return '{"x":0,"y":0,"z":0,"staticMeshes":[%s]}' % ",".join(rows)


class MetaDumpResolver(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.maps = os.path.join(self.tmp.name, "Maps")

    def tearDown(self):
        self.tmp.cleanup()

    def meta(self, tile):
        path = os.path.join(self.maps, tile, "Meta")
        os.makedirs(path)
        return path

    def test_t3d_only_resolves_to_that_dump(self):
        meta = self.meta("17_25")
        with open(os.path.join(meta, "17_25.t3d"), "w", encoding="utf-8") as handle:
            handle.write(_t3d(_block("StaticMeshActor1", "speaking1F_S.Cylinder01", 1, 2, 3)))

        dump = resolver.resolve_from_meta_dir(meta, "17_25")

        self.assertEqual("t3d", dump.source)
        self.assertEqual(os.path.join(meta, "17_25.t3d"), dump.dump_path)
        self.assertTrue(dump.has_actors)
        self.assertEqual(["speaking1f_s.cylinder01"], [a.mesh for a in dump.actors])

    def test_no_dump_fails_naming_the_tile_and_the_expected_path(self):
        meta = self.meta("17_24")
        dump = resolver.resolve_from_meta_dir(meta, "17_24")

        self.assertEqual("none", dump.source)
        self.assertIsNone(dump.dump_path)

        with self.assertRaises(FileNotFoundError) as raised:
            resolver.require_t3d_path(dump)
        self.assertIn("17_24", str(raised.exception))
        self.assertIn(os.path.join(meta, "17_24.t3d"), str(raised.exception))

    def test_lingering_sidecar_fails_with_tile_paths_and_diff(self):
        meta = self.meta("17_25")
        t3d = os.path.join(meta, "17_25.t3d")
        sidecar = os.path.join(meta, resolver.LEGACY_JSON)
        with open(t3d, "w", encoding="utf-8") as handle:
            handle.write(_t3d(_block("StaticMeshActor1", "speaking1F_S.Cylinder01", 1, 2, 3)))
        # The sidecar also carried the three editor-deleted actors the t3d never has.
        with open(sidecar, "w", encoding="utf-8") as handle:
            handle.write(_sidecar(
                ("StaticMeshActor1", "speaking1F_S.Cylinder01", 1, 2, 3, 0),
                ("StaticMeshActor574", "FX_E_S.Flameset.Default_Flame01", 10, 20, 30, 0),
                ("StaticMeshActor586", "FX_E_S.Flameset.Default_Flame01", 11, 21, 31, 0),
                ("StaticMeshActor627", "FX_E_S.Flameset.Default_Flame01", 12, 22, 32, 0),
            ))

        with self.assertRaises(resolver.MetaDumpConflict) as raised:
            resolver.resolve_from_meta_dir(meta, "17_25")

        message = str(raised.exception)
        self.assertIn("17_25", message)
        self.assertIn(t3d, message)
        self.assertIn(sidecar, message)
        for name in ("StaticMeshActor574", "StaticMeshActor586", "StaticMeshActor627"):
            self.assertIn("right-only " + name, message)
        self.assertIn("delete the json", message.lower())

    def test_sidecar_without_a_t3d_still_fails(self):
        meta = self.meta("16_24")
        with open(os.path.join(meta, resolver.LEGACY_JSON), "w", encoding="utf-8") as handle:
            handle.write(_sidecar(("StaticMeshActor1", "giran_village_s.giran_platform01", 0, 0, 0, 0)))

        with self.assertRaises(resolver.MetaDumpConflict) as raised:
            resolver.resolve_from_meta_dir(meta, "16_24")

        self.assertIn("16_24", str(raised.exception))
        self.assertIn("but the tile has no t3d", str(raised.exception))

    def test_same_placement_is_mesh_position_and_yaw_only(self):
        a = resolver.Actor("A", "speaking1F_S.Cylinder01", 1.0, 2.0, 3.0, (0, 100, 0))
        b = resolver.Actor("B", "SPEAKING1F_S.Cylinder01", 1.2, 2.0, 3.0, (0, 65536 + 101, 0))

        self.assertTrue(resolver.same_placement(a, b))

        c = resolver.Actor("C", "FX_E_S.Flameset.Default_Flame01", 1.2, 2.0, 3.0, (0, 101, 0))
        self.assertFalse(resolver.same_placement(a, c))

    def test_actor_diff_is_none_when_both_sides_agree(self):
        a = resolver.Actor("A", "a.b", 0.0, 0.0, 0.0, (0, 0, 0))

        self.assertIsNone(resolver.describe_actor_diff([a], [a]))
        self.assertIsNotNone(resolver.describe_actor_diff([a], []))

    def test_committed_tiles_resolve_to_the_t3d(self):
        for tile in ("17_25", "16_24", "16_25", "l2_lobby"):
            dump = resolver.resolve(tile)
            self.assertEqual("t3d", dump.source, tile)
            self.assertFalse(os.path.isfile(os.path.join(dump.meta_dir, resolver.LEGACY_JSON)),
                             tile + " still carries the retired StaticMeshActor.json")

    def test_17_25_keeps_its_983_live_actors(self):
        # #2064: the sidecar said 984 (three bDeleteMe actors, two foreign props, one renumbered
        # actor) while the map has 983. Pinning the count and the renumbered name keeps the next
        # Phase A write from quietly going back to 984.
        dump = resolver.resolve("17_25")
        names = {actor.name for actor in dump.actors}

        self.assertEqual(983, len(dump.actors))
        self.assertNotIn("StaticMeshActor551", names)
        self.assertNotIn("StaticMeshActor574", names)

    def test_every_committed_tile_parses_to_the_same_actor_count(self):
        # The bake, the resolver and this parser must not drift: they read the same file, so the
        # actor count and the first/last actor name must agree. A fourth hand-written parser is
        # what #2087 review point 6 asked to stop; this is the invariant that keeps them honest.
        for tile in resolver.committed_tiles():
            dump = resolver.resolve(tile)
            path = dump.t3d_path
            self.assertIsNotNone(path, tile + " has no t3d")
            parsed = resolver.parse_t3d_actors(path)

            self.assertEqual(len(dump.actors), len(parsed), tile + " actor count")
            self.assertEqual([a.name for a in dump.actors], [a.name for a in parsed], tile + " actor order")

    def test_bake_yaw_uses_sway_field_only_when_mesh_sways(self):
        mesh_sways = {
            "field_deco_s.aden_grass.aden_gardengrass002": True,
            "field_deco_orc_s.orc_rock06": False,
        }
        t3d = _t3d(
            _block("SwayActor", "field_deco_S.Aden_grass.Aden_gardengrass002", 0, 0, 0, 100, 5000),
            _block("RockActor", "Field_Deco_Orc_S.Orc_Rock06", 1, 0, 0, 1024, 17408),
        )
        tmp = tempfile.NamedTemporaryFile(mode="w", suffix=".t3d", delete=False, encoding="utf-8")
        try:
            tmp.write(t3d)
            tmp.close()
            actors = resolver.parse_t3d_actors(tmp.name, mesh_sways)
            by_name = {a.name: a for a in actors}
            self.assertEqual(5000, by_name["SwayActor"].yaw)
            self.assertEqual(1024, by_name["RockActor"].yaw)
        finally:
            os.unlink(tmp.name)

    def test_legacy_t3d_with_only_sway_rotation_uses_it_for_non_sway_meshes(self):
        mesh_sways = {"field_deco_orc_s.orc_rock06": False}
        block = (
            "    Begin Actor Class=StaticMeshActor Name=LegacyRock\n"
            "        StaticMesh=StaticMesh'Field_Deco_Orc_S.Orc_Rock06'\n"
            "        Location=(X=0,Y=0,Z=0)\n"
            "        SwayRotationOrig=(Yaw=1024)\n"
            "        DrawScale=1.000000\n"
            "    End Actor\n"
        )
        tmp = tempfile.NamedTemporaryFile(mode="w", suffix=".t3d", delete=False, encoding="utf-8")
        try:
            tmp.write(_t3d(block))
            tmp.close()
            actors = resolver.parse_t3d_actors(tmp.name, mesh_sways)
            self.assertEqual(1024, actors[0].yaw)
        finally:
            os.unlink(tmp.name)

    def test_resolver_matches_an_independent_block_scan_of_every_t3d(self):
        # Independent of resolver.parse_t3d_actors: split the file on actor blocks with a regex
        # and count the StaticMeshActor blocks that place a mesh (StaticMesh=None places nothing
        # and is skipped by the resolver and by the bake). A parser that silently drops or
        # duplicates actors shows up here.
        block_re = re.compile(r"Begin Actor Class=StaticMeshActor Name=(\S+)(.*?)End Actor", re.S)
        for tile in resolver.committed_tiles():
            dump = resolver.resolve(tile)
            text = open(dump.t3d_path, encoding="utf-8", errors="replace").read()
            scanned = [
                name for name, body in block_re.findall(text)
                if re.search(r"^\s*StaticMesh=", body, re.M)
                and not re.search(r"^\s*StaticMesh=None\s*$", body, re.M)
            ]
            self.assertEqual(scanned, [a.name for a in dump.actors], tile + " actor names")


if __name__ == "__main__":
    unittest.main()
