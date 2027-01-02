#!/usr/bin/env python3
"""Add etc_effect / etc_effect_info / b_change_hand columns to skill-effects-h5-placement TSV.

Parses existing serialized_props when those properties are present; does not require H5 .u files.
Updates docs/interlude-ref and StreamingAssets copies identically.
"""
from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PATHS = [
    ROOT / "l2-unity/docs/interlude-ref/skill-effects-h5-placement.tsv",
    ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/SkillVisual/skill-effects-h5-placement.txt",
]

ETC_RE = re.compile(r"(?:^|;)EtcEffect=(\d+)(?:;|$)")
INFO_RE = re.compile(r"(?:^|;)EtcEffectInfo=(\d+)(?:;|$)")
HAND_RE = re.compile(r"(?:^|;)bChangeHand=1(?:;|$)")


def parse_props(props: str) -> tuple[str, str, str]:
    props = props or ""
    etc = ETC_RE.search(props)
    info = INFO_RE.search(props)
    hand = "1" if HAND_RE.search(props) else ""
    return (
        etc.group(1) if etc else "",
        info.group(1) if info else "",
        hand,
    )


def migrate(text: str) -> str:
    lines = text.replace("\r\n", "\n").split("\n")
    out: list[str] = []
    header_done = False
    insert_at = -1
    for line in lines:
        if not line.strip():
            out.append(line)
            continue
        cols = line.split("\t")
        if not header_done and cols[0] == "class":
            header_done = True
            if "etc_effect" in cols:
                out.append(line)
                continue
            try:
                insert_at = cols.index("b_absolute") + 1
            except ValueError:
                insert_at = cols.index("effect_super")
            new_header = cols[:insert_at] + ["etc_effect", "etc_effect_info", "b_change_hand"] + cols[insert_at:]
            out.append("\t".join(new_header))
            continue
        if not header_done:
            out.append(line)
            continue
        if "etc_effect" in line.split("\t")[0:1] and line.startswith("class\t"):
            out.append(line)
            continue
        props = cols[-1] if cols else ""
        etc, info, hand = parse_props(props)
        if insert_at < 0:
            raise SystemExit("header not processed")
        if len(cols) == len(line.split("\t")) and len(cols) >= insert_at:
            # Already migrated row has 3 extra columns before effect_super
            if len(cols) >= insert_at + 3 and cols[insert_at] in ("", "0", "1", "2", "3", "4", "5") and cols[insert_at + 1] != "Emitter":
                out.append(line)
                continue
        new_cols = cols[:insert_at] + [etc, info, hand] + cols[insert_at:]
        out.append("\t".join(new_cols))
    return "\n".join(out) + ("\n" if text.endswith("\n") else "")


def main() -> None:
    for path in PATHS:
        if not path.exists():
            print(f"skip missing {path}", file=sys.stderr)
            continue
        raw = path.read_text(encoding="utf-8")
        migrated = migrate(raw)
        path.write_text(migrated, encoding="utf-8")
        print(f"updated {path}")


if __name__ == "__main__":
    main()