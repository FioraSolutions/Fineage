#!/usr/bin/env python3
"""Verify embedded Mesh m_IsReadable inside .asset files (#2418 phase 2)."""

from __future__ import annotations

import argparse
import json
import sys
from collections import Counter
from pathlib import Path

_REPO = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(_REPO / "scripts" / "lib"))

from asset_import_policy import load_rules, posix_path  # noqa: E402
from embedded_mesh_readable import (  # noqa: E402
    apply_embedded_mesh_readable,
    asset_contains_mesh_document,
    embedded_mesh_asset_matches,
    embedded_mesh_readable_expectation,
    iter_embedded_mesh_policy_assets,
)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--apply", action="store_true", help="Rewrite governed Mesh documents in .asset files")
    parser.add_argument("--report", metavar="PATH", help="Write JSON summary")
    args = parser.parse_args()

    rules = load_rules()
    errors: list[str] = []
    by_rule: Counter[str] = Counter()
    touched = 0
    mesh_docs = 0

    for path in iter_embedded_mesh_policy_assets(rules):
        rel = posix_path(path.resolve())
        expectation = embedded_mesh_readable_expectation(rel, rules)
        if expectation is None:
            continue
        by_rule[expectation.rule_id] += 1
        try:
            text = path.read_text(encoding="utf-8")
        except UnicodeDecodeError:
            continue
        if not asset_contains_mesh_document(text):
            continue
        mesh_docs += 1
        if args.apply:
            updated = apply_embedded_mesh_readable(text, expectation.readable)
            if updated != text:
                path.write_text(updated, encoding="utf-8", newline="\n")
                touched += 1
        elif not embedded_mesh_asset_matches(text, expectation):
            errors.append(
                f"{rel}: embedded Mesh m_IsReadable drift (rule {expectation.rule_id}: "
                f"want {1 if expectation.readable else 0}; {expectation.reason})"
            )

    report = {
        "assetsInPolicy": sum(by_rule.values()),
        "assetsWithMeshDocument": mesh_docs,
        "byRule": dict(by_rule),
        "touched": touched,
        "errors": len(errors),
    }
    if args.report:
        Path(args.report).write_text(json.dumps(report, indent=2, sort_keys=True) + "\n", encoding="utf-8")

    if args.apply:
        print(json.dumps(report, indent=2, sort_keys=True))
        return 0

    if errors:
        print(f"embedded mesh readable: {len(errors)} mismatch(es)", file=sys.stderr)
        for line in errors[:30]:
            print(line, file=sys.stderr)
        if len(errors) > 30:
            print(f"... and {len(errors) - 30} more", file=sys.stderr)
        return 1

    print(
        "embedded mesh readable OK: "
        f"{report['assetsInPolicy']} governed .asset path(s), {mesh_docs} with Mesh document(s)"
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())