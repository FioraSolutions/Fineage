#!/usr/bin/env python3
"""Rebuild ue2-world-texture-flags.tsv from Shader props, ue2-texture-masked, and retail utx dumps."""
from __future__ import annotations

import json
import re
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
RES = REPO / "l2-unity/Assets/Resources"
OUT = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/ue2-world-texture-flags.tsv"
MASKED = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/ue2-texture-masked.tsv"
UTX_DUMP_DIR = REPO / "l2-unity/docs/interlude-ref/packages/run8-utx-dumps"
PROPS_SUFFIX = ".props.txt"
TWO_SIDED = re.compile(r"^TwoSided\s*=\s*(true|false)", re.MULTILINE)


def masked_set() -> set[tuple[str, str]]:
    out: set[tuple[str, str]] = set()
    if not MASKED.is_file():
        return out
    for line in MASKED.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        pkg, tex = line.split("\t", 1)
        out.add((pkg.lower(), tex.lower()))
    return out


def merge_utx_texture_surface_flags(
    by_key: dict[tuple[str, str], tuple[bool, bool, bool]],
) -> int:
    """Retail Texture.bMasked / bAlphaTexture / bTwoSided from ExportPackageProperties JSON dumps.

    Values from dumps replace any prior row for the same (package, texture) — never OR-merge,
  so a corrected dump can clear stale flags.
    """
    if not UTX_DUMP_DIR.is_dir():
        return 0
    merged = 0
    for path in sorted(UTX_DUMP_DIR.glob("*.json")):
        try:
            data = json.loads(path.read_text(encoding="utf-8"))
        except json.JSONDecodeError as exc:
            print(
                f"ERROR: corrupt utx dump JSON {path}: {exc}",
                file=sys.stderr,
            )
            raise SystemExit(1)
        tool = (data.get("tool") or "").strip()
        if tool.endswith("bootstrap_oren_hev_t_texture_flags.py"):
            print(f"ERROR: refusing hand-authored bootstrap dump {path}", file=sys.stderr)
            raise SystemExit(1)
        pkg = (data.get("package") or path.stem).lower()
        for exp in data.get("exports", []):
            if exp.get("class") != "Texture":
                continue
            name = (exp.get("name") or "").strip().lower()
            if not name:
                continue
            props = {
                p["name"]: p.get("value")
                for p in exp.get("properties", [])
                if isinstance(p, dict) and "name" in p
            }
            bm = bool(props.get("bMasked"))
            ba = bool(props.get("bAlphaTexture"))
            two = bool(props.get("bTwoSided"))
            key = (pkg, name)
            by_key[key] = (bm, ba, two)
            if bm or ba or two:
                merged += 1
    return merged


def rows() -> list[str]:
    masked = masked_set()
    by_key: dict[tuple[str, str], tuple[bool, bool, bool]] = {}
    for root_name, prefix in (("Textures", "Data/Textures"), ("SysTextures", "Data/SysTextures")):
        base = RES / prefix
        if not base.is_dir():
            continue
        for path in base.rglob(f"*{PROPS_SUFFIX}"):
            rel = path.relative_to(base)
            if len(rel.parts) < 3:
                continue
            package = rel.parts[0]
            if rel.parts[1] not in ("Shader", "Materials"):
                continue
            name = path.name[: -len(PROPS_SUFFIX)]
            text = path.read_text(encoding="utf-8", errors="replace")
            m = TWO_SIDED.search(text)
            if not m:
                continue
            two = m.group(1) == "true"
            key = (package.lower(), name.lower())
            bm = key in masked
            prev = by_key.get(key, (False, False, False))
            by_key[key] = (bm or prev[0], prev[1], two)
    manual = (
        ("LineageMonstersTex", "fox_t00", False, True),
        ("LineageMonstersTex", "keltir_t00", True, True),
    )
    for pkg, tex, bm, two in manual:
        key = (pkg.lower(), tex.lower())
        by_key.setdefault(key, (bm, False, two))
    for monster_pkg in ("LineageMonstersTex", "LineageMonstersTex2", "LineageMonstersTex3"):
        tex_root = RES / "Data/SysTextures" / monster_pkg
        if not tex_root.is_dir():
            continue
        for png in tex_root.glob("*.png"):
            key = (monster_pkg.lower(), png.stem.lower())
            if key in by_key:
                continue
            by_key[key] = (key in masked, False, False)
    merge_utx_texture_surface_flags(by_key)
    for pkg_l, tex_l in masked:
        key = (pkg_l, tex_l)
        _bm, ba, two = by_key.get(key, (False, False, False))
        by_key[key] = (True, ba, two)
    lines = ["package\ttexture\tbMasked\tbAlphaTexture\tbTwoSided"]
    for (pkg, tex), (bm, ba, two) in sorted(by_key.items()):
        lines.append(
            f"{pkg}\t{tex}\t{1 if bm else 0}\t{1 if ba else 0}\t{1 if two else 0}"
        )
    return lines


def main() -> int:
    out_lines = rows()
    text = "\n".join(out_lines) + "\n"
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text(text, encoding="utf-8")
    print(f"wrote {OUT} ({len(out_lines) - 1} rows)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())