#!/usr/bin/env python3
from __future__ import annotations

import importlib.util
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
GUARD = ROOT / "scripts" / "check-streamingassets-runtime-paths.py"


def load_guard():
    spec = importlib.util.spec_from_file_location(
        "check_streamingassets_runtime_paths",
        GUARD,
    )
    mod = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    spec.loader.exec_module(mod)
    return mod


class StreamingAssetsRuntimePathGuardTests(unittest.TestCase):
    def test_detects_case_mismatch(self) -> None:
        guard = load_guard()
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            streaming = root / "l2-unity" / "Assets" / "StreamingAssets" / "Data" / "Meta"
            streaming.mkdir(parents=True)
            (streaming / "logongrp.txt").write_text("x", encoding="utf-8")
            scripts = root / "l2-unity" / "Assets" / "Scripts"
            scripts.mkdir(parents=True)
            cs = scripts / "Sample.cs"
            cs.write_text(
                'Path.Combine(Application.streamingAssetsPath, "Data/Meta/Logongrp.txt");\n',
                encoding="utf-8",
            )
            old_streaming = guard.STREAMING
            old_scripts = guard.SCRIPTS
            try:
                guard.STREAMING = root / "l2-unity" / "Assets" / "StreamingAssets"
                guard.SCRIPTS = scripts
                hits = guard.scan_file(cs, {}, *guard.build_disk_index())
            finally:
                guard.STREAMING = old_streaming
                guard.SCRIPTS = old_scripts
            self.assertEqual(1, len(hits))
            self.assertIn("case mismatch", hits[0])

    def test_accepts_exact_case(self) -> None:
        guard = load_guard()
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            streaming = root / "l2-unity" / "Assets" / "StreamingAssets" / "Data" / "Meta"
            streaming.mkdir(parents=True)
            (streaming / "logongrp.txt").write_text("x", encoding="utf-8")
            scripts = root / "l2-unity" / "Assets" / "Scripts"
            scripts.mkdir(parents=True)
            cs = scripts / "Sample.cs"
            cs.write_text(
                'Path.Combine(Application.streamingAssetsPath, "Data/Meta/logongrp.txt");\n',
                encoding="utf-8",
            )
            old_streaming = guard.STREAMING
            old_scripts = guard.SCRIPTS
            try:
                guard.STREAMING = root / "l2-unity" / "Assets" / "StreamingAssets"
                guard.SCRIPTS = scripts
                hits = guard.scan_file(cs, {}, *guard.build_disk_index())
            finally:
                guard.STREAMING = old_streaming
                guard.SCRIPTS = old_scripts
            self.assertEqual([], hits)


if __name__ == "__main__":
    unittest.main()