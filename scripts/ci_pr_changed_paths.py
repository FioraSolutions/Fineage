#!/usr/bin/env python3
"""Resolve the changed file paths for a pull request in CI.

GitHub's pulls.listFiles API times out (HTTP 422) on huge diffs — typical for asset-compression PRs
that drop large YAML sidecars — and stops being trustworthy above ~3000 files. This module tries the
API first (fast, no checkout), then falls back to a local ``git diff`` once the repository is checked out.

Used by .github/workflows/pr-sanity.yml and unity-compile.yml.
"""
from __future__ import annotations

import argparse
import json
import os
import re
import subprocess
import sys
import time
import urllib.error
import urllib.parse
import urllib.request
from pathlib import Path

# GitHub REST returns at most 3000 pull files; above that the list is incomplete.
API_FILE_CAP = 3000
TRANSIENT_STATUSES = frozenset(range(500, 600)) | {429}


class NeedGitCheckout(Exception):
    """API could not list paths; checkout the PR head and retry with git."""


class GitHubApiError(Exception):
    def __init__(self, status: int, message: str, url: str = "") -> None:
        super().__init__(message)
        self.status = status
        self.url = url


def _github_request(token: str, url: str) -> tuple[bytes, dict[str, str]]:
    req = urllib.request.Request(
        url,
        headers={
            "Accept": "application/vnd.github+json",
            "Authorization": f"Bearer {token}",
            "X-GitHub-Api-Version": "2022-11-28",
            "User-Agent": "fineage-ci-pr-changed-paths",
        },
    )
    try:
        with urllib.request.urlopen(req, timeout=120) as resp:
            headers = {k.lower(): v for k, v in resp.headers.items()}
            return resp.read(), headers
    except urllib.error.HTTPError as e:
        body = e.read().decode("utf-8", errors="replace")
        raise GitHubApiError(e.code, body or e.reason, url) from e


def _parse_link_next(link_header: str | None) -> str | None:
    if not link_header:
        return None
    for part in link_header.split(","):
        if 'rel="next"' in part:
            m = re.search(r"<([^>]+)>", part)
            if m:
                return m.group(1)
    return None


def list_paths_via_api(owner: str, repo: str, pull_number: int, token: str) -> list[str] | None:
    """Return changed paths from the REST API, or None when git fallback is required."""
    paths: list[str] = []
    url: str | None = (
        f"https://api.github.com/repos/{urllib.parse.quote(owner)}/"
        f"{urllib.parse.quote(repo)}/pulls/{pull_number}/files?per_page=100"
    )
    attempt = 0
    while url:
        attempt += 1
        try:
            raw, headers = _github_request(token, url)
        except GitHubApiError as e:
            if e.status == 422:
                return None
            if e.status in TRANSIENT_STATUSES and attempt < 6:
                wait = min(60, 5 * 2 ** (attempt - 1))
                print(
                    f"::warning::listFiles failed with {e.status}; retry {attempt}/6 in {wait}s",
                    file=sys.stderr,
                )
                time.sleep(wait)
                continue
            raise
        page = json.loads(raw.decode("utf-8"))
        if not isinstance(page, list):
            raise GitHubApiError(0, f"unexpected listFiles payload: {page!r}")
        for entry in page:
            name = entry.get("filename")
            if name:
                paths.append(name)
            prev = entry.get("previous_filename")
            if prev:
                paths.append(prev)
        if len(paths) >= API_FILE_CAP:
            return None
        url = _parse_link_next(headers.get("link"))
    return paths


def _run_git(repo: Path, *args: str, check: bool = True) -> subprocess.CompletedProcess[str]:
    return subprocess.run(
        ["git", "-C", str(repo), *args],
        check=check,
        text=True,
        capture_output=True,
    )


def _commit_present(repo: Path, sha: str) -> bool:
    return _run_git(repo, "cat-file", "-e", f"{sha}^{{commit}}", check=False).returncode == 0


def _is_shallow(repo: Path) -> bool:
    proc = _run_git(repo, "rev-parse", "--is-shallow-repository", check=False)
    return proc.returncode == 0 and proc.stdout.strip() == "true"


def _merge_base(repo: Path, base_sha: str, head_sha: str) -> str | None:
    proc = _run_git(repo, "merge-base", base_sha, head_sha, check=False)
    if proc.returncode == 0 and proc.stdout.strip():
        return proc.stdout.strip()
    return None


def _git_fetch(repo: Path, *fetch_args: str) -> subprocess.CompletedProcess[str]:
    return _run_git(
        repo,
        "fetch",
        "--no-tags",
        "--filter=blob:none",
        *fetch_args,
        check=False,
    )


def ensure_commits_fetched(repo: Path, base_sha: str, head_sha: str) -> None:
    """Fetch base/head SHAs with a blob-less filter when they are not already present."""
    remote = "origin"
    for sha in (base_sha, head_sha):
        if _commit_present(repo, sha):
            continue
        proc = _git_fetch(repo, "--depth=1", remote, sha)
        if proc.returncode != 0:
            raise RuntimeError(
                f"git fetch {sha} failed ({proc.returncode}): {proc.stderr.strip() or proc.stdout.strip()}"
            )


def ensure_history_for_merge_base(repo: Path, base_sha: str, head_sha: str) -> None:
    """Ensure shallow CI checkouts can compute merge-base (three-dot diff) without full blobs."""
    ensure_commits_fetched(repo, base_sha, head_sha)
    if _merge_base(repo, base_sha, head_sha):
        return

    remote = "origin"
    print(
        f"::notice::no merge base locally between {base_sha} and {head_sha}; "
        "fetching blobless history",
        file=sys.stderr,
    )

    proc = _git_fetch(repo, "--depth=50", remote, base_sha, head_sha)
    if proc.returncode != 0:
        print(
            f"::warning::depth fetch for merge-base failed ({proc.returncode}): "
            f"{proc.stderr.strip() or proc.stdout.strip()}",
            file=sys.stderr,
        )
    if _merge_base(repo, base_sha, head_sha):
        return

    for _ in range(4):
        if not _is_shallow(repo):
            break
        proc = _git_fetch(repo, "--deepen=50", remote)
        if proc.returncode != 0:
            print(
                f"::warning::deepen fetch failed ({proc.returncode}): "
                f"{proc.stderr.strip() or proc.stdout.strip()}",
                file=sys.stderr,
            )
            break
        if _merge_base(repo, base_sha, head_sha):
            return

    if _is_shallow(repo):
        proc = _git_fetch(repo, "--unshallow", remote)
        if proc.returncode != 0:
            print(
                f"::warning::unshallow fetch failed ({proc.returncode}): "
                f"{proc.stderr.strip() or proc.stdout.strip()}",
                file=sys.stderr,
            )
        if _merge_base(repo, base_sha, head_sha):
            return


def _parse_diff_name_status(stdout: str) -> list[str]:
    paths: list[str] = []
    for line in stdout.splitlines():
        line = line.strip()
        if not line:
            continue
        parts = line.split("\t")
        if not parts:
            continue
        status = parts[0]
        if status.startswith("R") and len(parts) >= 3:
            paths.append(parts[1])
            paths.append(parts[2])
        elif len(parts) >= 2 and status and status[0] in "ACDMRTUXB":
            paths.append(parts[-1])
    return paths


def list_paths_via_git(repo: Path, base_sha: str, head_sha: str) -> list[str]:
    ensure_history_for_merge_base(repo, base_sha, head_sha)
    if _merge_base(repo, base_sha, head_sha):
        diff_range = f"{base_sha}...{head_sha}"
    else:
        for sha in (base_sha, head_sha):
            if not _commit_present(repo, sha):
                raise RuntimeError(
                    f"git diff fallback unavailable: commit {sha} is not present locally "
                    f"(base={base_sha}, head={head_sha})"
                )
        print(
            f"::warning::no merge base between {base_sha} and {head_sha}; "
            "using two-dot diff (base..head)",
            file=sys.stderr,
        )
        diff_range = f"{base_sha}..{head_sha}"

    proc = _run_git(
        repo,
        "diff",
        "--name-status",
        "-M",
        diff_range,
        check=False,
    )
    if proc.returncode != 0:
        raise RuntimeError(
            f"git diff {diff_range} failed ({proc.returncode}): "
            f"{proc.stderr.strip() or proc.stdout.strip()}"
        )
    return _parse_diff_name_status(proc.stdout)


def resolve_pr_paths(
    *,
    owner: str,
    repo: str,
    pull_number: int,
    base_sha: str,
    head_sha: str,
    token: str | None,
    repo_path: Path | None,
    prefer_api: bool = True,
) -> tuple[list[str], str]:
    if prefer_api and token:
        api_paths = list_paths_via_api(owner, repo, pull_number, token)
        if api_paths is not None:
            return api_paths, "api"
        print("::warning::pulls.listFiles unavailable or incomplete; falling back to git", file=sys.stderr)

    if repo_path is None:
        raise NeedGitCheckout()

    git_root = repo_path.resolve()
    if not (git_root / ".git").exists() and _run_git(git_root, "rev-parse", "--git-dir", check=False).returncode != 0:
        raise NeedGitCheckout()

    return list_paths_via_git(git_root, base_sha, head_sha), "git"


def classify_docs_only(changed: list[str], docs_pattern: str) -> bool:
    if not changed:
        return False
    pattern = re.compile(docs_pattern)
    return all(pattern.search(name) for name in changed)


def is_unity_input_path(path: str) -> bool:
    return (
        (path.startswith("l2-unity/") and not path.startswith("l2-unity/docs/") and not path.endswith(".md"))
        or path == ".github/workflows/unity-compile.yml"
        or path == ".github/workflows/unity-compiles.yml"
    )


def fetch_pr_metadata(owner: str, repo: str, pull_number: int, token: str) -> dict:
    url = (
        f"https://api.github.com/repos/{urllib.parse.quote(owner)}/"
        f"{urllib.parse.quote(repo)}/pulls/{pull_number}"
    )
    attempt = 0
    while True:
        attempt += 1
        try:
            raw, _ = _github_request(token, url)
            data = json.loads(raw.decode("utf-8"))
            return {
                "head_ref": data.get("head", {}).get("ref", ""),
                "labels": [lbl.get("name", "") for lbl in data.get("labels") or [] if lbl.get("name")],
                "body": data.get("body") or "",
            }
        except GitHubApiError as e:
            if e.status in TRANSIENT_STATUSES and attempt < 6:
                wait = min(60, 5 * 2 ** (attempt - 1))
                print(f"::warning::pulls.get failed with {e.status}; retry {attempt}/6 in {wait}s", file=sys.stderr)
                time.sleep(wait)
                continue
            raise


def write_github_output(name: str, value: str) -> None:
    path = os.environ.get("GITHUB_OUTPUT")
    if not path:
        return
    with open(path, "a", encoding="utf-8") as fh:
        fh.write(f"{name}={value}\n")


def cmd_resolve(args: argparse.Namespace) -> int:
    token = os.environ.get("GITHUB_TOKEN") or os.environ.get("GH_TOKEN")
    repo_path = Path(args.repo).resolve() if args.repo else None
    try:
        paths, source = resolve_pr_paths(
            owner=args.owner,
            repo=args.repo_name,
            pull_number=args.pull_number,
            base_sha=args.base_sha,
            head_sha=args.head_sha,
            token=token,
            repo_path=repo_path,
            prefer_api=not args.git_only,
        )
    except NeedGitCheckout:
        write_github_output("need_git", "true")
        print("::notice::Changed paths need a git checkout before diff can run.", file=sys.stderr)
        return 0
    out_path = Path(args.out)
    out_path.parent.mkdir(parents=True, exist_ok=True)
    payload = {"paths": paths, "source": source}
    out_path.write_text(json.dumps(payload), encoding="utf-8")
    write_github_output("need_git", "false")
    write_github_output("source", source)
    write_github_output("count", str(len(paths)))
    print(f"resolved {len(paths)} changed path(s) via {source}")
    return 0


def cmd_classify_docs(args: argparse.Namespace) -> int:
    data = json.loads(Path(args.paths_file).read_text(encoding="utf-8"))
    changed = data.get("paths") or []
    docs_only = classify_docs_only(changed, args.docs_pattern)
    other = [n for n in changed if not re.compile(args.docs_pattern).search(n)]
    print(f"{len(changed)} changed file(s), {len(other)} outside {args.docs_pattern}")
    if other:
        print(f"code paths: {', '.join(other[:20])}")
    write_github_output("docs_only", "true" if docs_only else "false")
    return 0


def cmd_unity_scope(args: argparse.Namespace) -> int:
    token = os.environ.get("GITHUB_TOKEN") or os.environ.get("GH_TOKEN")
    data = json.loads(Path(args.paths_file).read_text(encoding="utf-8")) if args.paths_file else {}
    changed = data.get("paths") if args.paths_file else None
    selection: dict = {"head_ref": "", "labels": [], "body": "", "changed": changed}

    if args.event == "pull_request":
        unity = changed is None or any(is_unity_input_path(p) for p in changed or [])
        print(
            f"pull_request: {len(changed) if changed is not None else 'change set unknown'} "
            f"changed path(s) → unity={unity}"
        )
        write_github_output("unity", "true" if unity else "false")
        if unity and token:
            selection.update(fetch_pr_metadata(args.owner, args.repo_name, args.pull_number, token))
        out = Path(args.selection_out)
        out.parent.mkdir(parents=True, exist_ok=True)
        out.write_text(json.dumps(selection), encoding="utf-8")
        return 0

    if args.event == "push":
        changed_list: list[str] | None = None
        if args.before_sha and not re.fullmatch(r"0+", args.before_sha or ""):
            # Push paths still use compareCommits when small; large pushes fall back to unknown.
            if token and args.before_sha and args.head_sha:
                url = (
                    f"https://api.github.com/repos/{urllib.parse.quote(args.owner)}/"
                    f"{urllib.parse.quote(args.repo_name)}/compare/"
                    f"{urllib.parse.quote(args.before_sha)}...{urllib.parse.quote(args.head_sha)}"
                )
                try:
                    raw, _ = _github_request(token, url)
                    cmp_data = json.loads(raw.decode("utf-8"))
                    files = cmp_data.get("files") or []
                    if len(files) < 300:
                        changed_list = []
                        for f in files:
                            if f.get("filename"):
                                changed_list.append(f["filename"])
                            if f.get("previous_filename"):
                                changed_list.append(f["previous_filename"])
                except GitHubApiError as e:
                    print(f"::warning::compare {args.before_sha}...{args.head_sha} failed: {e}", file=sys.stderr)
        changed = changed_list
        selection["changed"] = changed
        unity = True
        print(f"push: {len(changed) if changed is not None else 'change set unknown'} changed path(s) → unity=True")
        write_github_output("unity", "true")
        out = Path(args.selection_out)
        out.write_text(json.dumps(selection), encoding="utf-8")
        return 0

    # schedule / workflow_dispatch → full suite
    selection["changed"] = None
    write_github_output("unity", "true")
    Path(args.selection_out).write_text(json.dumps(selection), encoding="utf-8")
    print(f"{args.event}: change set unknown → unity=True")
    return 0


def build_parser() -> argparse.ArgumentParser:
    p = argparse.ArgumentParser(description=__doc__)
    sub = p.add_subparsers(dest="command", required=True)

    resolve = sub.add_parser("resolve", help="List PR changed paths (API, then git when repo_path is set)")
    resolve.add_argument("--owner", required=True)
    resolve.add_argument("--repo-name", required=True)
    resolve.add_argument("--pull-number", type=int, required=True)
    resolve.add_argument("--base-sha", required=True)
    resolve.add_argument("--head-sha", required=True)
    resolve.add_argument("--repo", default=".", help="Git checkout root (for git fallback)")
    resolve.add_argument("--out", required=True)
    resolve.add_argument("--git-only", action="store_true")
    resolve.set_defaults(func=cmd_resolve)

    classify = sub.add_parser("classify-docs", help="Docs-only classification for pr-sanity")
    classify.add_argument("--paths-file", required=True)
    classify.add_argument("--docs-pattern", required=True)
    classify.set_defaults(func=cmd_classify_docs)

    scope = sub.add_parser("unity-scope", help="Write selection-input.json and unity output")
    scope.add_argument("--owner", required=True)
    scope.add_argument("--repo-name", required=True)
    scope.add_argument("--pull-number", type=int, default=0)
    scope.add_argument("--event", required=True)
    scope.add_argument("--paths-file", default="")
    scope.add_argument("--selection-out", required=True)
    scope.add_argument("--before-sha", default="")
    scope.add_argument("--head-sha", default="")
    scope.add_argument("--repo", default=".")
    scope.set_defaults(func=cmd_unity_scope)

    return p


def main(argv: list[str] | None = None) -> int:
    parser = build_parser()
    args = parser.parse_args(argv)
    return args.func(args)


if __name__ == "__main__":
    raise SystemExit(main())