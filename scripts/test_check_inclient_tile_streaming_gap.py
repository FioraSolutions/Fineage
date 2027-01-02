#!/usr/bin/env python3
"""Unit tests for scripts/check-inclient-tile-streaming-gap.py."""
from __future__ import annotations

import importlib.util
import json
import tempfile
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
_SPEC = importlib.util.spec_from_file_location(
    "check_inclient_tile_streaming_gap",
    REPO / "scripts/check-inclient-tile-streaming-gap.py",
)
guard = importlib.util.module_from_spec(_SPEC)
assert _SPEC.loader is not None
_SPEC.loader.exec_module(guard)


class CheckInclientTileStreamingGapTests(unittest.TestCase):
    def test_map_tile_id_pattern(self) -> None:
        self.assertTrue(guard.MAP_TILE_ID.match("19_20"))
        self.assertFalse(guard.MAP_TILE_ID.match("9_99"))
        self.assertFalse(guard.MAP_TILE_ID.match("19_20x"))

    def test_check_flags_orphan_pending_tile(self) -> None:
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            manifest = root / "manifest.json"
            manifest.write_text(
                json.dumps(
                    {
                        "tiles": [
                            {"id": "19_20", "inClient": True},
                            {"id": "22_22", "inClient": True},
                        ]
                    }
                ),
                encoding="utf-8",
            )
            streaming = root / "TileStreamingManifest.asset"
            streaming.write_text("prefabTileIds:\n  - 22_22\n", encoding="utf-8")
            catalog = root / "catalog.json"
            catalog.write_text(
                json.dumps({"schemaVersion": "1", "tiles": ["19_20", "22_22"]}),
                encoding="utf-8",
            )
            baseline = root / "baseline.txt"
            baseline.write_text("#\n22_22\n", encoding="utf-8")
            prefab = (
                root
                / "l2-unity/Assets/Resources/Data/Maps/22_22/22_22.prefab"
            )
            prefab.parent.mkdir(parents=True)
            prefab.write_text("prefab", encoding="utf-8")

            old = (
                guard.MANIFEST,
                guard.STREAMING_MANIFEST,
                guard.CLIENT_CATALOG,
                guard.REPO,
            )
            try:
                guard.MANIFEST = manifest
                guard.STREAMING_MANIFEST = streaming
                guard.CLIENT_CATALOG = catalog
                guard.REPO = root

                errors = guard.check(baseline)
                self.assertTrue(any("19_20" in e for e in errors))
            finally:
                (
                    guard.MANIFEST,
                    guard.STREAMING_MANIFEST,
                    guard.CLIENT_CATALOG,
                    guard.REPO,
                ) = old


if __name__ == "__main__":
    unittest.main()