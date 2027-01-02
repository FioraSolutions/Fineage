#!/usr/bin/env python3
"""Unit tests for staticmesh_actor_render derivation (Refs #1688)."""
import sys
import unittest

sys.path.insert(0, "scripts/lib")
import meta_dump_resolver  # noqa: E402
from sma_render_flags import CLASS_DEFAULTS, resolve_bool  # noqa: E402


class StaticMeshActorRenderTests(unittest.TestCase):
    def test_parse_t3d_render_flags(self):
        text = (
            "Begin Actor Class=StaticMeshActor Name=A\n"
            "StaticMesh=StaticMesh'pkg.mesh'\n"
            "bUnlit=True\n"
            "bShadowCast=False\n"
            "L2LodViewDuration=1.8\n"
            "L2CurrentLod=2\n"
            "RangeForIgnoredRange=20000\n"
            "bIgnoredRange=True\n"
            "StaticMeshInstance=StaticMeshInstance'myLevel.StaticMeshInstance1'\n"
            "End Actor\n"
        )
        import tempfile
        import os

        with tempfile.NamedTemporaryFile("w", suffix=".t3d", delete=False) as handle:
            handle.write(text)
            path = handle.name
        try:
            actors = meta_dump_resolver.parse_t3d_actors(path, {})
            self.assertEqual(1, len(actors))
            actor = actors[0]
            self.assertTrue(actor.b_unlit)
            self.assertFalse(actor.b_shadow_cast)
            self.assertEqual(1.8, actor.l2_lod_view_duration)
            self.assertEqual(2, actor.l2_current_lod)
            self.assertEqual(20000.0, actor.range_for_ignored_range)
            self.assertTrue(actor.b_ignored_range)
            self.assertTrue(actor.has_static_mesh_instance)
        finally:
            os.unlink(path)

    def test_defaults_when_lines_omitted(self):
        flags = {k: None for k in CLASS_DEFAULTS}
        for name, default in CLASS_DEFAULTS.items():
            self.assertEqual(default, resolve_bool({k: v for k, v in flags.items() if v is not None}, name))


if __name__ == "__main__":
    unittest.main()