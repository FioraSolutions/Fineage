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

    def test_committed_retail_missing_catalog_matches_audit(self) -> None:
        catalog = sorted(off.RETAIL_MISSING_HEIGHT_TILE_IDS)
        client = Path(CLIENT)
        if not (client / "maps").is_dir():
            self.assertEqual(catalog, ["19_11", "20_11"])
            return
        missing = sorted(
            r["tile_id"]
            for r in off.audit_retail_height_utx(client)
            if r["utx_on_client"] == "no"
        )
        self.assertEqual(catalog, missing)

    def test_19_11_classified_missing_retail_height_package(self) -> None:
        client = Path(CLIENT)
        repo = Path(__file__).resolve().parents[2]
        jar = repo / "tools/interlude/L2TerrainExtractor/build/libs/l2terrain-1.0.0-all.jar"
        if not jar.is_file() or not (client / "maps/19_11.unr").is_file():
            self.skipTest("need client 19_11.unr and L2TerrainExtractor jar")
        source = off.classify_height_source("19_11", client, jar)
        self.assertEqual(source, off.HEIGHT_SOURCE_MISSING_RETAIL)

    def test_extract_level_height_rejects_19_11_without_vertex_grid(self) -> None:
        client = Path(CLIENT)
        repo = Path(__file__).resolve().parents[2]
        jar = repo / "tools/interlude/L2TerrainExtractor/build/libs/l2terrain-1.0.0-all.jar"
        if not jar.is_file() or not (client / "maps/19_11.unr").is_file():
            self.skipTest("need client 19_11.unr and L2TerrainExtractor jar")
        out = Path(__file__).resolve().parents[2] / ".work/test-shell-height-19_11"
        out.mkdir(parents=True, exist_ok=True)
        with self.assertRaises(SystemExit) as caught:
            off.extract_level_height_raw("19_11", client, out, jar)
        self.assertIn("vertex height grid", str(caught.exception))

    def test_shell_extract_has_no_height_raw(self) -> None:
        client = Path(CLIENT)
        repo = Path(__file__).resolve().parents[2]
        jar = repo / "tools/interlude/L2TerrainExtractor/build/libs/l2terrain-1.0.0-all.jar"
        if not jar.is_file() or not (client / "maps/19_11.unr").is_file():
            self.skipTest("need client 19_11.unr and L2TerrainExtractor jar")
        out = Path(__file__).resolve().parents[2] / ".work/test-shell-extract-19_11"
        if out.is_dir():
            import shutil

            shutil.rmtree(out)
        off.ensure_shell_tile_extract_dir("19_11", client, out, jar)
        self.assertFalse((out / "19_11" / "19_11_heightmap.raw").is_file())
        self.assertFalse(off.height_raw_available("19_11", out))


if __name__ == "__main__":
    unittest.main()