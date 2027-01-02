#!/usr/bin/env python3
"""StaticMesh sway data guards (original per-mesh bake + derived actor index + Env.int wind)."""
import importlib.util
import os
import unittest
from unittest import mock

HERE = os.path.dirname(os.path.abspath(__file__))
spec = importlib.util.spec_from_file_location("staticmesh_sway_actors", os.path.join(HERE, "staticmesh_sway_actors.py"))
sma = importlib.util.module_from_spec(spec)
spec.loader.exec_module(sma)

# Rows read from the Interlude client .usx by tools/interlude-extract/ExportStaticMeshSway.java
# (Cruma), spot-checked against the earlier lossless props dump. Each covers a distinct value.
ORIGINAL_SAMPLE = {
    "speaking_tree_s.tree.splandtree1": ("speaking_tree_s", True, 15.0, 1.0),
    "speaking_tree_s.Tree_A.splandtree1_A": ("speaking_tree_s", False, 1.0, 1.0),
    "elmo_fielddeco_s.Rune_Deco.Rune_grass003": ("elmo_fielddeco_s", True, 0.3, 1.0),
    "Primitive_FieldOBJ_S.Landmark_s.PriPlain_LandMark1_tree01": ("Primitive_FieldOBJ_S", True, 30.0, 1.0),
    "rune_fielddeco_s_1.grazing.grazingtree01": ("rune_fielddeco_s_1", True, 10.0, 1.0),
    "field_deco_S.Aden_grass.Aden_gardengrass002": ("field_deco_S", True, 5.0, 1.0),
    "godad_tree_s.tree.sill_tree01": ("godad_tree_s", False, 15.0, 1.0),
    "cruma_s.C_02": ("cruma_s", False, 0.0, 1.0),
}


class MeshTable(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.table = sma.load_mesh_table()

    def test_covers_every_original_staticmesh(self):
        # 207 StaticMeshes/*.usx, 8583 UStaticMesh exports, none unreadable.
        self.assertEqual(len(self.table), 8583)
        self.assertEqual(sum(1 for v in self.table.values() if v[2]), 322)

    def test_sample_matches_original(self):
        for mesh, (pkg, sway, freq, angle) in ORIGINAL_SAMPLE.items():
            row = self.table.get(mesh.lower())
            self.assertIsNotNone(row, mesh + " missing from the bake")
            self.assertEqual(row[0], mesh)
            self.assertEqual(row[1], pkg)
            self.assertEqual(row[2], sway, mesh)
            self.assertAlmostEqual(float(row[3]), freq, places=5, msg=mesh)
            self.assertAlmostEqual(float(row[4]), angle, places=5, msg=mesh)


class ActorIndex(unittest.TestCase):
    def test_committed_index_is_current(self):
        text, _, _ = sma.build()
        with open(sma.OUT, encoding="utf-8") as f:
            self.assertEqual(f.read(), text, "run scripts/staticmesh_sway_actors.py --write")

    def test_only_bsway_meshes_are_indexed(self):
        table = sma.load_mesh_table()
        _, rows, _ = sma.build()
        sway = [r for r in rows if r[4] == "sway"]
        self.assertGreater(len(sway), 0)
        for r in sway:
            entry = table[r[2].lower()]
            self.assertTrue(entry[2], r[2] + " is indexed but has no bSwayObject")
            self.assertGreater(float(r[11]), 0.0, r[2] + " sways with Frequency <= 0")
        names = {r[2].lower() for r in rows}
        self.assertNotIn("speaking_tree_s.tree_a.splandtree1_a", names, "mesh without bSwayObject must not sway")

    def test_missing_mesh_is_an_explicit_row(self):
        _, rows, errors = sma.build()
        missing = [r for r in rows if r[4] == "missing-mesh"]
        self.assertEqual(len(missing), len(errors))
        for r in missing:
            self.assertTrue(r[2] and r[3], "missing-mesh rows must name the mesh and package")

    def test_committed_actor_index_has_no_missing_mesh_rows(self):
        with open(sma.OUT, encoding="utf-8") as f:
            for n, line in enumerate(f, 1):
                if n == 1:
                    continue
                cells = line.rstrip("\n").split("\t")
                if len(cells) < 5:
                    continue
                self.assertNotEqual(cells[4], "missing-mesh", sma.OUT + ":" + str(n))


class GuardExit(unittest.TestCase):
    def test_check_returns_nonzero_when_build_reports_missing_mesh(self):
        row = ["17_25", "StaticMeshActor1", "Giran_Village_S.Giran_Platform01", "Giran_Village_S",
               "missing-mesh", "0", "0", "0", "0", "0", "0", "", ""]
        text = sma.HEADER + "\n" + "\t".join(row) + "\n"
        errors = ["17_25 StaticMeshActor1: mesh Giran_Village_S.Giran_Platform01 has no row in package Giran_Village_S"]
        with mock.patch.object(sma, "build", return_value=(text, [row], errors)):
            with mock.patch("builtins.open", mock.mock_open(read_data=text)):
                self.assertEqual(sma.main(), 1)


class Rotators(unittest.TestCase):
    """A re-export must not churn the index by writing the same yaw with the other sign."""

    def test_yaw_is_normalised_to_one_turn(self):
        for line in ("Rotation=(Pitch=0,Yaw=-26016,Roll=0)",
                     "SwayRotationOrig=(Yaw=84992)",
                     "Rotation=(Yaw=65536)"):
            yaw = sma.rot(line)[1]
            self.assertGreaterEqual(yaw, 0, line)
            self.assertLess(yaw, sma.ROTATOR_UNITS, line)

    def test_a_full_yaw_turn_is_the_same_pose(self):
        self.assertEqual(sma.rot("SwayRotationOrig=(Yaw=-26016)"),
                         sma.rot("SwayRotationOrig=(Yaw=39520)"))

    def test_pitch_and_roll_are_left_exactly_as_dumped(self):
        # L2StaticMeshSwayStep interpolates pitch/roll from Orig to an absolute target, so shifting
        # them by a turn moves the pose; only yaw is reduced.
        self.assertEqual((-100, 0, -2048), sma.rot("Rotation=(Pitch=-100,Yaw=-65536,Roll=-2048)"))

    def test_committed_index_has_yaw_in_one_turn(self):
        with open(sma.OUT, encoding="utf-8") as f:
            for n, line in enumerate(f, 1):
                if n == 1:
                    continue
                cells = line.rstrip("\n").split("\t")
                if len(cells) != 13:
                    continue
                self.assertTrue(0 <= int(cells[9]) < sma.ROTATOR_UNITS, line)


class Wind(unittest.TestCase):
    def test_env_int_direction(self):
        path = os.path.join(sma.WORLD, "env-wind.ini")
        with open(path, encoding="utf-8") as f:
            lines = [l.strip() for l in f if l.strip() and not l.startswith(";")]
        self.assertIn("[WIND]", lines)
        self.assertIn("Direction=(X=0,Y=1)", lines)


if __name__ == "__main__":
    unittest.main()
