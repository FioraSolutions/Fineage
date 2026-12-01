#!/usr/bin/env python3
"""Golden checks on the committed Lobby dumps after repair_dump_arrays.py, plus reader unit tests."""
from __future__ import annotations

import gzip
import hashlib
import json
import struct
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import repair_dump_arrays as rda  # noqa: E402
import ue2_props  # noqa: E402

REPO = Path(__file__).resolve().parents[2]
ENV = REPO / "l2-unity/docs/interlude-ref/world/env"
# sha256 of json.dumps([(export_index, object_array)...], sort_keys=True) for every Emitter.Emitters
# in the Cruma dump before repair (origin/dev bd1a13bbab). Repair must not touch them.
EMITTERS_SHA = "ba168218a2174bb7b0f38cc1f9074e5cc299e634f5ffd41838a9a8d8382d8944"


def load(name: str) -> dict:
    p = ENV / name
    raw = gzip.decompress(p.read_bytes()) if name.endswith(".gz") else p.read_bytes()
    return json.loads(raw)


def prop(export: dict, name: str) -> dict:
    hits = [p for p in export["properties"] if p["name"] == name]
    if len(hits) != 1:
        raise AssertionError(f"{export['name']}.{name}: {len(hits)} properties")
    return hits[0]


class LobbyDumpGolden(unittest.TestCase):
    def check(self, doc: dict) -> None:
        by_name = {e["name"]: e for e in doc["exports"]}
        sm = by_name["SceneManager0"]
        self.assertEqual(prop(sm, "Tag")["value"], "Logon_Warp")
        actions = prop(sm, "Actions")
        self.assertEqual(actions["array_size"], 1)
        self.assertEqual(actions["object_array"], [{"index": 1046, "ref": "export:Lobby:1045:ActionWarp:ActionWarp0"}])
        warp = doc["exports"][1045]
        self.assertEqual(warp["name"], "ActionWarp0")
        ip = prop(warp, "IntPoint")
        self.assertEqual(ip["ref"], "export:Lobby:137:InterpolationPoint:InterpolationPoint5")
        self.assertEqual(doc["exports"][ip["index"] - 1]["name"], "InterpolationPoint5")

        em = [(e["export_index"], p["object_array"]) for e in doc["exports"] for p in e["properties"] if p["name"] == "Emitters"]
        self.assertEqual(len(em), 33)
        self.assertEqual(hashlib.sha256(json.dumps(em, sort_keys=True).encode()).hexdigest(), EMITTERS_SHA)
        for e in doc["exports"]:
            for p in e["properties"]:
                if p["name"] == "Emitters":
                    self.assertNotIn("array_decoder", p)

        # No silent drops: every non-empty array carries elements or says it is undecoded.
        for e in doc["exports"]:
            for p in e["properties"]:
                if p.get("type") != "Array" or not p.get("array_size"):
                    continue
                has = bool(p.get("object_array") or p.get("int_array")) or p.get("array_elements") == "undecoded"
                self.assertTrue(has, f"{e['name']}.{p['name']} array_size {p['array_size']} has no elements")
                if p.get("array_elements") == "undecoded":
                    self.assertTrue(p.get("array_inner_type"))

        # All 94 scene managers resolve to MatAction exports with an InterpolationPoint.
        sms = [e for e in doc["exports"] if e["class"] == "SceneManager"]
        self.assertEqual(len(sms), 94)
        for s in sms:
            for ref in prop(s, "Actions")["object_array"]:
                act = doc["exports"][ref["index"] - 1]
                self.assertIn(act["class"], ("ActionWarp", "ActionMoveCamera"))
                ipr = prop(act, "IntPoint")
                self.assertEqual(doc["exports"][ipr["index"] - 1]["class"], "InterpolationPoint")

    def test_unr_json_gz(self) -> None:
        self.check(load("Lobby.unr.json.gz"))

    def test_lobby_json(self) -> None:
        self.check(load("Lobby.json"))


class ReaderUnit(unittest.TestCase):
    class _Pkg:
        version = 123

        def ref(self, r):  # range check stand-in
            return r

    def test_logon_warp_payload_bytes(self) -> None:
        # Lobby.unr SceneManager0 Actions payload: count 1, compact ref 0x56 0x10 = 22 | 16<<6 = 1046.
        self.assertEqual(ue2_props.decode_object_array(self._Pkg(), bytes.fromhex("015610")), [1046])

    def test_leftover_bytes_are_an_error(self) -> None:
        with self.assertRaises(ue2_props.PackageError):
            ue2_props.decode_object_array(self._Pkg(), bytes.fromhex("01561000"))

    def test_json_layout_roundtrip_keeps_dumper_float_text(self) -> None:
        body = '{"a": 0.500000000,"b": [1,-2.0,{"c": true,"d": null}],"e": "x\\u00e9"}'
        self.assertEqual(rda.dump_json(rda.load_json_text(body)), '{"a": 0.500000000,"b": [1,-2.0,{"c": true,"d": null}],"e": "xé"}')

    def test_array_declaration_walks_extends(self) -> None:
        _, parent, arrays = rda.load_script_types(rda.SCRIPTS)
        self.assertEqual(rda.inner_type("SceneManager", "Actions", parent, arrays), "MatAction")
        self.assertEqual(rda.inner_type("StaticMeshActor", "Touching", parent, arrays), "Actor")
        self.assertEqual(rda.inner_type("SpriteEmitter", "ColorScale", parent, arrays), "ParticleColorScale")


if __name__ == "__main__":
    unittest.main()
