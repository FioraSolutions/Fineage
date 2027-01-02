#!/usr/bin/env python3
"""Unit tests for sma_collision_flags (#2815)."""
import os
import sys
import unittest

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "scripts", "lib"))

import meta_dump_resolver  # noqa: E402
from sma_collision_flags import (  # noqa: E402
    build_flag_map_from_static_meshes,
    count_missing_collision_flags,
    patch_t3d_static_mesh_collision,
    resolve_collision_flags_from_dump_properties,
)


class SmaCollisionFlagsTests(unittest.TestCase):
    def test_dump_defaults_when_unserialized(self) -> None:
        flags = resolve_collision_flags_from_dump_properties(
            [{"name": "StaticMesh", "type": "Object", "index": -1}]
        )
        self.assertTrue(all(flags[k] for k in flags))

    def test_dump_override_false(self) -> None:
        flags = resolve_collision_flags_from_dump_properties(
            [{"name": "bCollideActors", "value": False}]
        )
        self.assertFalse(flags["bCollideActors"])
        self.assertTrue(flags["bBlockZeroExtentTraces"])

    def test_patch_inserts_missing_lines(self) -> None:
        t3d = (
            "Begin Map\n"
            + meta_dump_resolver.static_mesh_actor_header("ActorA")
            + "\n    StaticMesh=StaticMesh'Pkg.Mesh'\nEnd Actor\nEnd Map\n"
        )
        flag_map = build_flag_map_from_static_meshes(
            [
                {
                    "name": "ActorA",
                    "flags": {
                        "collideActors": True,
                        "blockActors": True,
                        "blockPlayers": True,
                        "blockZeroExtentTraces": False,
                        "blockNonZeroExtentTraces": True,
                    },
                }
            ]
        )
        patched, count = patch_t3d_static_mesh_collision(t3d, flag_map)
        self.assertGreater(count, 0)
        self.assertEqual([], count_missing_collision_flags(patched))
        self.assertIn("bBlockZeroExtentTraces=False", patched)


if __name__ == "__main__":
    unittest.main()