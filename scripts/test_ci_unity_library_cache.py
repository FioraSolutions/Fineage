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

# The one literal that identifies the Library key namespace. Everything that builds, restores or saves
# a Library key must go through the `cachekey` step outputs, never repeat this expression.
MANIFEST_EXPR = "hashFiles('l2-unity/Packages/manifest.json'"
CACHEKEY_REF = "steps.cachekey.outputs.key"
PREFIX_REF = "steps.cachekey.outputs.prefix"


def workflow_text() -> str:
    return WORKFLOW.read_text(encoding="utf-8")


def step_body(text: str, name: str) -> str:
    """The YAML block of one step, from its `- name:` line to the next `- name:`/`- uses:`."""
    m = re.search(
        rf"^([ \t]+)- name: {re.escape(name)}\n((?:\1[ \t]+.*\n|\s*\n)*)",
        text,
        re.MULTILINE,
    )
    assert m is not None, f"workflow has no step named {name!r}"
    return m.group(0)


def input_of(body: str, key: str) -> str:
    """Value of a `key:`/`if:` line inside a step body."""
    m = re.search(rf"^\s+{re.escape(key)}:\s*(.+)$", body, re.MULTILINE)
    assert m is not None, f"step has no {key!r} input:\n{body}"
    return m.group(1).strip()


class SingleKeySourceTest(unittest.TestCase):
    """One computed key, three consumers — the drift between copies causes a permanent silent miss."""

    def setUp(self) -> None:
        self.text = workflow_text()
        self.cachekey = step_body(self.text, "Hash Unity project for Library cache")
        self.restore = step_body(self.text, "Restore Unity Library")
        self.save = step_body(self.text, "Save Unity Library")

    def test_key_expression_appears_exactly_once_in_unity_steps(self) -> None:
        unity_only = self.text.split("prune-unity-library-cache:")[0]
        self.assertEqual(
            unity_only.count(MANIFEST_EXPR),
            1,
            f"restore/save must share one Library key expression ({MANIFEST_EXPR!r}); "
            f"found {unity_only.count(MANIFEST_EXPR)} before prune job",
        )

    def test_the_single_expression_lives_in_the_cachekey_step(self) -> None:
        self.assertIn(MANIFEST_EXPR, self.cachekey,
                      "the key expression must be computed in the `Hash Unity project for Library cache` "
                      "step and published as outputs")

    def test_cachekey_publishes_key_and_prefix_outputs(self) -> None:
        self.assertIn("echo \"key=", self.cachekey, "cachekey must publish a `key` output")
        self.assertIn("echo \"prefix=", self.cachekey, "cachekey must publish a `prefix` output")

    def test_restore_key_is_the_cachekey_output(self) -> None:
        self.assertEqual(input_of(self.restore, "key"), "${{ " + CACHEKEY_REF + " }}",
                         "Restore Unity Library must take its key from steps.cachekey.outputs.key")

    def test_save_key_is_the_cachekey_output(self) -> None:
        self.assertEqual(input_of(self.save, "key"), "${{ " + CACHEKEY_REF + " }}",
                         "Save Unity Library must take its key from steps.cachekey.outputs.key")

    def test_restore_and_save_use_the_same_key(self) -> None:
        self.assertEqual(input_of(self.restore, "key"), input_of(self.save, "key"),
                         "restore.key and save.key must be the identical expression, otherwise every "
                         "run restores something it will never save")

    def test_restore_keys_is_the_cachekey_prefix_output(self) -> None:
        m = re.search(r"^\s+restore-keys:\s*\|\n((?:[ \t]+\S.*\n)+)", self.restore, re.MULTILINE)
        self.assertIsNotNone(m, "Restore Unity Library must keep a restore-keys list")
        assert m is not None
        entries = [line.strip() for line in m.group(1).splitlines() if line.strip()]
        self.assertEqual(entries, ["${{ " + PREFIX_REF + " }}"],
                         f"restore-keys must be exactly the cachekey prefix output, got {entries}")


class LibraryCacheKeyTest(unittest.TestCase):
    """The key must be content-addressed, or the cache can never be refreshed."""

    def setUp(self) -> None:
        self.text = workflow_text()
        self.cachekey = step_body(self.text, "Hash Unity project for Library cache")

    def test_key_has_a_project_content_component(self) -> None:
        """A key that only hashes manifest/version/asmdef never changes when assets do."""
        self.assertIn("git rev-parse \"HEAD:l2-unity\"", self.text,
                      "the Library key must include a content hash of the Unity project tree "
                      "(git tree hash); without it the key is identical across asset-only changes "
                      "and the cache can never be renewed (#2288)")

    def test_key_appends_the_tree_hash_to_the_prefix(self) -> None:
        """The published key must be prefix + tree, or it stops changing with the assets."""
        m = re.search(r'^.*echo "key=([^"]*)".*$', self.cachekey, re.MULTILINE)
        self.assertIsNotNone(m, "cachekey must publish the key")
        assert m is not None
        self.assertIn("${tree}", m.group(1),
                      f"the published key must append the git tree hash: {m.group(1)!r}")

    def test_key_cannot_be_restored_across_engine_or_package_changes(self) -> None:
        """A Library from another engine/package set must never be served as a hit."""
        self.assertIn("LIBRARY_KEY_PREFIX", self.cachekey,
                      "the key prefix must be the engine + package manifest namespace")


class LibraryCachePruneTest(unittest.TestCase):
    def setUp(self) -> None:
        self.text = workflow_text()
        self.prune = step_body(self.text, "Prune old Library caches")

    def test_unity_job_does_not_have_actions_write(self) -> None:
        unity_block = re.search(
            r"^  unity:\n((?:    .*\n|\s*\n)*)",
            self.text,
            re.MULTILINE,
        )
        self.assertIsNotNone(unity_block)
        assert unity_block is not None
        self.assertNotIn("actions: write", unity_block.group(0))

    def test_prune_job_runs_only_off_pull_requests(self) -> None:
        job = re.search(
            r"^  prune-unity-library-cache:\n((?:    .*\n|\s*\n)*)",
            self.text,
            re.MULTILINE,
        )
        self.assertIsNotNone(job)
        assert job is not None
        m_if = re.search(r"^\s+if:\s*(.+)$", job.group(0), re.MULTILINE)
        self.assertIsNotNone(m_if)
        assert m_if is not None
        self.assertIn("github.event_name != 'pull_request'", m_if.group(1))

    def test_prune_step_continues_on_error(self) -> None:
        self.assertIn("continue-on-error: true", self.prune)

    def test_prune_deletes_older_entries_for_prefix_and_ref(self) -> None:
        self.assertIn("gh cache list", self.prune)
        self.assertIn('--key "$PREFIX"', self.prune)
        self.assertIn('--ref "$GITHUB_REF"', self.prune)
        self.assertIn("gh cache delete", self.prune)
        self.assertIn("'.[1:][].id'", self.prune)
        self.assertNotIn("|| true", self.prune)


class LibraryCacheSavePolicyTest(unittest.TestCase):
    """The save leg is what makes the content-addressed key useful at all."""

    def setUp(self) -> None:
        self.save = step_body(workflow_text(), "Save Unity Library")

    def test_save_only_off_pull_requests(self) -> None:
        """PRs restore; only push/nightly/dispatch publish, so one snapshot serves many PRs."""
        self.assertIn("github.event_name != 'pull_request'", input_of(self.save, "if"),
                      "the Library save must be skipped on pull_request events (PRs restore, "
                      "trusted refs publish)")

    def test_save_waits_for_unity_to_succeed(self) -> None:
        """A broken import must never be published as the base snapshot for every later run."""
        self.assertIn("success()", input_of(self.save, "if"),
                      "the Library save must be gated on the earlier steps succeeding")


class CachedLegsStaySeparateTest(unittest.TestCase):
    def test_every_unity_step_still_skips_on_mode_none(self) -> None:
        """mode=none must keep costing seconds: no restore/save on an unaffected platform."""
        text = workflow_text()
        for step in ("Restore Unity Library", "Save Unity Library", "Hash Unity project for Library cache"):
            self.assertIn("mode != 'none'", input_of(step_body(text, step), "if"),
                          f"{step} must stay skipped when the selector reports mode=none")


if __name__ == "__main__":
    unittest.main(verbosity=2)
