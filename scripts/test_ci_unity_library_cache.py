#!/usr/bin/env python3
"""Structural guard for the Unity Library cache in .github/workflows/unity-compile.yml (#2288).

The Library is Unity's import cache. When its key does not change with the assets, every run restores
the same snapshot, `actions/cache` refuses to save ("Cache hit occurred on the primary key …", the
snapshot rots), and each PR pays a ~17 400-file reimport (~19 min). That failure is silent: the log
still says "cache hit", the job still passes, only the clock hurts. This test pins the properties
that must hold so the rot cannot come back unnoticed.

It parses the workflow as text on purpose: the guard must run on a plain runner with no YAML/action
toolchain, and it only asserts a handful of stable step/input shapes.
"""
from __future__ import annotations

import re
import sys
import unittest
from pathlib import Path

WORKFLOW = Path(__file__).resolve().parent.parent / ".github" / "workflows" / "unity-compile.yml"


def workflow_text() -> str:
    return WORKFLOW.read_text(encoding="utf-8")


class LibraryCacheKeyTest(unittest.TestCase):
    """The key must be content-addressed, or the cache can never be refreshed."""

    def setUp(self) -> None:
        self.text = workflow_text()

    def test_key_has_a_project_content_component(self) -> None:
        """A key that only hashes manifest/version/asmdef never changes when assets do."""
        self.assertIn("git rev-parse \"HEAD:l2-unity\"", self.text,
                      "the Library key must include a content hash of the Unity project tree "
                      "(git tree hash); without it the key is identical across asset-only changes "
                      "and the cache can never be renewed (#2288)")

    def test_key_changes_when_any_tracked_project_file_changes(self) -> None:
        """The content component must be the tree hash, not a hand-picked file list."""
        key = self._save_key()
        self.assertIn("steps.cachekey.outputs.tree", key,
                      f"the saved Library key must contain the tree hash component: {key!r}")

    def test_key_cannot_be_restored_across_engine_or_package_changes(self) -> None:
        """A Library from another engine/package set must never be served as a hit — the prefix must
        stay the engine+manifest expression, not something the tree hash alone would let us cross."""
        key = self._save_key()
        self.assertIn("hashFiles('l2-unity/Packages/manifest.json'", key,
                      f"the Library key must be namespaced by the package manifest/engine version: {key!r}")

    def test_key_prefix_is_reachable_by_the_restore_step(self) -> None:
        """Restore must be able to resolve to the saved key; a mismatched prefix means a permanent miss."""
        key = self._save_key()
        prefix = self._restore_prefix()
        self.assertIn(prefix, key,
                      f"the restore prefix {prefix!r} is not a prefix of the save key {key!r}: every run "
                      "would miss and restore nothing")

    def _save_key(self) -> str:
        m = re.search(r"name: Save Unity Library\n(?:.*\n)*?\s+key:\s*(.+)", self.text)
        self.assertIsNotNone(m, "the workflow must keep a `Save Unity Library` step with an explicit key")
        assert m is not None
        return m.group(1).strip()

    def _restore_prefix(self) -> str:
        m = re.search(r"name: Restore Unity Library\n(?:.*\n)*?\s+restore-keys:\s*\|\n((?:[ \t]+\S.*\n)+)", self.text)
        self.assertIsNotNone(m, "the workflow must keep a `Restore Unity Library` step with restore-keys")
        assert m is not None
        prefixes = [line.strip() for line in m.group(1).splitlines()
                    if line.strip() and not line.strip().startswith("- name:")]
        self.assertEqual(len(prefixes), 1, f"expected exactly one restore prefix, got {prefixes}")
        return prefixes[0]


class LibraryCacheSavePolicyTest(unittest.TestCase):
    """The save leg is what makes the content-addressed key useful at all."""

    def setUp(self) -> None:
        self.text = workflow_text()

    def test_save_only_off_pull_requests(self) -> None:
        """PRs restore; only push/nightly/dispatch publish, so one snapshot serves many PRs."""
        cond = self._save_step_condition()
        self.assertIn("github.event_name != 'pull_request'", cond,
                      "the Library save must be skipped on pull_request events (PRs restore, "
                      "trusted refs publish)")

    def test_save_waits_for_unity_to_succeed(self) -> None:
        """A broken import must never be published as the base snapshot for every later run."""
        cond = self._save_step_condition()
        self.assertIn("success()", cond,
                      "the Library save must be gated on the earlier steps succeeding")

    def test_restore_has_no_catch_all_key(self) -> None:
        """`unity-library-` alone would serve a Library from any engine/package state."""
        m = re.search(r"name: Restore Unity Library\n(?:.*\n)*?\s+restore-keys:\s*\|\n((?:\s+\S.*\n)+)", self.text)
        self.assertIsNotNone(m, "the workflow must keep a `Restore Unity Library` step with restore-keys")
        assert m is not None
        prefixes = [line.strip() for line in m.group(1).splitlines() if line.strip()]
        self.assertTrue(prefixes, "restore-keys must not be empty")
        for prefix in prefixes:
            self.assertNotEqual(prefix, "unity-library-",
                                "a bare `unity-library-` restore-key serves a Library from an unrelated "
                                "engine/package state; keep the env-namespaced prefix only")

    def _save_step_condition(self) -> str:
        m = re.search(r"name: Save Unity Library\n\s+if:\s*(.+)", self.text)
        self.assertIsNotNone(m, "the workflow must keep a `Save Unity Library` step with an `if:`")
        assert m is not None
        return m.group(1).strip()


class CachedLegsStaySeparateTest(unittest.TestCase):
    def test_every_unity_step_still_skips_on_mode_none(self) -> None:
        """mode=none must keep costing seconds: no restore/save on an unaffected platform."""
        text = workflow_text()
        for step in ("Restore Unity Library", "Save Unity Library", "Hash Unity project for Library cache"):
            m = re.search(rf"name: {re.escape(step)}\n\s+if:\s*(.+)", text)
            self.assertIsNotNone(m, f"{step} must be conditional")
            assert m is not None
            self.assertIn("mode != 'none'", m.group(1),
                          f"{step} must stay skipped when the selector reports mode=none")


if __name__ == "__main__":
    unittest.main(verbosity=2)
