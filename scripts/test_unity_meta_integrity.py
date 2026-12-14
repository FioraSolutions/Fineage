#!/usr/bin/env python3
"""The asset/.meta invariant of ``check-unity-meta-integrity.py`` (#2252).

The guard used to carry every asset/.meta drift in a 285-line baseline, so a dropped
``.meta`` only showed up as a baseline entry someone had to notice. These tests pin the
two directions on a real git tree built in a temporary directory:

- an asset without ``<path>.meta`` fails and names the asset;
- the same tree with the ``.meta`` passes;
- a ``.meta`` with no asset fails and names the meta;
- a dotfile / ``~`` backup needs no ``.meta`` (Unity skips them: a rule, not a list);
- a folder ``.meta`` is fine while the folder is tracked, and an orphan when it is not.
"""

from __future__ import annotations

import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

_REPO = Path(__file__).resolve().parents[1]
GUARD = _REPO / "scripts" / "check-unity-meta-integrity.py"

CS_META = (
    "fileFormatVersion: 2\n"
    "guid: {guid}\n"
    "MonoImporter:\n"
    "  externalObjects: {{}}\n"
    "  serializedVersion: 2\n"
    "  defaultReferences: []\n"
    "  executionOrder: 0\n"
    "  icon: {{instanceID: 0}}\n"
    "  userData: \n"
    "  assetBundleName: \n"
    "  assetBundleVariant: \n"
)
FOLDER_META = (
    "fileFormatVersion: 2\n"
    "guid: {guid}\n"
    "folderAsset: yes\n"
    "DefaultImporter:\n"
    "  externalObjects: {{}}\n"
    "  userData: \n"
    "  assetBundleName: \n"
    "  assetBundleVariant: \n"
)


def _git(repo: Path, *args: str) -> str:
    return subprocess.run(
        ["git", "-C", str(repo), *args], check=True, capture_output=True, text=True
    ).stdout


def _write(repo: Path, rel: str, text: str) -> None:
    path = repo / rel
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(text, encoding="utf-8")


def _fixture(tmp: Path) -> Path:
    """A git repo with one asset, its .meta, and the folder .meta the asset implies.

    The guard resolves the repo from its own path (``parents[1]``), so the fixture gets
    its own copy under ``scripts/`` — that keeps the test on the real code path with no
    test-only switch in the guard.
    """
    repo = tmp / "repo"
    repo.mkdir()
    _git(repo, "init", "-q")
    _git(repo, "config", "user.email", "test@example.invalid")
    _git(repo, "config", "user.name", "test")
    (repo / "scripts").mkdir()
    shutil.copy2(GUARD, repo / "scripts" / GUARD.name)
    base = "l2-unity/Assets"
    _write(repo, f"{base}/Scripts/Thing.cs", "class Thing {}\n")
    _write(repo, f"{base}/Scripts.meta", FOLDER_META.format(guid="1" * 32))
    _write(repo, f"{base}/Scripts/Thing.cs.meta", CS_META.format(guid="2" * 32))
    return repo


def _run(repo: Path) -> tuple[int, str]:
    """Run the guard against the committed tree of the fixture."""
    result = subprocess.run(
        [sys.executable, str(repo / "scripts" / GUARD.name), "--rev", "HEAD", "--no-script-refs"],
        cwd=repo,
        capture_output=True,
        text=True,
    )
    return result.returncode, result.stdout + result.stderr


def _commit(repo: Path) -> None:
    _git(repo, "add", "-A")
    _git(repo, "commit", "-q", "-m", "fixture", "--allow-empty")


def test_asset_with_meta_passes() -> None:
    with tempfile.TemporaryDirectory() as raw:
        repo = _fixture(Path(raw))
        _commit(repo)
        code, out = _run(repo)
        assert code == 0, out
        assert "tracked asset without .meta" not in out, out


def test_asset_without_meta_fails_naming_the_asset() -> None:
    with tempfile.TemporaryDirectory() as raw:
        repo = _fixture(Path(raw))
        (repo / "l2-unity/Assets/Scripts/Thing.cs.meta").unlink()
        _commit(repo)
        code, out = _run(repo)
        assert code == 1, out
        assert "tracked asset without .meta" in out, out
        assert "l2-unity/Assets/Scripts/Thing.cs" in out, out


def test_meta_without_asset_fails_naming_the_meta() -> None:
    with tempfile.TemporaryDirectory() as raw:
        repo = _fixture(Path(raw))
        _write(repo, "l2-unity/Assets/Scripts/Ghost.cs.meta", CS_META.format(guid="3" * 32))
        _commit(repo)
        code, out = _run(repo)
        assert code == 1, out
        assert ".meta without asset or folder" in out, out
        assert "l2-unity/Assets/Scripts/Ghost.cs.meta" in out, out


def test_dotfile_needs_no_meta() -> None:
    """Unity writes no .meta for dotfiles, so neither does this guard: rule, not a list."""
    with tempfile.TemporaryDirectory() as raw:
        repo = _fixture(Path(raw))
        _write(repo, "l2-unity/Assets/Scripts/.ignore", "*.tmp\n")
        _write(repo, "l2-unity/Assets/Scripts/Backup.cs~", "class Old {}\n")
        _commit(repo)
        code, out = _run(repo)
        assert code == 0, out


def test_asset_drift_cannot_be_allowlisted() -> None:
    """The guard used a baseline for asset drift; a listed asset without .meta still passed.

    #2252 dropped that allowlist: a ``path`` line in the baseline is now an error, because
    only the check-3 ``path<TAB>guid`` backlog lives there. On the old guard this fixture
    exits 0 — the missing .meta is silently accepted.
    """
    with tempfile.TemporaryDirectory() as raw:
        repo = _fixture(Path(raw))
        (repo / "l2-unity/Assets/Scripts/Thing.cs.meta").unlink()
        _write(
            repo,
            "scripts/unity-meta-integrity-baseline.txt",
            "l2-unity/Assets/Scripts/Thing.cs\n",
        )
        _commit(repo)
        code, out = _run(repo)
        assert code == 1, out
        assert "no allowlist" in out, out


def test_folder_meta_is_orphan_only_without_the_folder() -> None:
    """A folder has no git entry of its own; its .meta is owned while a file sits under it."""
    with tempfile.TemporaryDirectory() as raw:
        repo = _fixture(Path(raw))
        _commit(repo)
        assert _run(repo)[0] == 0

        shutil.rmtree(repo / "l2-unity/Assets/Scripts")
        for stale in ("Scripts/Thing.cs.meta",):
            (repo / "l2-unity/Assets" / stale).unlink(missing_ok=True)
        _write(repo, "l2-unity/Assets/Elsewhere/.keep", "")
        _commit(repo)
        code, out = _run(repo)
        assert code == 1, out
        assert "l2-unity/Assets/Scripts.meta" in out, out


if __name__ == "__main__":
    failures = 0
    for name, fn in sorted(globals().items()):
        if name.startswith("test_") and callable(fn):
            try:
                fn()
            except AssertionError as exc:
                failures += 1
                print(f"FAIL {name}: {exc}")
            else:
                print(f"ok   {name}")
    sys.exit(1 if failures else 0)
