#!/usr/bin/env python3
from __future__ import annotations

import os
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import tile_terrain_official as off  # noqa: E402

CLIENT = os.environ.get("L2_INTERLUDE_CLIENT_ROOT", "/Users/nikitarakitin/Projects/l2-ref/interlude/Lineage II")


class PlacementTests(unittest.TestCase):
    def test_15_21_shifts_location_to_streaming_grid(self) -> None:
        official = off.load_official("15_21")
        dumped = official.location
        placed = off.resolve_placement("15_21", dumped, official)
        gx, gy = off.grid_location_xy("15_21")
        self.assertAlmostEqual(placed[0], gx)
        self.assertAlmostEqual(placed[1], gy)
        self.assertEqual(placed[2], dumped[2])

    def test_21_19_leaves_location_unchanged(self) -> None:
        official = off.load_official("21_19")
        placed = off.resolve_placement("21_19", official.location, official)
        self.assertEqual(placed, official.location)


class HeightUtxAuditTests(unittest.TestCase):
    def test_retail_maps_missing_only_19_11_and_20_11(self) -> None:
        client = Path(CLIENT)
        if not (client / "maps").is_dir():
            self.skipTest(f"no Interlude client at {client}")
        missing = [
            r["tile_id"]
            for r in off.audit_retail_height_utx(client)
            if r["utx_on_client"] == "no"
        ]
        self.assertEqual(sorted(missing), ["19_11", "20_11"])

    def test_shell_neighbor_height_for_missing_utx_19_11(self) -> None:
        import struct

        client = Path(CLIENT)
        repo = Path(__file__).resolve().parents[2]
        jar = repo / "tools/interlude/L2TerrainExtractor/build/libs/l2terrain-1.0.0-all.jar"
        if not jar.is_file() or not (client / "maps/19_11.unr").is_file():
            self.skipTest("need client 19_11.unr and L2TerrainExtractor jar")
        out = Path(__file__).resolve().parents[2] / ".work/test-shell-height-19_11"
        out.mkdir(parents=True, exist_ok=True)
        path = off.extract_level_height_raw("19_11", client, out, jar)
        self.assertEqual(path.stat().st_size, 256 * 256 * 2)
        samples = set(struct.unpack("<65536H", path.read_bytes()))
        self.assertEqual(samples, {16384})


if __name__ == "__main__":
    unittest.main()