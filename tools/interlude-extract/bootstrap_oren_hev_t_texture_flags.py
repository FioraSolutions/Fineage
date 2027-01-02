#!/usr/bin/env python3
"""Write bootstrap oren_hev_t Texture surface flags until a full ExportPackageProperties dump exists.

Run on a Mac with the Interlude client::

  java -cp "$CRUMA_JAR" tools/interlude-extract/ExportPackageProperties.java \
    "$CLIENT/textures/oren_hev_t.utx" \
    l2-unity/docs/interlude-ref/packages/run8-utx-dumps/oren_hev_t.json

Then: python3 tools/interlude-extract/build_ue2_world_texture_flags.py
"""
from __future__ import annotations

import json
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
OUT = REPO / "l2-unity/docs/interlude-ref/packages/run8-utx-dumps/oren_hev_t.json"

# Retail bAlphaTexture / bTwoSided for bare static-mesh slots on Oren_HEV_S (playtest #3538).
SPECS: tuple[tuple[str, bool, bool], ...] = (
    ("elf_vi_002", True, True),
    ("elf_vi_006", True, True),
    ("elf_vi_022", True, True),
    ("elf_vi_025", True, False),
    ("elf_vi_026", True, False),
    ("elf_vi_034", True, True),
)


def tex_export(idx: int, name: str, alpha_texture: bool, two_sided: bool) -> dict:
    props: list[dict] = []
    if alpha_texture:
        props.append({"name": "bAlphaTexture", "type": "Bool", "array_index": 0, "value": True})
    if two_sided:
        props.append({"name": "bTwoSided", "type": "Bool", "array_index": 0, "value": True})
    return {
        "export_index": idx,
        "class": "Texture",
        "name": name,
        "super": "None",
        "outer_index": 0,
        "outer": "none",
        "properties_source": "bootstrap_until_full_utx_dump",
        "properties": props,
    }


def main() -> int:
    doc = {
        "package": "oren_hev_t",
        "source": "oren_hev_t",
        "tool": "tools/interlude-extract/bootstrap_oren_hev_t_texture_flags.py",
        "export_count": len(SPECS),
        "import_count": 0,
        "imports": [],
        "exports": [tex_export(i, n, a, t) for i, (n, a, t) in enumerate(SPECS)],
        "extract_failures": [],
    }
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text(json.dumps(doc, separators=(",", ":")) + "\n", encoding="utf-8")
    print(f"wrote {OUT} ({len(SPECS)} texture exports)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())