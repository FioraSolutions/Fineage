#!/usr/bin/env python3
"""Build Resources Data/Meta/InterludeTextureExportIndex.tsv from interlude-ref exports."""
from __future__ import annotations

import argparse
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
DEFAULT_TSV = REPO / "l2-unity/docs/interlude-ref/packages/exports.part03.tsv"
DEFAULT_OUT = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/InterludeTextureExportIndex.tsv"


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--exports", type=Path, default=DEFAULT_TSV)
    ap.add_argument("--out", type=Path, default=DEFAULT_OUT)
    args = ap.parse_args()
    if not args.exports.is_file():
        raise SystemExit(f"missing {args.exports}")
    rows: list[tuple[str, str, str]] = []
    for line in args.exports.read_text(encoding="utf-8").splitlines():
        cells = line.split("\t")
        if len(cells) < 7:
            continue
        kind, archive, _ext, _ci, _ei, object_name, class_name = cells[:7]
        if class_name != "Texture":
            continue
        folder = kind.lower()
        stem = Path(archive).stem
        storage = stem if folder == "textures" else stem
        if folder == "system" and archive.endswith(".u"):
            storage = stem
        rows.append((storage, object_name, archive))
    rows.sort(key=lambda r: (r[1].lower(), r[0].lower()))
    args.out.parent.mkdir(parents=True, exist_ok=True)
    with args.out.open("w", encoding="utf-8") as out:
        out.write("storage_package\tobject_name\tsource_archive\n")
        for storage, name, source in rows:
            out.write(f"{storage}\t{name}\t{source}\n")
    print(f"wrote {len(rows)} texture exports to {args.out}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())