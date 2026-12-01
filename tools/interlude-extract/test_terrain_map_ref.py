#!/usr/bin/env python3
"""TerrainMap is the package the level names, and a vertex grid beats a stale G16."""
from __future__ import annotations

import hashlib
import io
import json
import struct
import sys
import tempfile
from contextlib import redirect_stderr, redirect_stdout
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import terrain_map_ref as ref  # noqa: E402

REPO = Path(__file__).resolve().parents[2]
DUMPS = REPO / "l2-unity/docs/interlude-ref/world"


class ResolveTests(unittest.TestCase):
    def test_lobby_imports_utx_height_and_has_no_level_texture(self) -> None:
        doc = ref.load_doc(DUMPS / "env/Lobby.unr.json.gz")
        got = ref.one_terrain_map(doc)
        self.assertEqual(got.qualified, "Lobby_terrain_t.Height")
        self.assertEqual(got.package, "Lobby_terrain_t")
        self.assertEqual(got.group, "")
        self.assertEqual(got.name, "Height")
        self.assertEqual(got.kind, "import")
        self.assertEqual(got.index, -346)
        self.assertFalse(got.in_level)
        textures = [e for e in doc["exports"] if e.get("class") == "Texture"]
        self.assertEqual(textures, [])

    def test_15_21_refuses_its_own_utx(self) -> None:
        doc = ref.load_doc(DUMPS / "maps/15_21.unr.json.gz")
        got = ref.one_terrain_map(doc)
        self.assertEqual(got.qualified, "T_15_20.Height.15_20")
        self.assertEqual(got.index, -41)
        with self.assertRaises(SystemExit) as caught:
            ref.assert_height_package(got, "T_15_21", "15_21_heightmap.raw")
        self.assertIn("T_15_20", str(caught.exception))
        self.assertIn("T_15_21", str(caught.exception))
        ref.assert_height_package(got, "T_15_20", "the referenced package")

    def test_object_name_is_not_the_tile_id_when_the_dump_says_so(self) -> None:
        a = ref.one_terrain_map(ref.load_doc(DUMPS / "maps/21_25.unr.json.gz"))
        self.assertEqual(a.qualified, "T_21_25.Height.21_17")
        self.assertEqual(a.name, "21_17")
        b = ref.one_terrain_map(ref.load_doc(DUMPS / "maps/21_16.unr.json.gz"))
        self.assertEqual(b.qualified, "T_21_16.21_16")
        self.assertEqual(b.group, "")


class VertexGridTests(unittest.TestCase):
    def test_finds_a_grid_past_a_header_and_recovers_samples(self) -> None:
        n = 4
        scale = 64.0
        loc_z = 160.0
        scale_z = 128.0
        ox, oy = -256.0, 1024.0
        samples = [30000 + x + 10 * y for y in range(n) for x in range(n)]
        body = bytearray(b"\xab" * 10)
        for y in range(n):
            for x in range(n):
                sample = samples[y * n + x]
                z = loc_z + (sample - 32768) * (scale_z / 256.0)
                body += struct.pack("<fff", ox + x * scale, oy + y * scale, z)
        found = ref.find_vertex_grid(bytes(body), scale, scale, n)
        self.assertIsNotNone(found)
        align, start, sign = found
        self.assertEqual(sign, 1)
        got = ref.grid_samples(bytes(body), align, start, n, sign, loc_z, scale_z, True)
        self.assertEqual(got, samples)
        origin = ref.grid_origin(bytes(body), align, start, n, sign)
        self.assertEqual(origin, (ox, oy))

    def test_bmp_roundtrip_keeps_top_origin_samples(self) -> None:
        samples = [1000 + i for i in range(16)]
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "Height.Height.bmp"
            ref.write_bmp(path, 4, samples)
            n, got = ref.read_bmp_samples(path)
        self.assertEqual(n, 4)
        self.assertEqual(got, samples)


class VerifyTests(unittest.TestCase):
    """verify / check-manifest: a committed BMP that is not the referenced G16 is a named error."""

    def _owner(self, tmp: Path, g16: list[int], n: int) -> Path:
        (tmp / "g16.raw").write_bytes(struct.pack("<" + "H" * len(g16), *g16))
        (tmp / "terrain-info.bin").write_bytes(b"\x00" * 64)
        owner = {
            "map": "Lobby.unr", "reference": "Lobby_terrain_t.Height", "package": "Lobby_terrain_t", "group": "",
            "name": "Height", "kind": "import", "index": -346, "utx": "/client/textures/Lobby_terrain_t.utx",
            "utx_export_index": 51, "width": n, "height": n, "location": [0.0, 0.0, 0.0], "scale": [64.0, 64.0, 128.0],
            "g16": "g16.raw", "terrain_info": "terrain-info.bin", "g16_sha256": "x",
        }
        path = tmp / "owner.json"
        path.write_text(json.dumps(owner))
        return path

    def test_mismatch_names_package_texture_and_texel(self) -> None:
        n = 4
        g16 = [30000 + i for i in range(n * n)]
        bad = list(g16)
        bad[1 * n + 2] = 40000
        with tempfile.TemporaryDirectory() as t:
            tmp = Path(t)
            owner = self._owner(tmp, g16, n)
            bmp = tmp / "Height.Height.bmp"
            ref.write_bmp(bmp, n, bad)
            err = io.StringIO()
            with redirect_stderr(err), redirect_stdout(io.StringIO()):
                rc = ref.verify_owner(owner, bmp)
            self.assertEqual(rc, 1)
            msg = err.getvalue()
            self.assertIn("Lobby_terrain_t.Height", msg)
            self.assertIn("Lobby_terrain_t.utx export 51", msg)
            self.assertIn("1/16 texels", msg)
            self.assertIn("texel (2,1) bmp 40000 source 30006", msg)
            ref.write_bmp(bmp, n, g16)
            with redirect_stdout(io.StringIO()):
                self.assertEqual(ref.verify_owner(owner, bmp), 0)

    def test_manifest_round_trip_catches_a_changed_bmp(self) -> None:
        n = 4
        g16 = [20000 + 3 * i for i in range(n * n)]
        with tempfile.TemporaryDirectory() as t:
            root = Path(t)
            tex = root / "l2-unity/Assets/Resources/Data/Textures/lobby_terrain_t"
            tex.mkdir(parents=True)
            bmp = tex / "Height.Height.bmp"
            ref.write_bmp(bmp, n, g16)
            owner = self._owner(root, g16, n)
            manifest = root / "height-sources.tsv"
            with redirect_stdout(io.StringIO()):
                self.assertEqual(ref.verify_owner(owner, bmp, manifest, root), 0)
                self.assertEqual(ref.check_manifest(manifest, root), 0)
            row = ref.read_manifest(manifest)["l2-unity/Assets/Resources/Data/Textures/lobby_terrain_t/Height.Height.bmp"]
            self.assertEqual(row["source_samples_sha256"], hashlib.sha256((root / "g16.raw").read_bytes()).hexdigest())
            changed = list(g16)
            changed[0] += 1
            ref.write_bmp(bmp, n, changed)
            err = io.StringIO()
            with redirect_stderr(err), redirect_stdout(io.StringIO()):
                self.assertEqual(ref.check_manifest(manifest, root), 1)
            self.assertIn("Lobby_terrain_t.Height", err.getvalue())

    def test_committed_height_bmps_match_the_manifest(self) -> None:
        with redirect_stdout(io.StringIO()):
            self.assertEqual(ref.check_manifest(ref.DEFAULT_MANIFEST, ref.REPO_ROOT), 0)


if __name__ == "__main__":
    unittest.main()
