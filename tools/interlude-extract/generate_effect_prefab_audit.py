#!/usr/bin/env python3
"""Regenerate effect-prefab-audit.tsv from dev..HEAD effect-prefabs.txt diff."""
from __future__ import annotations

import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
INDEX = ROOT / "l2-unity" / "Assets" / "StreamingAssets" / "Data" / "Meta" / "SkillVisual" / "effect-prefabs.txt"
OUT = ROOT / "l2-unity" / "docs" / "interlude-ref" / "skills" / "effect-prefab-audit.tsv"

sys.path.insert(0, str(Path(__file__).resolve().parent))
import effect_prefab_resolver as resolver  # noqa: E402


def parse_index(text: str) -> dict[str, str]:
    rows: dict[str, str] = {}
    for line in text.splitlines():
        if not line.strip() or line.startswith("asset_key"):
            continue
        key, path = line.split("\t", 1)
        rows[key.strip()] = path.strip()
    return rows


def interlude_uc_payloads(paths: list[str]) -> dict[bytes, list[str]]:
    groups: dict[bytes, list[str]] = {}
    for path in paths:
        payload = resolver.read_interlude_uc_bytes(path)
        if payload is not None:
            groups.setdefault(payload, []).append(path)
    return groups


def describe(key: str, was: str, now: str, paths: list[str]) -> str:
    lowered = key.lower()
    if lowered == "wh_heal_ca":
        return "Non-Interlude wh_heal/ removed; Interlude wh_heal_v1012 for skill.wh.1012 (Braveheart 440)"
    if lowered == "e_u031_a":
        return "Checked: only viz_1255 has Interlude .uc (skill 1255); it_teleport_v1 duplicate has no lineageeffect Reference dump (unchanged index)"
    if lowered == "at_fatal_strike_ta":
        return "Identical .uc bytes in two folders; pinned in effect-prefab-canonical.tsv to at_fatal_strike_v190 (matches _ca/_cs)"
    override = resolver._canonical().get(lowered)
    if override and override == now:
        return f"Explicit canonical pin ({override})"

    was_interlude = bool(was and resolver.read_interlude_uc_bytes(was))
    payloads = interlude_uc_payloads(paths)
    if was and not was_interlude:
        return "Shortest-path folder lacked Interlude .uc; Interlude-backed package selected"

    preferred = resolver._manifest_folders().get(lowered, set()) | resolver._placement_folders().get(lowered, set())
    if preferred:
        return "Interlude .uc filter narrowed by interlude_vfx_manifest.json and/or skill-effect-placement.tsv folder stems"
    if len(payloads) == 1 and len(next(iter(payloads.values()))) > 1:
        return "Identical Interlude .uc across duplicate prefab folders; deterministic min(path length, path)"
    if len(payloads) > 1:
        return "Multiple Interlude .uc payloads among duplicates (would error without manifest/placement/canonical)"
    return "Interlude-backed .uc resolution (see effect_prefab_resolver.py)"


def main() -> int:
    old_text = subprocess.check_output(
        ["git", "show", "origin/dev:l2-unity/Assets/StreamingAssets/Data/Meta/SkillVisual/effect-prefabs.txt"],
        cwd=ROOT,
        text=True,
    )
    new = parse_index(INDEX.read_text(encoding="utf-8"))
    old = parse_index(old_text)
    scanned = resolver.scan_prefab_paths()

    lines = [
        "asset_key\tduplicate_count\twas_resources_path\tresolved_resources_path\tresolution",
    ]
    keys = sorted(set(new) | set(old))
    for key in keys:
        if old.get(key) == new.get(key):
            if key.lower() == "e_u031_a":
                paths = scanned.get(key.lower(), [])
                lines.append(
                    f"{key}\t{len(paths)}\t{old.get(key, '')}\t{new.get(key, '')}\t{describe(key, old.get(key, ''), new.get(key, ''), paths)}"
                )
            continue
        paths = scanned.get(key.lower(), [])
        lines.append(
            f"{key}\t{len(paths)}\t{old.get(key, '')}\t{new[key]}\t{describe(key, old.get(key, ''), new[key], paths)}"
        )

    OUT.write_text("\n".join(lines) + "\n", encoding="utf-8")
    print(f"wrote {len(lines) - 1} rows to {OUT.relative_to(ROOT)}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())