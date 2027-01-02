#!/usr/bin/env python3
"""Rebuild ue2-world-texture-flags.tsv from Shader props, ue2-texture-masked, and retail utx dumps."""
from __future__ import annotations

import json
import re
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
RES = REPO / "l2-unity/Assets/Resources"
OUT = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/ue2-world-texture-flags.tsv"
MASKED = REPO / "l2-unity/Assets/StreamingAssets/Data/Meta/Materials/ue2-texture-masked.tsv"
UTX_DUMP_DIRS = (
    REPO / "l2-unity/docs/interlude-ref/packages/run8-utx-dumps",
    REPO / "l2-unity/docs/interlude-ref/world",
)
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
    """Retail Texture.bMasked / bAlphaTexture / bTwoSided from ExportPackageProperties JSON dumps."""
    merged = 0
    seen_paths: set[Path] = set()
    for root in UTX_DUMP_DIRS:
        if not root.is_dir():
            continue
        for path in sorted(root.glob("*.json")):
            path = path.resolve()
            if path in seen_paths:
                continue
            seen_paths.add(path)
            try:
                data = json.loads(path.read_text(encoding="utf-8"))
            except json.JSONDecodeError:
                continue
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
                if not (bm or ba or two):
                    continue
                key = (pkg, name)
                old_bm, old_ba, old_two = by_key.get(key, (False, False, False))
                by_key[key] = (bm or old_bm, ba or old_ba, two or old_two)
                merged += 1
    return merged


def load_existing() -> dict[tuple[str, str], tuple[bool, bool, bool]]:
    by_key: dict[tuple[str, str], tuple[bool, bool, bool]] = {}
    if not OUT.is_file():
        return by_key
    for line in OUT.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        pkg, tex, bm, ba, two = line.split("\t")
        by_key[(pkg.lower(), tex.lower())] = (bm == "1", ba == "1", two == "1")
    return by_key


def rows() -> list[str]:
    masked = masked_set()
    by_key = load_existing()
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
            by_key[key] = (bm, False, two)
    # Plain LineageMonstersTex skins referenced without Shader props (npcgrp primary texture slots).
    manual = (
        ("LineageMonstersTex", "fox_t00", False, True),
        ("LineageMonstersTex", "keltir_t00", True, True),
    )
    for pkg, tex, bm, two in manual:
        key = (pkg.lower(), tex.lower())
        if key not in by_key:
            by_key[key] = (bm, False, two)
    for monster_pkg in ("LineageMonstersTex", "LineageMonstersTex2", "LineageMonstersTex3"):
        tex_root = RES / "Data/SysTextures" / monster_pkg
        if not tex_root.is_dir():
            continue
        for png in tex_root.glob("*.png"):
            key = (monster_pkg.lower(), png.stem.lower())
            if key in by_key:
                continue
            # Plain UE2 Texture exports without Shader props default to single-sided (#3117).
            by_key[key] = (key in masked, False, False)
    merged = merge_utx_texture_surface_flags(by_key)
    lines = ["package\ttexture\tbMasked\tbAlphaTexture\tbTwoSided"]
    for pkg_l, tex_l in masked:
        key = (pkg_l, tex_l)
        if key not in by_key:
            by_key[key] = (True, False, False)
        else:
            _bm, ba, two = by_key[key]
            by_key[key] = (True, ba, two)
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