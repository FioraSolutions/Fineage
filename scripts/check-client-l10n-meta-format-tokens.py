#!/usr/bin/env python3
"""Ensures RU meta table overlays preserve Interlude format tokens from English rows."""

from __future__ import annotations

import re
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
META = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta"
TOKEN = re.compile(r"\$[sc]\d+|%[sdif]|@\d+|\{\d+\}")

TABLES = (
    ("sysstring-e.tsv", "ru/sysstring.tsv", "sysstring"),
    ("systemmsg-e.tsv", "ru/systemmsg.tsv", "systemmsg"),
)


def tokens(text: str) -> list[str]:
    return TOKEN.findall(text or "")


def load_sysstring_rows(path: Path) -> dict[int, str]:
    out: dict[int, str] = {}
    for line in path.read_text(encoding="utf-8").splitlines():
        if "\t" not in line:
            continue
        left, right = line.split("\t", 1)
        try:
            out[int(left)] = right
        except ValueError:
            continue
    return out


def load_systemmsg_rows(path: Path, overlay: bool) -> dict[int, str]:
    out: dict[int, str] = {}
    for i, line in enumerate(path.read_text(encoding="utf-8").splitlines()):
        if i == 0 and line.startswith("id\t"):
            continue
        cells = line.split("\t")
        if len(cells) < 2:
            continue
        try:
            row_id = int(cells[0])
        except ValueError:
            continue
        message_idx = 1 if overlay else 2
        if len(cells) <= message_idx:
            continue
        out[row_id] = cells[message_idx]
    return out


def main() -> int:
    errors: list[str] = []
    for english_name, overlay_name, kind in TABLES:
        english = META / english_name
        overlay = META / overlay_name
        if not overlay.is_file():
            continue
        if not english.is_file():
            errors.append(f"missing english table {english}")
            continue
        if kind == "sysstring":
            en_rows = load_sysstring_rows(english)
            ru_rows = load_sysstring_rows(overlay)
        else:
            en_rows = load_systemmsg_rows(english, overlay=False)
            ru_rows = load_systemmsg_rows(overlay, overlay=True)

        for row_id, ru_text in ru_rows.items():
            en_text = en_rows.get(row_id)
            if en_text is None:
                errors.append(
                    f"{overlay_name}: id {row_id} not present in {english_name} (orphan overlay row)"
                )
                continue
            en_tok = tokens(en_text)
            ru_tok = tokens(ru_text)
            if en_tok != ru_tok:
                errors.append(
                    f"{overlay_name}: id {row_id} token mismatch en={en_tok!r} ru={ru_tok!r}"
                )

    if errors:
        print("check-client-l10n-meta-format-tokens: FAIL", file=sys.stderr)
        for err in errors:
            print("  " + err, file=sys.stderr)
        return 1

    print("check-client-l10n-meta-format-tokens: ok")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())