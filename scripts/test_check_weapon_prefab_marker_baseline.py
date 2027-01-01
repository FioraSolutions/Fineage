import importlib.util
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
_SPEC = importlib.util.spec_from_file_location(
    "check_weapon_prefab_marker_baseline",
    REPO / "scripts/check-weapon-prefab-marker-baseline.py",
)
mod = importlib.util.module_from_spec(_SPEC)
assert _SPEC.loader is not None
_SPEC.loader.exec_module(mod)


class WeaponMarkerBaselineTests(unittest.TestCase):
    def test_baseline_loads(self):
        deg, miss = mod.load_baseline(mod.DEFAULT_BASELINE)
        self.assertGreater(len(deg), 300)
        self.assertEqual(len(miss), 5)
        self.assertFalse(deg & miss)

    def test_check_passes_on_repo(self):
        errors = mod.check(mod.DEFAULT_BASELINE)
        self.assertEqual(errors, [])


if __name__ == "__main__":
    unittest.main()