#!/usr/bin/env python3
"""Structural guard for platform runner retries in release-clients.yml (#2369).

When a reusable-workflow primary job ends cancelled, failed, or abandoned (runner never
acquired), a runner-retry job that still lists that job in `needs` is skipped before its
`if` runs. The workflow must record the primary result in `after-build-*` and gate the
retry on that outcome job only.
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


def job_if_expression(block: str) -> str:
    m = re.search(r"^\s+if:\s*(\$\{\{.*?\}\})", block, re.MULTILINE | re.DOTALL)
    assert m is not None, "job block has no if: expression"
    return m.group(1)


class PlatformRetryGraphTest(unittest.TestCase):
    def setUp(self) -> None:
        self.text = workflow_text()

    def test_cancelled_status_function_only_on_if_lines(self) -> None:
        if_line = re.compile(r"^\s*if:\s*")
        for lineno, line in enumerate(self.text.splitlines(), start=1):
            if "cancelled()" not in line:
                continue
            self.assertRegex(
                line,
                if_line,
                f"release-clients.yml:{lineno}: cancelled() must appear only on if: lines, got: {line!r}",
            )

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
        self.assertIn("success|skipped", after)
        self.assertRegex(
            after,
            r"success\|skipped\)\s+echo run_retry=false",
            "only success/skipped must skip runner retry (failure/cancelled/abandoned retry)",
        )
        self.assertRegex(after, r"\*\)\s+echo run_retry=true")
        job_if = job_if_expression(after)
        self.assertIn("always()", job_if)
        self.assertNotIn(
            "cancelled()",
            job_if,
            "outcome job if must stay always(); workflow cancel check belongs in a step if",
        )
        self.assertIn("id: cancel_state", after)
        self.assertIsNotNone(
            re.search(r"^\s+if:\s*cancelled\(\)\s*$", after, re.MULTILINE),
            "after-build job must mark workflow cancel via step if: cancelled()",
        )
        self.assertIn("if: always()", after)
        self.assertIn("primary_result: ${{ steps.outcome.outputs.primary_result }}", after)
        self.assertIn("workflow_cancelled: ${{ steps.outcome.outputs.workflow_cancelled }}", after)
        self.assertIn(
            "WORKFLOW_CANCELLED: ${{ steps.cancel_state.outputs.cancelled == 'true' }}",
            after,
        )

    def test_after_build_windows_reads_primary_result(self) -> None:
        after = job_block(self.text, "after-build-windows")
        self.assertIn("needs.build-windows.result", after)
        self.assertIn("success|skipped", after)
        self.assertRegex(
            after,
            r"success\|skipped\)\s+echo run_retry=false",
            "only success/skipped must skip runner retry (failure/cancelled/abandoned retry)",
        )
        self.assertRegex(after, r"\*\)\s+echo run_retry=true")
        job_if = job_if_expression(after)
        self.assertIn("always()", job_if)
        self.assertNotIn(
            "cancelled()",
            job_if,
            "outcome job if must stay always(); workflow cancel check belongs in a step if",
        )
        self.assertIn("id: cancel_state", after)
        self.assertIsNotNone(
            re.search(r"^\s+if:\s*cancelled\(\)\s*$", after, re.MULTILINE),
            "after-build job must mark workflow cancel via step if: cancelled()",
        )
        self.assertIn("if: always()", after)
        self.assertIn("primary_result: ${{ steps.outcome.outputs.primary_result }}", after)
        self.assertIn("workflow_cancelled: ${{ steps.outcome.outputs.workflow_cancelled }}", after)
        self.assertIn(
            "WORKFLOW_CANCELLED: ${{ steps.cancel_state.outputs.cancelled == 'true' }}",
            after,
        )

    def test_macos_retry_skips_when_workflow_cancelled(self) -> None:
        retry = job_block(self.text, "build-macos-retry")
        if_expr = job_if_expression(retry)
        self.assertIn("!cancelled()", if_expr)
        self.assertNotIn("always()", if_expr)

    def test_windows_retry_skips_when_workflow_cancelled(self) -> None:
        retry = job_block(self.text, "build-windows-retry")
        if_expr = job_if_expression(retry)
        self.assertIn("!cancelled()", if_expr)
        self.assertNotIn("always()", if_expr)


def main() -> int:
    suite = unittest.defaultTestLoader.loadTestsFromTestCase(PlatformRetryGraphTest)
    result = unittest.TextTestRunner(verbosity=2).run(suite)
    return 0 if result.wasSuccessful() else 1


if __name__ == "__main__":
    sys.exit(main())