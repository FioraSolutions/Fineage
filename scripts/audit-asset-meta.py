#!/usr/bin/env python3
"""Summarize and verify l2-unity .meta import settings (#2418 phase 1).

Uses ImportPolicy/asset-import-rules.json via scripts/lib/asset_import_policy.py.
"""

from __future__ import annotations

import argparse
import json
import re
import sys
from collections import Counter, defaultdict
from pathlib import Path

_REPO = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(_REPO / "scripts" / "lib"))

from asset_import_policy import (  # noqa: E402
    AUDIO_EXTENSIONS,
    L2_UNITY,
    MODEL_EXTENSIONS,
    TEXTURE_EXTENSIONS,
    build_audio_expectation,
    build_texture_expectation,
    in_mesh_scope,
    in_texture_scope,
    iter_policy_audio_paths,
    iter_policy_mesh_paths,
    iter_policy_texture_paths,
    load_rules,
    mesh_readable_expectation,
    posix_path,
    read_audio_meta_values,
    read_mesh_meta_readable,
    read_texture_meta_values,
    texture_meta_matches,
    audio_meta_matches,
    mesh_meta_matches,
)

AUDIO_LOAD_NAMES = {0: "DecompressOnLoad", 1: "CompressedInMemory", 2: "Streaming"}


def _scan_raw_metas() -> dict[str, int]:
    assets = L2_UNITY / "Assets"
    stats = {
        "texture_readable": 0,
        "texture_total": 0,
        "mesh_readable": 0,
        "mesh_total": 0,
        "audio_force_mono": 0,
        "audio_total": 0,
        "audio_streaming": 0,
        "audio_compressed_mem": 0,
        "audio_decompress": 0,
        "texture_mip_off_ui_guess": 0,
        "texture_mip_on_world_guess": 0,
    }
    for meta in assets.rglob("*.meta"):
        text = meta.read_text(encoding="utf-8", errors="replace")
        if "TextureImporter:" in text:
            stats["texture_total"] += 1
            if re.search(r"^  isReadable: 1\s*$", text, re.M):
                stats["texture_readable"] += 1
            rel = str(meta.relative_to(L2_UNITY)).replace(".meta", "")
            mip = re.search(r"^    enableMipMap: (\d+)\s*$", text, re.M)
            tt = re.search(r"^  textureType: (\d+)\s*$", text, re.M)
            if mip and int(mip.group(1)) == 1 and (
                "/UI/" in rel or "/Icon/" in rel or "/Clock/" in rel or (tt and int(tt.group(1)) in (8, 2))
            ):
                stats["texture_mip_off_ui_guess"] += 1
            if mip and int(mip.group(1)) == 0 and tt and int(tt.group(1)) in (0, 1):
                stats["texture_mip_on_world_guess"] += 1
        if "ModelImporter:" in text:
            stats["mesh_total"] += 1
            if read_mesh_meta_readable(text) == 1:
                stats["mesh_readable"] += 1
        if "AudioImporter:" in text:
            stats["audio_total"] += 1
            vals = read_audio_meta_values(text)
            lt = vals.get("loadType")
            if lt == 2:
                stats["audio_streaming"] += 1
            elif lt == 1:
                stats["audio_compressed_mem"] += 1
            elif lt == 0:
                stats["audio_decompress"] += 1
            if vals.get("forceToMono") == 1:
                stats["audio_force_mono"] += 1
    return stats


def _policy_summary(rules: dict) -> dict:
    texture_by_rule: Counter[str] = Counter()
    audio_by_rule: Counter[str] = Counter()
    mesh_allow_reasons: dict[str, int] = defaultdict(int)
    mesh_readable = 0
    mesh_non_readable = 0
    texture_drift = 0
    audio_drift = 0
    mesh_drift = 0

    for asset in iter_policy_texture_paths():
        rel = posix_path(asset)
        if rel.endswith(".asset"):
            continue
        meta = asset.with_suffix(asset.suffix + ".meta")
        if not meta.is_file():
            continue
        expectation = build_texture_expectation(rel, rules, asset)
        if expectation is None:
            continue
        texture_by_rule[expectation.rule_id] += 1
        text = meta.read_text(encoding="utf-8")
        if not texture_meta_matches(text, expectation):
            texture_drift += 1

    for audio in iter_policy_audio_paths():
        rel = posix_path(audio)
        meta = audio.with_suffix(audio.suffix + ".meta")
        if not meta.is_file():
            continue
        expectation = build_audio_expectation(rel, rules, audio)
        audio_by_rule[expectation.rule_id] += 1
        text = meta.read_text(encoding="utf-8")
        if not audio_meta_matches(text, expectation):
            audio_drift += 1

    for mesh in iter_policy_mesh_paths():
        rel = posix_path(mesh)
        meta = mesh.with_suffix(mesh.suffix + ".meta")
        if not meta.is_file():
            continue
        expectation = mesh_readable_expectation(rel, rules)
        if expectation is None:
            continue
        if expectation.readable:
            mesh_readable += 1
            key = expectation.allow_reason or "allowlist"
            mesh_allow_reasons[key] += 1
        else:
            mesh_non_readable += 1
        text = meta.read_text(encoding="utf-8")
        if not mesh_meta_matches(text, expectation):
            mesh_drift += 1

    return {
        "textureByRule": dict(texture_by_rule),
        "audioByRule": dict(audio_by_rule),
        "meshReadableAllowlisted": mesh_readable,
        "meshReadableDefaultOff": mesh_non_readable,
        "meshAllowReasons": dict(mesh_allow_reasons),
        "drift": {
            "texture": texture_drift,
            "audio": audio_drift,
            "mesh": mesh_drift,
        },
    }


def summary_text(raw: dict, policy: dict, rules: dict) -> str:
    lines = [
        "=== Asset .meta audit (#2418 phase 1) ===",
        "",
        "Textures (raw scan under Assets/):",
        f"  total TextureImporter metas: {raw['texture_total']}",
        f"  isReadable: 1 (CPU copy):    {raw['texture_readable']}",
        f"  UI-ish enableMipMap: 1 (heuristic): {raw['texture_mip_off_ui_guess']}",
        "",
        "Meshes (raw scan):",
        f"  total ModelImporter metas:   {raw['mesh_total']}",
        f"  isReadable: 1:              {raw['mesh_readable']}",
        "",
        "Audio (raw scan):",
        f"  total AudioImporter metas: {raw['audio_total']}",
        f"  loadType Streaming (2):    {raw['audio_streaming']}",
        f"  loadType CompressedInMem:  {raw['audio_compressed_mem']}",
        f"  loadType DecompressOnLoad: {raw['audio_decompress']}",
        f"  forceToMono: 1:           {raw['audio_force_mono']}",
        "",
        "Import policy coverage:",
        f"  governed textures: {sum(policy['textureByRule'].values())}",
        f"  governed audio:    {sum(policy['audioByRule'].values())}",
        f"  mesh readable allowlist: {policy['meshReadableAllowlisted']}",
        f"  mesh readable off:       {policy['meshReadableDefaultOff']}",
        "",
        "Mesh Read/Write allowlist reasons:",
    ]
    for reason, count in sorted(policy["meshAllowReasons"].items(), key=lambda item: (-item[1], item[0])):
        lines.append(f"  [{count}] {reason}")
    embedded = rules.get("requiredReadableAssets") or []
    if embedded:
        lines.append("")
        lines.append("Other required readable assets (rules JSON):")
        for entry in embedded:
            lines.append(f"  - {entry['assetPath']}: {entry.get('reason', '')}")
    lines.extend(
        [
            "",
            "Policy drift (should be 0 after --apply):",
            f"  textures: {policy['drift']['texture']}",
            f"  audio:    {policy['drift']['audio']}",
            f"  meshes:   {policy['drift']['mesh']}",
        ]
    )
    return "\n".join(lines) + "\n"


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--check",
        action="store_true",
        help="Exit 1 when import-policy drift remains",
    )
    parser.add_argument(
        "--summary",
        action="store_true",
        help="Print human-readable summary (default when no other mode)",
    )
    parser.add_argument("--json", metavar="PATH", help="Write machine-readable report JSON")
    args = parser.parse_args()

    rules = load_rules()
    raw = _scan_raw_metas()
    policy = _policy_summary(rules)

    if args.json:
        Path(args.json).write_text(
            json.dumps({"raw": raw, "policy": policy}, indent=2, sort_keys=True) + "\n",
            encoding="utf-8",
        )

    if args.summary or not args.check:
        print(summary_text(raw, policy, rules), end="")

    drift_total = sum(policy["drift"].values())
    if args.check and drift_total:
        print(f"audit-asset-meta: {drift_total} policy drift(s)", file=sys.stderr)
        return 1

    if args.check:
        print("audit-asset-meta OK: no import-policy drift")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())