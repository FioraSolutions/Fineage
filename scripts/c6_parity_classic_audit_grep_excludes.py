"""Shared git-grep exclusions for #3140 consolidated Classic runtime audit artifacts.

The per-table ``check_*_c6_parity.py`` scripts ban legacy *Classic* identifiers repo-wide.
These paths intentionally catalog or assert absence of those filenames and must stay excluded.
"""

from __future__ import annotations

CLASSIC_RUNTIME_AUDIT_3140_GREP_EXCLUDES: tuple[str, ...] = (
    ":(exclude)scripts/check_classic_runtime_tables_3140.py",
    ":(exclude)scripts/test_check_classic_runtime_tables_3140.py",
    ":(exclude)l2-unity/docs/interlude-ref/dats/classic-runtime-audit-3140.md",
    ":(exclude)l2-unity/Assets/Editor/EditModeTests/ClassicRuntimeTables3140EditModeTests.cs",
)