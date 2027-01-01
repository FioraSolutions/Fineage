#!/usr/bin/env python3
"""#3140: catalog and guard for runtime *Classic* text tables vs Interlude C6.

Delegates row-level parity to the per-table ``check_*_c6_parity.py`` scripts. This script
ensures every known legacy Classic runtime table stays absent, no new Classic *.txt appears
under client meta paths, and prints or writes a single status report for operators.
"""

from __future__ import annotations

import argparse
import subprocess
import sys
from dataclasses import dataclass
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
META_DIR = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta"
RESOURCES_DATA = REPO / "l2-unity/Assets/Resources/Data"
REPORT_PATH = REPO / "l2-unity/docs/interlude-ref/dats/classic-runtime-audit-3140.md"

# Roots scanned for unexpected *Classic*.txt at runtime (not UI textures / maps).
SCAN_ROOTS = (META_DIR, RESOURCES_DATA)


@dataclass(frozen=True)
class CatalogEntry:
    legacy_classic: str
    replacement: str
    authority: str
    parity_guard: str
    status: str
    notes: str


# Issue #3140 audit rows (2025-12-31); item grp tables were never Classic-named at runtime (#2043).
CATALOG: tuple[CatalogEntry, ...] = (
    CatalogEntry(
        "SysString_Classic-eu.txt",
        "sysstring-e.tsv",
        "dats/sysstring-e.tsv",
        "scripts/check_sysstring_c6_parity.py",
        "clean",
        "Byte-identical to interlude-ref; TradeWnd id 1337 is Confirm (#3150).",
    ),
    CatalogEntry(
        "SystemMsg_Classic-eu.txt",
        "systemmsg-e.tsv",
        "dats/systemmsg-e.tsv",
        "scripts/check_systemmsg_c6_parity.py",
        "clean",
        "Byte-identical to interlude-ref (#3171).",
    ),
    CatalogEntry(
        "NpcName_Classic-eu.txt",
        "npcname-e.tsv",
        "dats/npcname-e.tsv",
        "scripts/check_npcname_c6_parity.py",
        "clean",
        "Byte-identical to interlude-ref (#3174).",
    ),
    CatalogEntry(
        "SkillName_Classic-eu.txt",
        "skillname-e.tsv",
        "dats/skillname-e.tsv",
        "scripts/check_skillname_c6_parity.py",
        "clean",
        "Byte-identical to interlude-ref; Skillname_interlude seed removed (#3175).",
    ),
    CatalogEntry(
        "Skillgrp_Classic.txt",
        "Skillgrp_Interlude.txt + Skillgrp_Supplement.txt",
        "dats/skillgrp.tsv + dats/skillgrp-supplement.txt",
        "scripts/check_skillgrp_c6_parity.py",
        "clean",
        "Supplement holds 14448 Interlude skill level rows for non-visual columns only (#3175).",
    ),
    CatalogEntry(
        "Npcgrp_Classic.txt",
        "Npcgrp.txt",
        "dats/npcgrp-runtime.txt",
        "scripts/check_npcgrp_c6_parity.py",
        "clean",
        "Runtime trimmed to Interlude npc ids; authority npcgrp-runtime.txt (#3176).",
    ),
    CatalogEntry(
        "ActionName_Classic-eu.txt",
        "(deleted — ActionName-Interlude-eu.txt)",
        "dats/actionname-e.tsv",
        "scripts/check_sysstring_c6_parity.py",
        "clean",
        "Was never loaded; removed with SysString PR (#3150).",
    ),
)

RELATED_INTERLUDE_ONLY: tuple[CatalogEntry, ...] = (
    CatalogEntry(
        "(n/a — never Classic at runtime)",
        "Armorgrp_interlude.txt",
        "dats/armorgrp.tsv",
        "InterludeItemTablesSelfSufficientEditModeTests",
        "clean",
        "Item tables migrated off Classic base in #2043 before #3140.",
    ),
    CatalogEntry(
        "(n/a)",
        "Weapongrp_interlude.txt",
        "dats/weapongrp.tsv",
        "InterludeItemTablesSelfSufficientEditModeTests",
        "clean",
        "#2043",
    ),
    CatalogEntry(
        "(n/a)",
        "EtcItemgrp_interlude.txt",
        "dats/etcitemgrp.tsv",
        "InterludeItemTablesSelfSufficientEditModeTests",
        "clean",
        "#2043",
    ),
    CatalogEntry(
        "(n/a)",
        "Itemname-e_interlude.txt",
        "dats/itemname-e.tsv",
        "InterludeItemTablesSelfSufficientEditModeTests",
        "clean",
        "#2043",
    ),
)

GUARD_SCRIPTS: tuple[str, ...] = tuple(
    dict.fromkeys(row.parity_guard for row in CATALOG if row.parity_guard.endswith(".py"))
)


def _find_stray_classic_txt() -> list[Path]:
    found: list[Path] = []
    for root in SCAN_ROOTS:
        if not root.is_dir():
            continue
        for path in root.rglob("*"):
            if not path.is_file():
                continue
            name = path.name
            if "classic" not in name.lower() or not name.lower().endswith(".txt"):
                continue
            found.append(path)
    return sorted(found)


def _legacy_paths_absent() -> list[str]:
    errors: list[str] = []
    for row in CATALOG:
        if not row.legacy_classic.startswith("("):
            legacy = META_DIR / row.legacy_classic
            if legacy.is_file():
                errors.append(f"legacy Classic table still present: {legacy}")
            meta = legacy.with_suffix(legacy.suffix + ".meta")
            if meta.is_file():
                errors.append(f"legacy Classic .meta still present: {meta}")
    return errors


def _run_guards() -> list[str]:
    errors: list[str] = []
    for script in GUARD_SCRIPTS:
        proc = subprocess.run(
            [sys.executable, str(REPO / script), "--check"],
            cwd=REPO,
            capture_output=True,
            text=True,
        )
        if proc.returncode != 0:
            errors.append(
                f"{script} failed (exit {proc.returncode}):\n{proc.stdout}{proc.stderr}"
            )
    return errors


def _render_report() -> str:
    lines = [
        "# Runtime Classic text tables vs Interlude C6 (#3140)",
        "",
        "Authority for string/name tables: `l2-unity/docs/interlude-ref/dats/*.tsv`.",
        "",
        "Regenerate this file: `python3 scripts/check_classic_runtime_tables_3140.py --write-report`.",
        "",
        "## Legacy `*Classic*` runtime tables (issue scope)",
        "",
        "| Legacy Classic file | Runtime replacement | C6 authority | CI guard | Status |",
        "|---------------------|---------------------|--------------|----------|--------|",
    ]
    for row in CATALOG:
        lines.append(
            f"| `{row.legacy_classic}` | `{row.replacement}` | `{row.authority}` | "
            f"`{row.parity_guard}` | **{row.status}** |"
        )
    lines.extend(
        [
            "",
            "### Notes",
            "",
        ]
    )
    for row in CATALOG:
        lines.append(f"- **{row.legacy_classic}**: {row.notes}")

    lines.extend(
        [
            "",
            "## Related Interlude-only tables (never `*Classic*` at runtime, #2043)",
            "",
            "| | Runtime | Authority | Verified by | Status |",
            "|--|---------|-----------|-------------|--------|",
        ]
    )
    for row in RELATED_INTERLUDE_ONLY:
        lines.append(
            f"| | `{row.replacement}` | `{row.authority}` | `{row.parity_guard}` | **{row.status}** |"
        )

    stray = _find_stray_classic_txt()
    lines.extend(
        [
            "",
            "## Stray `*Classic*.txt` under meta paths",
            "",
        ]
    )
    if stray:
        lines.append("The following files must be reviewed (audit expects none):")
        for path in stray:
            lines.append(f"- `{path.relative_to(REPO)}`")
    else:
        lines.append("None under `StreamingAssets/Data/Meta` or `Resources/Data`.")

    lines.extend(
        [
            "",
            "## Local Interlude C6 re-extract",
            "",
            "All issue-scope Classic runtime tables are **clean** on pinned `interlude-ref` in git.",
            "Re-run `tools/interlude-extract/extract_all.py` on a Mac with the official client only "
            "when adding new DAT rows or refreshing authority TSVs — not to fix Classic drift.",
            "",
        ]
    )
    return "\n".join(lines)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--check",
        action="store_true",
        help="fail when legacy tables, stray Classic txt, or per-table guards fail",
    )
    parser.add_argument(
        "--write-report",
        action="store_true",
        help=f"write {REPORT_PATH.relative_to(REPO)} from the embedded catalog",
    )
    parser.add_argument(
        "--report",
        action="store_true",
        help="print the audit markdown to stdout",
    )
    args = parser.parse_args()
    if not (args.check or args.write_report or args.report):
        args.check = True

    failures: list[str] = []

    if args.write_report:
        REPORT_PATH.parent.mkdir(parents=True, exist_ok=True)
        REPORT_PATH.write_text(_render_report(), encoding="utf-8")
        print(f"wrote {REPORT_PATH}")

    if args.report:
        print(_render_report())

    if args.check:
        failures.extend(_legacy_paths_absent())
        stray = _find_stray_classic_txt()
        for path in stray:
            failures.append(f"unexpected Classic runtime txt: {path}")
        failures.extend(_run_guards())
        if failures:
            for msg in failures:
                print(msg, file=sys.stderr)
            return 1
        print(
            "ok: #3140 Classic runtime catalog — all legacy tables absent, "
            "no stray Classic txt, per-table C6 guards green"
        )
    return 0


if __name__ == "__main__":
    sys.exit(main())