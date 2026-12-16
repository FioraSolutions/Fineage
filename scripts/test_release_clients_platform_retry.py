#!/usr/bin/env python3
"""Structural guard for platform runner retries in release-clients.yml (#2369).

When a reusable-workflow primary job ends cancelled or failed, a runner-retry job that
still lists that job in `needs` is skipped before its `if` runs. The workflow must record
the primary result in `after-build-*` and gate the retry on that outcome job only.
"""
from __future__ import annotations

import re
import sys
import unittest
from pathlib import Path

WORKFLOW = Path(__file__).resolve().parent.parent / ".github" / "workflows" / "release-clients.yml"


def workflow_text() -> str:
    return WORKFLOW.read_text(encoding="utf-8")


def job_block(text: str, job_id: str) -> str:
    m = re.search(
        rf"^  {re.escape(job_id)}:\n((?:    .*\n|\s*\n)*)",
        text,
        re.MULTILINE,
    )
    assert m is not None, f"release-clients.yml has no job id {job_id!r}"
    return m.group(0)


def needs_of(block: str) -> list[str]:
    m = re.search(r"^\s+needs:\s*(.+)$", block, re.MULTILINE)
    if m is None:
        return []
    raw = m.group(1).strip()
    if raw.startswith("["):
        inner = raw.strip("[]")
        return [part.strip() for part in inner.split(",") if part.strip()]
    return [raw]


class PlatformRetryGraphTest(unittest.TestCase):
    def setUp(self) -> None:
        self.text = workflow_text()

    def test_macos_retry_does_not_need_cancelled_primary(self) -> None:
        retry = job_block(self.text, "build-macos-retry")
        needs = needs_of(retry)
        self.assertNotIn(
            "build-macos",
            needs,
            "build-macos-retry must not need build-macos directly (#2369 cascade skip)",
        )
        self.assertIn("after-build-macos", needs)

    def test_windows_retry_does_not_need_cancelled_primary(self) -> None:
        retry = job_block(self.text, "build-windows-retry")
        needs = needs_of(retry)
        self.assertNotIn(
            "build-windows",
            needs,
            "build-windows-retry must not need build-windows directly",
        )
        self.assertIn("after-build-windows", needs)

    def test_after_build_macos_reads_primary_result(self) -> None:
        after = job_block(self.text, "after-build-macos")
        self.assertIn("needs.build-macos.result", after)
        self.assertIn("failure|cancelled", after)
        self.assertRegex(after, r"if:\s*\$\{\{\s*always\(\)")
        self.assertNotIn("cancelled()", after, "a cancelled primary makes cancelled() true here and skips the outcome job")

    def test_after_build_windows_reads_primary_result(self) -> None:
        after = job_block(self.text, "after-build-windows")
        self.assertIn("needs.build-windows.result", after)
        self.assertIn("failure|cancelled", after)
        self.assertRegex(after, r"if:\s*\$\{\{\s*always\(\)")
        self.assertNotIn("cancelled()", after, "a cancelled primary makes cancelled() true here and skips the outcome job")


def main() -> int:
    suite = unittest.defaultTestLoader.loadTestsFromTestCase(PlatformRetryGraphTest)
    result = unittest.TextTestRunner(verbosity=2).run(suite)
    return 0 if result.wasSuccessful() else 1


if __name__ == "__main__":
    sys.exit(main())
