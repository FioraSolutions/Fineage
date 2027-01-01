#!/usr/bin/env python3
"""Unit tests for scripts/gen_imported_mesh_folders.py layout detection."""
import importlib.util
import os
import subprocess
import tempfile
import unittest
from unittest import mock

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))


def load_gen_module():
    path = os.path.join(REPO, "scripts", "gen_imported_mesh_folders.py")
    spec = importlib.util.spec_from_file_location("gen_imported_mesh_folders", path)
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


class GenImportedMeshFoldersTests(unittest.TestCase):
    def test_animation_package_asset_keys_flat_models_layout(self):
        mod = load_gen_module()
        anim = "l2-unity/Assets/Resources/Data/Animations/"

        def fake_tree_dirs(path):
            if path.endswith("LineageAccessory/"):
                return ["Models"]
            return []

        def fake_tree_file_stems(path):
            if path.endswith("LineageAccessory/Models/"):
                return ["mfighter_partymask_m000_a"]
            return []

        with mock.patch.object(mod, "tree_dirs", side_effect=fake_tree_dirs):
            with mock.patch.object(mod, "tree_file_stems", side_effect=fake_tree_file_stems):
                keys = mod.animation_package_asset_keys("LineageAccessory")
        self.assertEqual(keys, ["mfighter_partymask_m000_a"])

    def test_lineage_accessory_row_against_git_head(self):
        mod = load_gen_module()
        keys = mod.animation_package_asset_keys("LineageAccessory")
        self.assertGreater(len(keys), 400, "expected committed LineageAccessory FBX stems")
        self.assertIn("mfighter_partymask_m000_a", keys)

    def test_check_passes_after_regenerate(self):
        proc = subprocess.run(
            ["python3", "scripts/gen_imported_mesh_folders.py", "--check"],
            cwd=REPO,
            capture_output=True,
            text=True,
        )
        self.assertEqual(
            proc.returncode,
            0,
            msg=proc.stdout + proc.stderr,
        )


if __name__ == "__main__":
    unittest.main()