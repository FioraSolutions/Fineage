#!/usr/bin/env python3
from __future__ import annotations

import importlib.util
import sys
import tempfile
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]


def _load():
    spec = importlib.util.spec_from_file_location(
        "export_audit_shader_gaps",
        REPO / "tools/interlude/export_audit_shader_gaps.py",
    )
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


class ExportAuditShaderGapsTests(unittest.TestCase):
    def test_repo_package_name_preserves_casing(self):
        mod = _load()
        with tempfile.TemporaryDirectory() as td:
            root = Path(td)
            (root / "interior_B_t").mkdir()
            name = mod.repo_package_name("interior_b_t")
            self.assertEqual(name, "interior_B_t")


if __name__ == "__main__":
    raise SystemExit(unittest.main())