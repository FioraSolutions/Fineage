#!/usr/bin/env python3
"""CI guard for Interlude inClient map tiles vs TileStreamingManifest (Refs #1842 PR B).

- StreamingAssets client map catalog must match Docs/INTERLUDE_TILE_MANIFEST.json (inClient).
- Every TileStreamingManifest tile must have a shipped prefab under Resources/Data/Maps.
- inClient tiles not in the manifest are allowed only while listed in the shrink-only pending baseline
  (pending Mac bake in PR A).
"""
from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[1]
MANIFEST = REPO / "Docs/INTERLUDE_TILE_MANIFEST.json"
STREAMING_MANIFEST = REPO / "l2-unity/Assets/Resources/Settings/TileStreamingManifest.asset"
CLIENT_CATALOG = REPO / "l2-unity/Assets/StreamingAssets/Data/Map/interlude-client-map-tiles.json"
DEFAULT_BASELINE = REPO / "scripts/inclient-tiles-pending-streaming-baseline.txt"
MAP_TILE_ID = re.compile(r"^\d{2}_\d{2}$")
STREAMING_ID = re.compile(r"^\s+-\s+(\d{2}_\d{2})\s*$", re.MULTILINE)


def in_client_ids() -> set[str]:
    data = json.loads(MANIFEST.read_text(encoding="utf-8"))
    return {t["id"] for t in data["tiles"] if t.get("inClient")}


def streaming_manifest_ids() -> set[str]:
    text = STREAMING_MANIFEST.read_text(encoding="utf-8")
    return set(STREAMING_ID.findall(text))


def load_baseline(path: Path) -> set[str]:
    if not path.is_file():
        raise FileNotFoundError(f"baseline missing: {path}")
    out: set[str] = set()
    for raw in path.read_text(encoding="utf-8").splitlines():
        line = raw.strip()
        if not line or line.startswith("#"):
            continue
        if not MAP_TILE_ID.match(line):
            raise ValueError(f"baseline line is not a map tile id: {line!r}")
        out.add(line)
    return out


def prefab_path(tile: str) -> Path:
    return REPO / "l2-unity/Assets/Resources/Data/Maps" / tile / f"{tile}.prefab"


def write_client_catalog() -> None:
    tiles = sorted(in_client_ids())
    payload = {"schemaVersion": "1", "tiles": tiles}
    CLIENT_CATALOG.parent.mkdir(parents=True, exist_ok=True)
    CLIENT_CATALOG.write_text(json.dumps(payload, indent=2) + "\n", encoding="utf-8")
    print(f"wrote {CLIENT_CATALOG.relative_to(REPO)} ({len(tiles)} tiles)")


def check(baseline_path: Path) -> list[str]:
    errors: list[str] = []
    in_client = in_client_ids()
    streaming = streaming_manifest_ids()
    pending = sorted(in_client - streaming)
    baseline = load_baseline(baseline_path)

    if CLIENT_CATALOG.is_file():
        cat = json.loads(CLIENT_CATALOG.read_text(encoding="utf-8"))
        cat_ids = set(cat.get("tiles") or [])
        if cat_ids != in_client:
            only_manifest = sorted(in_client - cat_ids)
            only_catalog = sorted(cat_ids - in_client)
            if only_manifest:
                errors.append(
                    "interlude-client-map-tiles.json missing inClient tiles from "
                    f"{MANIFEST.relative_to(REPO)}: " + ", ".join(only_manifest[:12])
                    + (" ..." if len(only_manifest) > 12 else "")
                    + f" (run {Path(__file__).name} --write-client-catalog)"
                )
            if only_catalog:
                errors.append(
                    "interlude-client-map-tiles.json has tiles not marked inClient: "
                    + ", ".join(only_catalog[:12])
                    + (" ..." if len(only_catalog) > 12 else "")
                )
    else:
        errors.append(
            f"client catalog missing: {CLIENT_CATALOG.relative_to(REPO)} "
            f"(run {Path(__file__).name} --write-client-catalog)"
        )

    for tile in sorted(streaming):
        prefab = prefab_path(tile)
        if not prefab.is_file():
            errors.append(
                f"{tile} is in TileStreamingManifest but prefab missing: "
                f"{prefab.relative_to(REPO)}"
            )

    pending_set = set(pending)
    orphans = sorted(pending_set - baseline)
    if orphans:
        errors.append(
            "inClient tile(s) missing from TileStreamingManifest and shrink-only baseline "
            "(bake on Mac / PR A or list only shrinks): "
            + ", ".join(orphans[:20])
            + (" ..." if len(orphans) > 20 else "")
        )

    extra = sorted(baseline - pending_set)
    for tile in extra:
        if tile in streaming:
            errors.append(
                f"baseline lists {tile} but tile is now in TileStreamingManifest — "
                f"remove its line from {baseline_path.relative_to(REPO)}"
            )
        else:
            errors.append(
                f"baseline lists {tile} but tile is no longer an inClient/manifest gap — "
                f"remove its line from {baseline_path.relative_to(REPO)}"
            )

    for tile in sorted(baseline):
        if tile not in in_client:
            errors.append(
                f"baseline lists {tile} which is not inClient in {MANIFEST.relative_to(REPO)}"
            )

    return errors


def self_test() -> None:
    ids = in_client_ids()
    assert len(ids) >= 150, "expected full Interlude client map grid"
    assert "19_20" in ids
    stream = streaming_manifest_ids()
    assert stream, "TileStreamingManifest must list shipped tiles"
    bl = load_baseline(DEFAULT_BASELINE)
    assert bl, "pending baseline must not be empty until bake backlog clears"


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--baseline", type=Path, default=DEFAULT_BASELINE)
    parser.add_argument("--check", action="store_true")
    parser.add_argument("--write-client-catalog", action="store_true")
    parser.add_argument("--self-test", action="store_true")
    args = parser.parse_args()

    if args.self_test:
        self_test()
        print("ok")
        return 0
    if args.write_client_catalog:
        write_client_catalog()
        return 0
    if not args.check:
        parser.error("pass --check, --write-client-catalog, or --self-test")

    errors = check(args.baseline)
    if errors:
        for line in errors:
            print(line, file=sys.stderr)
        return 1
    print(f"ok inClient={len(in_client_ids())} streaming={len(streaming_manifest_ids())}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())