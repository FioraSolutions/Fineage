"""Unit tests for check-baked-staticmesh-material-submesh-parity.py (#3541)."""
from __future__ import annotations

import importlib.util
import sys
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
GUARD = REPO / "scripts/check-baked-staticmesh-material-submesh-parity.py"
spec = importlib.util.spec_from_file_location("check_baked_staticmesh_material_submesh_parity", GUARD)
mod = importlib.util.module_from_spec(spec)
assert spec and spec.loader
sys.modules[spec.name] = mod
spec.loader.exec_module(mod)


class TestBakedStaticMeshMaterialSubmeshParity(unittest.TestCase):
    def test_self_test_runs(self) -> None:
        mod.self_test()


if __name__ == "__main__":
    unittest.main()