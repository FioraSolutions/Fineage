#!/usr/bin/env python3
"""Structural guard for Unity Library cache restore in release-client-platform.yml."""
from __future__ import annotations

import re
import sys
import unittest
from pathlib import Path

WORKFLOW = Path(__file__).resolve().parent.parent / ".github" / "workflows" / "release-client-platform.yml"
MANIFEST_EXPR = "hashFiles('l2-unity/Packages/manifest.json'"
CACHEKEY_REF = "steps.cachekey.outputs.key"
PREFIX_REF = "steps.cachekey.outputs.prefix"


def workflow_text() -> str:
    return WORKFLOW.read_text(encoding="utf-8")


def step_body(text: str, name: str) -> str:
    m = re.search(
        rf"^([ \t]+)- name: {re.escape(name)}\n((?:\1[ \t]+.*\n|\s*\n)*)",
        text,
        re.MULTILINE,
    )
    assert m is not None, f"workflow has no step named {name!r}"
    return m.group(0)


def input_of(body: str, key: str) -> str:
    m = re.search(rf"^\s+{re.escape(key)}:\s*(.+)$", body, re.MULTILINE)
    assert m is not None, f"step has no {key!r} input:\n{body}"
    return m.group(1).strip()


class ReleaseClientPlatformLibraryCacheTest(unittest.TestCase):
    def setUp(self) -> None:
        self.text = workflow_text()
        self.cachekey = step_body(self.text, "Hash Unity project for Library cache")
        self.restore = step_body(self.text, "Restore Unity Library")
        self.report = step_body(self.text, "Report Library cache")

    def test_manifest_expression_defined_once(self) -> None:
        self.assertEqual(self.text.count(MANIFEST_EXPR), 1)

    def test_cache_uses_tree_hash_not_asmdef(self) -> None:
        self.assertIn('git rev-parse "HEAD:l2-unity"', self.cachekey)
        self.assertNotIn("asmdef", self.text.lower())

    def test_restore_key_matches_unity_compile(self) -> None:
        self.assertEqual(input_of(self.restore, "key"), "${{ " + CACHEKEY_REF + " }}")

    def test_restore_prefix_fallback(self) -> None:
        m = re.search(r"^\s+restore-keys:\s*\|\n((?:[ \t]+\S.*\n)+)", self.restore, re.MULTILINE)
        self.assertIsNotNone(m)
        assert m is not None
        entries = [line.strip() for line in m.group(1).splitlines() if line.strip()]
        self.assertEqual(entries, ["${{ " + PREFIX_REF + " }}"])

    def test_report_warns_only_on_empty_matched_key(self) -> None:
        m = re.search(r"^[ \t]+if:\s*(.+)$", self.report, re.MULTILINE)
        self.assertIsNotNone(m)
        assert m is not None
        self.assertEqual(m.group(1).strip(), "steps.library.outputs.cache-matched-key == ''")


RELEASE_CLIENTS = WORKFLOW.parent / "release-clients.yml"


class ReleaseClientsMacRunnerTest(unittest.TestCase):
    def setUp(self) -> None:
        self.text = RELEASE_CLIENTS.read_text(encoding="utf-8")

    def test_macos_jobs_use_ubuntu(self) -> None:
        for job_id in ("build-macos", "build-macos-retry"):
            m = re.search(rf"^  {job_id}:\n((?:    .*\n|\s*\n)*)", self.text, re.MULTILINE)
            self.assertIsNotNone(m, job_id)
            assert m is not None
            block = m.group(0)
            self.assertIn("runner: ubuntu-latest", block, block)
            self.assertIn("freeDiskSpace: true", block, block)
            self.assertNotIn("macos-latest", block)
            self.assertNotIn("macos-26-intel", block)


if __name__ == "__main__":
    unittest.main(verbosity=2)