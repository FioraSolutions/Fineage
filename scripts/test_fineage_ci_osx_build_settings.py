#!/usr/bin/env python3
"""Guard FineageCiOsxBuildSettings.cs for CI macOS architecture (#2768)."""
from __future__ import annotations

import sys
import unittest
from pathlib import Path

SOURCE = (
    Path(__file__).resolve().parent.parent
    / "l2-unity"
    / "Assets"
    / "Editor"
    / "FineageCiOsxBuildSettings.cs"
)


class FineageCiOsxBuildSettingsTest(unittest.TestCase):
    def setUp(self) -> None:
        self.text = SOURCE.read_text(encoding="utf-8")

    def test_wrapped_in_standalone_osx_define(self) -> None:
        self.assertTrue(self.text.startswith("#if UNITY_STANDALONE_OSX"))
        self.assertIn("#endif", self.text)

    def test_uses_github_sha_not_github_actions(self) -> None:
        self.assertIn("GITHUB_SHA", self.text)
        self.assertNotIn('GetEnvironmentVariable("GITHUB_ACTIONS")', self.text)

    def test_initialize_on_load_method(self) -> None:
        self.assertIn("[InitializeOnLoadMethod]", self.text)

    def test_sets_arm64_architecture(self) -> None:
        self.assertIn("OSArchitecture.ARM64", self.text)


if __name__ == "__main__":
    unittest.main(verbosity=2)