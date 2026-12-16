#!/usr/bin/env python3
"""Emit InterludeAnimResourceTake.tsv: AnimTween sequence id → shipped .anim take (after .ao_).

Every (meshAnim, animTweenSequence) with a shipped take on disk gets a row, including identity
(single-segment) takes. Runtime lookup has no passthrough — missing row is an error.
"""
from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ANIM_ROOT = ROOT / "l2-unity/Assets/Resources/Data/Animations"
ANIM_TWEEN = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/AnimTween.txt"
OUT = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/InterludeAnimResourceTake.tsv"

AO_PATTERN = re.compile(r"\.ao_([^./\\]+)\.anim$", re.IGNORECASE)
MESH_LOD = re.compile(r"_[mM]\d")


def derive_mesh_anim_key(mesh_stem: str) -> str:
    stem = mesh_stem
    m = MESH_LOD.search(stem)
    if m:
        stem = stem[: m.start()]
    return stem + "_anim"


def anim_tween_sequence_from_name(name: str) -> str | None:
    if not name:
        return None
    if "|" in name:
        return name.rsplit("|", 1)[-1]
    lower = name.lower()
    idx = lower.rfind(".ao_")
    if idx >= 0:
        return name[idx + 4 :]
    return name


def load_anim_tween_sequences() -> dict[str, set[str]]:
    by_mesh: dict[str, set[str]] = {}
    if not ANIM_TWEEN.is_file():
        return by_mesh
    for line in ANIM_TWEEN.read_text(encoding="utf-8", errors="replace").splitlines():
        if not line.strip() or line.startswith("#") or line.startswith("package"):
            continue
        cols = line.split("\t")
        if len(cols) < 3:
            continue
        mesh, seq = cols[1].strip(), cols[2].strip()
        if mesh and seq:
            by_mesh.setdefault(mesh, set()).add(seq)
    return by_mesh


def scan_shipped_by_mesh_sequence() -> dict[tuple[str, str], str]:
    """(mesh_anim lower, animtween_sequence lower) -> resources take suffix on disk."""
    found: dict[tuple[str, str], str] = {}
    if not ANIM_ROOT.is_dir():
        return found

    for anim in ANIM_ROOT.rglob("*.anim"):
        stem = anim.stem
        ao = stem.lower().find(".ao_")
        if ao <= 0:
            continue
        mesh_stem = stem[:ao]
        resources_take = stem[ao + 4 :]
        if not resources_take:
            continue

        seq = anim_tween_sequence_from_name(resources_take)
        if not seq:
            continue

        mesh_anim = derive_mesh_anim_key(mesh_stem)
        key = (mesh_anim.lower(), seq.lower())
        prev = found.get(key)
        if prev is None or prev == resources_take:
            found[key] = resources_take
        elif prev.lower() != resources_take.lower():
            print(
                f"warning: duplicate take for {mesh_anim} seq={seq}: {prev!r} vs {resources_take!r}",
                file=sys.stderr,
            )
    return found


def scan_shipped_takes() -> dict[str, str]:
    """normalized take -> canonical take as on disk (last .ao_ segment)."""
    takes: dict[str, str] = {}
    if not ANIM_ROOT.is_dir():
        return takes
    for anim in ANIM_ROOT.rglob("*.anim"):
        m = AO_PATTERN.search(anim.name)
        if not m:
            continue
        take = m.group(1)
        takes[take.lower()] = take
    return takes


def main() -> int:
    tween = load_anim_tween_sequences()
    shipped_by_mesh = scan_shipped_by_mesh_sequence()
    shipped_tail = scan_shipped_takes()
    rows_dict: dict[tuple[str, str], str] = {}
    mesh_by_lower = {mesh.lower(): mesh for mesh in tween}

    for (mesh_l, seq_l), take in shipped_by_mesh.items():
        mesh = mesh_by_lower.get(mesh_l)
        if mesh is None:
            continue
        seq = next((s for s in tween[mesh] if s.lower() == seq_l), None)
        if seq is None:
            continue
        rows_dict[(mesh, seq)] = take

    for mesh, sequences in sorted(tween.items()):
        for seq in sorted(sequences):
            if (mesh, seq) in rows_dict:
                continue
            canonical = shipped_tail.get(seq.lower())
            if canonical is None or canonical == seq:
                continue
            rows_dict[(mesh, seq)] = canonical

    lines = [
        "# meshAnim\tanimTweenSequence\tresourcesTake (generated via scripts/interlude-anim-whitelist.py)",
    ]
    for (mesh, seq), take in sorted(rows_dict.items()):
        lines.append(f"{mesh}\t{seq}\t{take}")

    OUT.write_text("\n".join(lines) + "\n", encoding="utf-8")
    print(f"wrote {OUT} ({len(rows_dict)} rows)")
    return 0


if __name__ == "__main__":
    sys.exit(main())