#!/usr/bin/env python3
"""Unit tests for prune_staticmeshes_prefab_from_t3d.py (#2548, #2549)."""
from __future__ import annotations

import os
import sys
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import prune_staticmeshes_prefab_from_t3d as pruner  # noqa: E402


class PruneStaticMeshesMatchTests(unittest.TestCase):
    def test_closest_pair_beats_earlier_shifted_duplicate(self) -> None:
        # Even if a shifted duplicate appears earlier in the prefab YAML and falls inside pos_tol,
        # closest-pair matching must keep the exact live instance and orphan the shifted copy.
        live_pos = (-2163.6016, -0.5525, -824.4356)
        shifted_pos = (-2163.6316, -0.5525, -824.4356)  # 0.03m off, earlier in YAML
        dump_actors = [("Rion_Orc_Village_S.Orc_Bank", live_pos)]
        prefab_instances = [
            {"game_object_id": 1, "mesh": "Rion_Orc_Village_S.Orc_Bank", "position": shifted_pos},
            {"game_object_id": 2, "mesh": "Rion_Orc_Village_S.Orc_Bank", "position": live_pos},
        ]
        matched, orphans = pruner.match_actors(dump_actors, prefab_instances)
        self.assertEqual([i["game_object_id"] for i in matched], [2])
        self.assertEqual([i["game_object_id"] for i in orphans], [1])

    def test_deleted_orc_bank_ghost_shifted_1m_is_rejected_as_orphan(self) -> None:
        # Regression for #2548/#2549: StaticMeshActor35 (bDeleteMe=True in 18_14.unr) sits 1.053m
        # from live StaticMeshActor117 and must never match it under default POS_TOL.
        live_117 = (-2163.6016, -0.55247617, -824.43555)
        deleted_35 = (-2164.6477, -0.552381, -824.55255)
        dump_actors = [("Rion_Orc_Village_S.Orc_Bank", live_117)]
        prefab_instances = [
            {"game_object_id": 35, "mesh": "Rion_Orc_Village_S.Orc_Bank", "position": deleted_35},
        ]
        matched, orphans = pruner.match_actors(dump_actors, prefab_instances)
        self.assertEqual(matched, [])
        self.assertEqual([i["game_object_id"] for i in orphans], [35])


if __name__ == "__main__":
    unittest.main()
