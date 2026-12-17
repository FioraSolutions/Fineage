#!/usr/bin/env python3
"""Unit tests for scripts/check-prefab-nested-references.py."""

from __future__ import annotations

import subprocess
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
GUARD = ROOT / "scripts" / "check-prefab-nested-references.py"


class PrefabNestedReferencesGuardTests(unittest.TestCase):
    def test_missing_nested_source_guid_fails(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            assets = Path(tmp) / "Assets"
            assets.mkdir()
            (assets / "child.mat.meta").write_text(
                "fileFormatVersion: 2\nguid: aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa\n",
                encoding="utf-8",
            )
            (assets / "broken.prefab").write_text(
                "%YAML 1.1\n"
                "--- !u!1001 &1\n"
                "PrefabInstance:\n"
                "  m_SourcePrefab: {fileID: 100100000, guid: bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb, type: 3}\n",
                encoding="utf-8",
            )
            proc = subprocess.run(
                ["python3", str(GUARD), "--assets", str(assets)],
                capture_output=True,
                text=True,
            )
            self.assertEqual(1, proc.returncode)
            self.assertIn("bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb", proc.stderr)

    def test_resolved_nested_guid_passes(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            assets = Path(tmp) / "Assets"
            assets.mkdir()
            (assets / "source.prefab.meta").write_text(
                "fileFormatVersion: 2\nguid: cccccccccccccccccccccccccccccccc\n",
                encoding="utf-8",
            )
            (assets / "wrapper.prefab").write_text(
                "m_SourcePrefab: {fileID: 100100000, guid: cccccccccccccccccccccccccccccccc, type: 3}\n",
                encoding="utf-8",
            )
            proc = subprocess.run(
                ["python3", str(GUARD), "--assets", str(assets)],
                capture_output=True,
                text=True,
            )
            self.assertEqual(0, proc.returncode, msg=proc.stderr)

    def test_dangling_local_file_id_fails(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            assets = Path(tmp) / "Assets"
            assets.mkdir()
            (assets / "broken.prefab").write_text(
                "%YAML 1.1\n"
                "--- !u!1 &10\n"
                "GameObject:\n"
                "  m_Component:\n"
                "  - component: {fileID: 999}\n",
                encoding="utf-8",
            )
            proc = subprocess.run(
                ["python3", str(GUARD), "--assets", str(assets)],
                capture_output=True,
                text=True,
            )
            self.assertEqual(1, proc.returncode)
            self.assertIn("999", proc.stderr)


if __name__ == "__main__":
    unittest.main()