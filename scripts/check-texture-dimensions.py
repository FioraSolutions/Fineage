#!/usr/bin/env python3
"""CI guard: committed texture sources must match ImportPolicy maxTextureSize and file budget.

Source PNG/TGA dimensions can exceed Unity .meta maxTextureSize while still importing;
that bloats the repo and breaks umodel→import flows (Valakas / boss .utx, #2418).
This checks pixels on disk, not only YAML.

  python3 scripts/check-texture-dimensions.py
  python3 scripts/check-texture-dimensions.py --self-test
"""
from __future__ import annotations

import argparse
import sys
import tempfile
from pathlib import Path

_REPO = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(_REPO / "scripts" / "lib"))

from asset_import_policy import (  # noqa: E402
    L2_UNITY,
    iter_policy_texture_paths,
    load_rules,
    posix_path,
    resolve_texture_rule,
)
from texture_export_optimize import DEFAULT_MAX_FILE_BYTES, image_dimensions  # noqa: E402

# ui-map allows 4096; sky/effects default 2048 via rules.
ALLOWLIST_PATH = _REPO / "scripts" / "texture-dimension-allowlist.txt"


def max_edge_for_asset(rel: str, rules: dict) -> int:
    rule = resolve_texture_rule(rel, rules, L2_UNITY / rel)
    if rule is None:
        return 2048
    platforms = rule.get("platforms") or []
    for plat in platforms:
        if plat.get("name") == "Standalone":
            return int(plat.get("maxTextureSize", 2048))
    if platforms:
        return int(platforms[0].get("maxTextureSize", 2048))
    return 2048


def load_allowlist() -> set[str]:
    if not ALLOWLIST_PATH.is_file():
        return set()
    return {
        line.split("#", 1)[0].strip()
        for line in ALLOWLIST_PATH.read_text(encoding="utf-8").splitlines()
        if line.strip() and not line.strip().startswith("#")
    }


def check_tree(*, max_file_bytes: int = DEFAULT_MAX_FILE_BYTES) -> list[str]:
    rules = load_rules()
    allow = load_allowlist()
    errors: list[str] = []
    for asset in iter_policy_texture_paths():
        rel = posix_path(asset)
        if rel in allow:
            continue
        dims = image_dimensions(asset)
        if dims is None:
            continue
        limit = max_edge_for_asset(rel, rules)
        long_edge = max(dims)
        if long_edge > limit:
            errors.append(f"{rel}: {dims[0]}x{dims[1]} max edge {long_edge} > policy {limit}")
        size_b = asset.stat().st_size
        if size_b > max_file_bytes:
            mib = size_b / (1024 * 1024)
            cap = max_file_bytes / (1024 * 1024)
            errors.append(f"{rel}: file {mib:.1f} MiB > budget {cap:.0f} MiB")
    return errors


def self_test() -> int:
    rules = load_rules()
    assert max_edge_for_asset("Assets/Resources/Data/UI/Map/WorldMap.png", rules) == 4096
    assert max_edge_for_asset("Assets/Resources/Data/SysTextures/LineageMonstersTex/orc_t00.png", rules) == 2048

    from PIL import Image  # noqa: PLC0415

    with tempfile.TemporaryDirectory() as tmp:
        root = Path(tmp)
        big = root / "big.png"
        Image.new("RGBA", (3000, 100), (255, 0, 0, 255)).save(big)
        dims = image_dimensions(big)
        assert dims == (3000, 100)

    print("check-texture-dimensions self-test OK")
    return 0


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--self-test", action="store_true")
    ap.add_argument("--max-file-mib", type=float, default=DEFAULT_MAX_FILE_BYTES / (1024 * 1024))
    args = ap.parse_args()
    if args.self_test:
        return self_test()

    errors = check_tree(max_file_bytes=int(args.max_file_mib * 1024 * 1024))
    if errors:
        print(f"FAIL: {len(errors)} texture dimension/file violation(s)", file=sys.stderr)
        for err in errors[:40]:
            print(err, file=sys.stderr)
        if len(errors) > 40:
            print(f"... and {len(errors) - 40} more", file=sys.stderr)
        return 1
    print("check-texture-dimensions OK")
    return 0


if __name__ == "__main__":
    sys.exit(main())