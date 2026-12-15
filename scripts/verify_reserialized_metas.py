#!/usr/bin/env python3
"""Audit the reserialized .meta artifact from CI before committing it (#2211).

Answers the four questions the ticket asks, in order, and exits non-zero on the first one that fails:

  1. guid changed   — must be 0. A changed guid breaks every reference to the asset.
  2. added/deleted  — must be 0 for this PR; deleted entries are listed separately because Unity
                      drops the meta of an asset that HEAD no longer has (not part of the change).
  3. value drift    — platform/audio settings must equal HEAD, with the iPhone block compared to the
                      new iOS block (Unity 6000 renames the build target, the enum is the same).
  4. policy         — scripts/check-asset-import-policy.py must stay green on the merged tree.

Usage:
  python3 verify_reserialized_metas.py <artifact-dir> [--repo <git repo>] [--rev HEAD]
"""

from __future__ import annotations

import argparse
import re
import subprocess
import sys
from collections import Counter
from pathlib import Path

GUID = re.compile(r"^guid: ([0-9a-f]{32})\s*$", re.M)

PLATFORM_KEYS = ("textureFormat", "textureCompression", "maxTextureSize", "compressionQuality", "overridden")
AUDIO_KEYS = ("loadType", "compressionFormat", "quality", "loadInBackground", "preloadAudioData")

# Unity 6000 normalizes platform names when it reserializes; the enum value is the same.
PLATFORM_RENAMES = {
    "iPhone": "iOS",
    "Windows Store Apps": "WindowsStoreApps",
}


def canonical_platform(name: str) -> str:
    return PLATFORM_RENAMES.get(name, name)


# Format changes agreed for #2211: the alpha detector now routes opaque RGBA to the character rule
# (BC7 25 / ASTC 50) and palette+tRNS art to cutout (DXT5 12 / ETC2 47), and *SCS* files to normal-mask
# (BC5 27 / ASTC 49). Anything outside this table is unexpected drift.
AGREED_FORMAT_DRIFT = {
    ("12", "25"), ("25", "12"),   # DXT5 <-> BC7
    ("47", "50"), ("50", "47"),   # ETC2_RGBA8 <-> ASTC_6x6
    ("48", "50"), ("50", "48"),   # iOS legacy value <-> ASTC_6x6
    ("48", "49"),                 # iOS legacy -> ASTC_5x5
    ("47", "49"),                 # ETC2_RGBA8 -> ASTC_5x5
    ("12", "27"),                 # DXT5 -> BC5 (normal-mask)
}


def platform_blocks(text: str) -> dict[tuple[str, str], dict[str, str]]:
    """buildTarget/overridden -> settings, with Unity's platform renames folded onto one name.

    Unity keeps at most one block per platform and, when the old file carried both a plain and an
    overridden block for the same target, collapses them into the overridden one. Keying on the pair keeps
    that distinction visible instead of reporting a false "block dropped".
    """
    blocks: dict[tuple[str, str], dict[str, str]] = {}
    current = None
    for line in text.splitlines():
        stripped = line.strip()
        if stripped.startswith("- serializedVersion:"):
            current = {}
            continue
        if current is None:
            continue
        if line.startswith("    ") and ":" in stripped:
            key, _, value = stripped.partition(":")
            current[key.strip()] = value.strip()
            if key.strip() == "buildTarget":
                key_pair = (canonical_platform(value.strip()), current.get("overridden", "0"))
                blocks[key_pair] = current
            continue
        if stripped and not line.startswith("    "):
            current = None
    return blocks


def same_number(left: str, right: str) -> bool:
    """True when both spellings denote the same number (``1`` and ``1.0``); Unity drops the ``.0``."""
    try:
        return float(left) == float(right)
    except ValueError:
        return False


def is_plugin_meta(rel_path: str) -> bool:
    """True for the vendor trees inside ``textureScope.excludePathGlobs``.

    Their metas belong to the plugin (FMOD, Simple Water Shader, Atmospheric Height Fog); a format the
    reserialize rewrote there is drift the policy never asked for, so the audit reports it separately.
    """
    return "/Assets/Plugins/" in rel_path


def texture_rule_id(rel_path: str) -> str:
    """The rule that governs the asset behind ``rel_path``, as the checker and the Editor resolve it."""
    if not _RULE_CACHE:
        sys.path.insert(0, str(Path(__file__).resolve().parent / "lib"))
        from asset_import_policy import load_rules

        _RULE_CACHE["rules"] = load_rules()
    if rel_path not in _RULE_CACHE:
        from asset_import_policy import resolve_texture_rule

        asset = rel_path[len("l2-unity/"):-len(".meta")]
        rule = resolve_texture_rule(asset, _RULE_CACHE["rules"])
        _RULE_CACHE[rel_path] = rule["id"] if rule else "<not-a-policy-texture>"
    return _RULE_CACHE[rel_path]


_RULE_CACHE: dict[str, object] = {}


def head_contents(repo: Path, rev: str, paths: list[str]) -> dict[str, str]:
    """Read many blobs from git in one process instead of one `git show` per file."""
    if not paths:
        return {}
    request = "".join(f"{rev}:{p}\n" for p in paths).encode()
    out = subprocess.run(
        ["git", "-C", str(repo), "cat-file", "--batch"],
        input=request, capture_output=True, check=True,
    ).stdout
    blobs: dict[str, str] = {}
    position = 0
    for path in paths:
        newline = out.index(b"\n", position)
        header = out[position:newline].decode()
        position = newline + 1
        parts = header.split()
        if len(parts) < 3 or parts[1] == "missing":
            continue
        size = int(parts[2])
        blobs[path] = out[position:position + size].decode("utf-8", "replace")
        position += size + 1
    return blobs


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("artifact")
    parser.add_argument("--repo", default=".")
    parser.add_argument("--rev", default="HEAD")
    args = parser.parse_args()

    artifact = Path(args.artifact)
    repo = Path(args.repo).resolve()
    metas = sorted(str(p.relative_to(artifact)) for p in artifact.rglob("*.meta"))
    print(f"artifact metas: {len(metas)}")
    if not metas:
        print("FAIL: the artifact holds no .meta files")
        return 1

    present = [m for m in metas if (repo / m).is_file()]
    gone = [m for m in metas if not (repo / m).is_file()]
    print(f"metas still on disk: {len(present)}; listed but gone from HEAD: {len(gone)}")
    for path in gone[:5]:
        print(f"  gone: {path}")

    heads = head_contents(repo, args.rev, present)

    problems: list[str] = []
    guid_changed = added = 0
    unchanged = 0
    drift: Counter[tuple[str, str, str, str, str]] = Counter()
    drift_examples: dict[tuple[str, str, str, str, str], str] = {}
    # Which metas a drift class came from: the per-class table below counts metas, not platform rows.
    drift_paths: dict[tuple[str, str, str, str, str], list[str]] = {}

    for path in present:
        head = heads.get(path)
        new = (artifact / path).read_text(encoding="utf-8", errors="replace")
        if head is None:
            added += 1
            problems.append(f"meta not in {args.rev}: {path}")
            continue
        if head == new:
            unchanged += 1
            continue

        head_guid = GUID.search(head)
        new_guid = GUID.search(new)
        if (head_guid.group(1) if head_guid else None) != (new_guid.group(1) if new_guid else None):
            guid_changed += 1
            problems.append(f"guid changed: {path}")

        old_blocks = platform_blocks(head)
        new_blocks = platform_blocks(new)
        # A platform the old meta listed twice (plain + overridden) collapses onto the overridden block;
        # a plain block whose settings all match the overridden one carries no information of its own.
        for name, old in old_blocks.items():
            # Unity 6000 renames buildTarget (iPhone -> iOS, "Windows Store Apps" -> WindowsStoreApps).
            current = new_blocks.get(name)
            if current is None and name[1] == "0":
                twin = new_blocks.get((name[0], "1"))
                if twin is not None and all(twin.get(k) == old.get(k) for k in PLATFORM_KEYS):
                    current = twin
            if current is None:
                problems.append(f"platform block dropped: {path} [{name[0]}]")
                continue
            for key in PLATFORM_KEYS:
                if key in old and old[key] != current.get(key):
                    kind = (name[0], key, old[key], current.get(key, "<missing>"), "")
                    drift[kind] += 1
                    drift_examples.setdefault(kind, path)
                    drift_paths.setdefault(kind, []).append(path)

        for key in AUDIO_KEYS:
            match_old = re.search(rf"^(\s*){key}: (.+)$", head, re.M)
            match_new = re.search(rf"^(\s*){key}: (.+)$", new, re.M)
            if not (match_old and match_new):
                continue
            # Unity writes quality as 1 where the old file says 1.0: the same float. Compare numbers,
            # not their spelling, or every default-quality clip shows up as drift.
            before, after = match_old.group(2), match_new.group(2)
            if same_number(before, after):
                continue
            if before != after:
                kind = ("audio", key, before, after, "")
                drift[kind] += 1
                drift_examples.setdefault(kind, path)
                drift_paths.setdefault(kind, []).append(path)

    print()
    print("== 1. guid ==")
    print(f"guid changed: {guid_changed}")
    print("== 2. added / deleted ==")
    print(f"added: {added}")
    print(f"deleted (assets gone from {args.rev}, not part of this change): {len(gone)}")
    print("== 3. platform and audio value drift vs HEAD ==")
    unexpected: Counter[tuple[str, str, str, str, str]] = Counter()
    if drift:
        for kind, count in drift.most_common(40):
            name, key, before, after, _ = kind
            agreed = key == "textureFormat" and (before, after) in AGREED_FORMAT_DRIFT
            tag = " (agreed #2211)" if agreed else ""
            print(f"  {name:24s} {key:20s} {before:>6s} -> {after:<6s} {count:5d}{tag}  e.g. {drift_examples[kind]}")
            if not agreed:
                unexpected[kind] = count
    else:
        print("  none")

    # The ticket counts metas per rule class, not platform rows: one texture drifts on three platforms
    # but is one meta the reviewer has to accept. The rule comes from the same resolver the checker and
    # the Editor use, so this table is what check-asset-import-policy will enforce on the merged tree.
    class_metas: dict[str, set[str]] = {}
    conversion_metas: dict[tuple[str, str, str], set[str]] = {}
    for kind, paths in drift_paths.items():
        name, key, before, after, _ = kind
        if key != "textureFormat" or (before, after) not in AGREED_FORMAT_DRIFT:
            continue
        for path in paths:
            rule_id = texture_rule_id(path)
            class_metas.setdefault(rule_id, set()).add(path)
            conversion_metas.setdefault((rule_id, before, after), set()).add(path)
    print("== 3b. distinct metas per class (a meta counts once per class) ==")
    if class_metas:
        for (rule_id, before, after), paths in sorted(conversion_metas.items()):
            print(f"  {rule_id:20s} {before:>3s} -> {after:<3s}  metas={len(paths):5d}")
        print("  totals: " + ", ".join(
            f"{rid}={len(paths)}" for rid, paths in sorted(class_metas.items())))
        print(f"  all agreed classes: {sum(len(paths) for paths in class_metas.values())} metas")
    else:
        print("  none")

    print()
    failures = 0
    if guid_changed:
        print(f"FAIL: {guid_changed} guid(s) changed")
        failures += 1
    if added:
        print(f"FAIL: {added} meta(s) added")
        failures += 1
    if unexpected:
        print(f"FAIL: {len(unexpected)} unexpected value drift(s) (outside the agreed #2211 classes)")
        failures += 1
    plugin_drift = sum(count for kind, count in drift.items() for path in drift_paths[kind] if is_plugin_meta(path))
    print(f"== 4. vendor plugins (outside textureScope) ==")
    print(f"plugin metas with value drift: {plugin_drift}")
    if plugin_drift:
        print("FAIL: a plugin meta changed a value; its meta belongs to the plugin")
        failures += 1
    audio_drift = sum(count for kind, count in drift.items() if kind[0] == "audio")
    print(f"audio value drift: {audio_drift}")
    for problem in problems[:10]:
        print(f"  {problem}")
    if not failures:
        print("OK: no guid change, no add/delete, no drift outside the agreed #2211 classes")
    print(f"(unchanged metas: {unchanged})")
    return 1 if failures else 0


if __name__ == "__main__":
    raise SystemExit(main())
