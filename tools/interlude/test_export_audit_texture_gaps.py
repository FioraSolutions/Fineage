#!/usr/bin/env python3
from __future__ import annotations

import importlib.util
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]


def _load():
    spec = importlib.util.spec_from_file_location(
        "export_audit_texture_gaps",
        REPO / "tools/interlude/export_audit_texture_gaps.py",
    )
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


class ExportAuditTextureGapsTests(unittest.TestCase):
    def test_texture_stems_from_baseline_sample(self):
        mod = _load()
        sample = (
            "material_texture\t22_22\tGiran_Village_S.Foo:slot0:Texture:Giran_Village_T.Giran_wall13\n"
        )
        stems = mod.texture_stems_from_baseline(sample, package="Giran_Village_T")
        self.assertEqual(stems, {"giran_village_t": {"Giran_wall13"}})


if __name__ == "__main__":
    unittest.main()