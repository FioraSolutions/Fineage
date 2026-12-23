#!/usr/bin/env python3
from __future__ import annotations

import importlib.util
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
GUARD = ROOT / "scripts" / "check-runtime-repo-paths.py"


def load_guard():
    spec = importlib.util.spec_from_file_location("check_runtime_repo_paths", GUARD)
    mod = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    spec.loader.exec_module(mod)
    return mod


class RuntimeRepoPathGuardTests(unittest.TestCase):
    def test_detects_docs_under_data_path(self):
        guard = load_guard()
        with tempfile.TemporaryDirectory() as tmp:
            bad = Path(tmp) / "Bad.cs"
            bad.write_text(
                'string p = Path.Combine(Application.dataPath, "../docs/interlude-ref/x.tsv");\n',
                encoding="utf-8",
            )
            hits = guard.scan_file(bad)
            self.assertTrue(hits)

    def test_ignores_comment_only(self):
        guard = load_guard()
        with tempfile.TemporaryDirectory() as tmp:
            ok = Path(tmp) / "Ok.cs"
            ok.write_text('// Path.Combine(Application.dataPath, "../docs/foo");\n', encoding="utf-8")
            self.assertEqual(guard.scan_file(ok), [])

    def test_live_tree_clean(self):
        guard = load_guard()
        self.assertEqual(guard.run_check(), 0)


if __name__ == "__main__":
    unittest.main()