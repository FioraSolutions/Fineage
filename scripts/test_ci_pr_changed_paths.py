#!/usr/bin/env python3
"""Unit tests for scripts/ci_pr_changed_paths.py (git fallback; API helpers are mocked)."""
from __future__ import annotations

import importlib.util
import json
import subprocess
import tempfile
import unittest
from pathlib import Path
from unittest import mock

spec = importlib.util.spec_from_file_location(
    "prpaths", Path(__file__).with_name("ci_pr_changed_paths.py")
)
prpaths = importlib.util.module_from_spec(spec)
spec.loader.exec_module(prpaths)


class GitChangedPaths(unittest.TestCase):
    def _init_repo(self, tmp: Path) -> tuple[str, str]:
        subprocess.run(["git", "init", "-q"], cwd=tmp, check=True)
        subprocess.run(["git", "config", "user.email", "ci@test"], cwd=tmp, check=True)
        subprocess.run(["git", "config", "user.name", "CI"], cwd=tmp, check=True)
        (tmp / "readme.md").write_text("base\n", encoding="utf-8")
        subprocess.run(["git", "add", "readme.md"], cwd=tmp, check=True)
        subprocess.run(["git", "commit", "-q", "-m", "base"], cwd=tmp, check=True)
        base = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=tmp, text=True).strip()
        (tmp / "l2-unity" / "Assets").mkdir(parents=True)
        (tmp / "l2-unity" / "Assets" / "foo.txt").write_text("x\n", encoding="utf-8")
        subprocess.run(["git", "add", "."], cwd=tmp, check=True)
        subprocess.run(["git", "commit", "-q", "-m", "head"], cwd=tmp, check=True)
        head = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=tmp, text=True).strip()
        return base, head

    def test_git_lists_new_paths(self) -> None:
        with tempfile.TemporaryDirectory() as t:
            tmp = Path(t)
            base, head = self._init_repo(tmp)
            paths = prpaths.list_paths_via_git(tmp, base, head)
            self.assertIn("l2-unity/Assets/foo.txt", paths)

    def test_shallow_clone_without_merge_base_then_lists_paths(self) -> None:
        """CI checkouts use fetch-depth=1; base+head fetches alone must not break three-dot diff."""
        with tempfile.TemporaryDirectory() as t:
            root = Path(t)
            src = root / "full"
            src.mkdir()
            base, head = self._init_repo(src)
            shallow = root / "shallow"
            subprocess.run(
                ["git", "clone", "-q", "--depth=1", f"file://{src.resolve()}", str(shallow)],
                check=True,
            )
            subprocess.run(
                [
                    "git",
                    "-C",
                    str(shallow),
                    "fetch",
                    "--no-tags",
                    "--filter=blob:none",
                    "--depth=1",
                    "origin",
                    base,
                ],
                check=True,
            )
            self.assertFalse(prpaths._merge_base(shallow, base, head))
            proc = subprocess.run(
                [
                    "git",
                    "-C",
                    str(shallow),
                    "diff",
                    "--name-only",
                    f"{base}...{head}",
                ],
                text=True,
                capture_output=True,
                check=False,
            )
            self.assertNotEqual(0, proc.returncode)
            err = (proc.stderr or proc.stdout).lower()
            self.assertTrue(
                "merge base" in err or "invalid symmetric difference" in err,
                proc.stderr or proc.stdout,
            )

            paths = prpaths.list_paths_via_git(shallow, base, head)
            self.assertIn("l2-unity/Assets/foo.txt", paths)

    def test_resolve_falls_back_from_api_to_git(self) -> None:
        with tempfile.TemporaryDirectory() as t:
            tmp = Path(t)
            base, head = self._init_repo(tmp)
            with mock.patch.object(prpaths, "list_paths_via_api", return_value=None):
                paths, source = prpaths.resolve_pr_paths(
                    owner="o",
                    repo="r",
                    pull_number=1,
                    base_sha=base,
                    head_sha=head,
                    token="tok",
                    repo_path=tmp,
                )
            self.assertEqual(source, "git")
            self.assertIn("l2-unity/Assets/foo.txt", paths)

    def test_resolve_api_success_skips_git(self) -> None:
        with mock.patch.object(prpaths, "list_paths_via_api", return_value=["docs/a.md"]):
            paths, source = prpaths.resolve_pr_paths(
                owner="o",
                repo="r",
                pull_number=1,
                base_sha="a",
                head_sha="b",
                token="tok",
                repo_path=None,
            )
        self.assertEqual(("api", ["docs/a.md"]), (source, paths))

    def test_need_git_when_api_fails_and_no_checkout(self) -> None:
        with mock.patch.object(prpaths, "list_paths_via_api", return_value=None):
            with self.assertRaises(prpaths.NeedGitCheckout):
                prpaths.resolve_pr_paths(
                    owner="o",
                    repo="r",
                    pull_number=1,
                    base_sha="a",
                    head_sha="b",
                    token="tok",
                    repo_path=None,
                )


class DocsClassification(unittest.TestCase):
    def test_docs_only(self) -> None:
        pat = r"(^docs/|^l2-unity/docs/|\.md$)"
        self.assertTrue(prpaths.classify_docs_only(["readme.md", "docs/x.md"], pat))
        self.assertFalse(prpaths.classify_docs_only(["readme.md", "l2-unity/Assets/x.txt"], pat))
        self.assertFalse(prpaths.classify_docs_only([], pat))


class UnityInput(unittest.TestCase):
    def test_paths(self) -> None:
        self.assertTrue(prpaths.is_unity_input_path("l2-unity/Assets/a.txt"))
        self.assertFalse(prpaths.is_unity_input_path("l2-unity/docs/a.md"))
        self.assertFalse(prpaths.classify_docs_only(["scripts/x.py"], r"\.md$"))
        self.assertTrue(prpaths.is_unity_input_path(".github/workflows/unity-compile.yml"))


class ApiCap(unittest.TestCase):
    def test_at_cap_returns_none(self) -> None:
        cap = [{"filename": f"f{i}.txt"} for i in range(prpaths.API_FILE_CAP)]
        with mock.patch.object(prpaths, "_github_request", return_value=(json.dumps(cap).encode(), {})):
            self.assertIsNone(prpaths.list_paths_via_api("o", "r", 1, "t"))


class WorkflowGuard(unittest.TestCase):
    def test_workflows_do_not_call_pulls_list_files(self) -> None:
        root = Path(__file__).resolve().parent.parent / ".github" / "workflows"
        offenders: list[str] = []
        for wf in root.glob("*.yml"):
            text = wf.read_text(encoding="utf-8")
            if "github.rest.pulls.listFiles" in text or "github.paginate(github.rest.pulls.listFiles" in text:
                offenders.append(wf.name)
        self.assertEqual([], offenders)

    def test_resolver_is_not_sparse_checkout(self) -> None:
        """Sparse checkout of the resolver breaks the later full checkout on this repo."""
        root = Path(__file__).resolve().parent.parent / ".github" / "workflows"
        for wf in ("pr-sanity.yml", "unity-compile.yml"):
            text = (root / wf).read_text(encoding="utf-8")
            self.assertNotIn(
                "sparse-checkout: |\n            scripts/ci_pr_changed_paths.py",
                text,
                wf,
            )

    def test_resolver_download_falls_back_when_pr_ref_missing(self) -> None:
        root = Path(__file__).resolve().parent.parent / ".github" / "workflows"
        sanity = (root / "pr-sanity.yml").read_text(encoding="utf-8")
        unity = (root / "unity-compile.yml").read_text(encoding="utf-8")
        self.assertIn("|| curl -fsSL", sanity)
        self.assertIn("pull_request.base.ref", sanity)
        self.assertIn("|| curl -fsSL", unity)
        self.assertIn("GITHUB_BASE_REF:-dev", unity)

    def test_unity_compile_skips_pr_without_run_unity_tests_label(self) -> None:
        root = Path(__file__).resolve().parent.parent / ".github" / "workflows"
        unity = (root / "unity-compile.yml").read_text(encoding="utf-8")
        self.assertIn("run-unity-tests", unity)
        self.assertIn("contains(github.event.pull_request.labels.*.name, 'run-unity-tests')", unity)

    def test_codeql_has_no_pull_request_trigger(self) -> None:
        root = Path(__file__).resolve().parent.parent / ".github" / "workflows"
        codeql = (root / "codeql.yml").read_text(encoding="utf-8")
        self.assertNotIn("\n  pull_request:\n", codeql)
        self.assertIn("workflow_dispatch:", codeql)


if __name__ == "__main__":
    unittest.main()