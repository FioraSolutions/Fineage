#!/usr/bin/env python3
"""Emit InterludeAnimResourceTake.tsv: (meshStem, meshAnim, animTweenSequence) -> shipped .anim take (after .ao_).

Every shipped (meshStem, animTweenSequence) on disk gets a row, including identity takes.
Keying by (meshStem, sequence) prevents collisions when multiple SkeletalMeshes share one
MeshAnimation (e.g. a_common_peopleC_MHuman_m00 and a_traderA_MHuman_m00 both use
a_traderA_Mhuman_anim, or a_traderC_FHuman_m00 and a_sanctuary_teacher_FHuman_m00 both use
a_sanctuary_teacher_FHuman_anim) while having different on-disk take names.

Mesh -> MeshAnimation resolution reads InterludeSkeletalMeshAnimation.tsv first (extracted
from original Interlude .ukx SkeletalMesh.DefaultAnim), then exact DeriveMeshAnimKey in
AnimTween.txt, with NO token-stripping fallback. This mirrors InterludeAnimationClipResolver.cs.
"""
from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
ANIM_ROOT = ROOT / "l2-unity/Assets/Resources/Data/Animations"
ANIM_TWEEN = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/AnimTween.txt"
SKEL_MESH_ANIM = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/InterludeSkeletalMeshAnimation.tsv"
OUT = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/InterludeAnimResourceTake.tsv"

AO_PATTERN = re.compile(r"\.ao_([^./\\]+)\.anim$", re.IGNORECASE)
# Unity may suffix duplicate takes (walk_hand.002.anim); AnimTween ids do not include .NNN.
UNITY_DEDUP_TAKE = re.compile(r"^(.+)\.\d{3}$")
PLAIN_LOCO_SEQS = re.compile(r"^(wait|walk|run|atkwait|atk01)$", re.IGNORECASE)


def index_of_mesh_lod_suffix(stem: str) -> int:
    if not stem:
        return -1
    for i in range(len(stem) - 2):
        if stem[i] != "_":
            continue
        c = stem[i + 1]
        if c not in ("m", "M"):
            continue
        if stem[i + 2].isdigit():
            return i
    return -1


def derive_mesh_anim_key(mesh_stem: str) -> str:
    stem = mesh_stem
    m = index_of_mesh_lod_suffix(stem)
    if m > 0:
        stem = stem[:m]
    return stem + "_anim"


def clip_mesh_stem(clip_name: str) -> str | None:
    if not clip_name:
        return None
    lower = clip_name.lower()
    idx = lower.find(".ao_")
    if idx <= 0:
        return None
    return clip_name[:idx]


def anim_tween_sequence_from_shipped_clip(clip_stem: str, resources_take: str) -> str | None:
    """AnimTween sequence id for a shipped clip (handles LineageNPCs .ao_ao_ export stems)."""
    if resources_take:
        lower_rt = resources_take.lower()
        marker = ".ao_ao_"
        idx = lower_rt.rfind(marker)
        if idx >= 0:
            seq = resources_take[idx + len(marker) :]
            if seq:
                return seq
    return anim_tween_sequence_from_name(clip_stem)


def anim_tween_sequence_for_catalog(seq: str) -> str:
    if not seq:
        return seq
    m = UNITY_DEDUP_TAKE.match(seq)
    return m.group(1) if m else seq


def anim_tween_sequence_from_name(name: str) -> str | None:
    if not name:
        return None
    if "|" in name:
        return name.rsplit("|", 1)[-1]
    lower = name.lower()
    idx = lower.rfind(".ao_")
    if idx >= 0:
        if idx + 4 >= len(name):
            return None
        suffix = name[idx + 4 :]
        while suffix.lower().startswith("ao_") and len(suffix) > 3:
            suffix = suffix[3:]
        return suffix
    if "." in name or "\\" in name or "/" in name:
        return None
    return name


def try_resources_take_suffix(clip_file_stem: str, clip_file_name_without_extension: str) -> str | None:
    if not clip_file_stem or not clip_file_name_without_extension:
        return None
    prefix = clip_file_stem + ".ao_"
    if not clip_file_name_without_extension.lower().startswith(prefix.lower()):
        return None
    take = clip_file_name_without_extension[len(prefix) :]
    return take if take else None


def load_skeletal_mesh_animation_map() -> dict[str, str]:
    """meshStem.lower() -> MeshAnimation name from InterludeSkeletalMeshAnimation.tsv."""
    mapping: dict[str, str] = {}
    if not SKEL_MESH_ANIM.is_file():
        return mapping
    for line in SKEL_MESH_ANIM.read_text(encoding="utf-8", errors="replace").splitlines():
        if not line.strip() or line.startswith("#"):
            continue
        cols = line.split("\t")
        if len(cols) < 2:
            continue
        mesh_stem, mesh_anim = cols[0].strip(), cols[1].strip()
        if mesh_stem and mesh_anim:
            mapping[mesh_stem.lower()] = mesh_anim
    return mapping


def canonical_mesh_animation(mesh_anim: str, mesh_by_lower: dict[str, str]) -> str | None:
    return mesh_by_lower.get(mesh_anim.lower())


def resolve_creature_mesh_animation(
    mesh_stem: str,
    clip_name_hint: str | None,
    skel_map: dict[str, str],
    mesh_by_lower: dict[str, str],
) -> str | None:
    """Table-first resolution matching InterludeAnimationClipResolver.ResolveCreatureMeshAnimation.
    No token-stripping fallback."""
    if mesh_stem:
        mapped = skel_map.get(mesh_stem.lower())
        if mapped is not None:
            return canonical_mesh_animation(mapped, mesh_by_lower) or mapped

    hint_stem = clip_mesh_stem(clip_name_hint or "")
    if hint_stem and hint_stem.lower() != (mesh_stem or "").lower():
        mapped = skel_map.get(hint_stem.lower())
        if mapped is not None:
            return canonical_mesh_animation(mapped, mesh_by_lower) or mapped

    if mesh_stem:
        derived = derive_mesh_anim_key(mesh_stem)
        canonical = canonical_mesh_animation(derived, mesh_by_lower)
        if canonical is not None:
            return canonical

    if hint_stem:
        derived = derive_mesh_anim_key(hint_stem)
        canonical = canonical_mesh_animation(derived, mesh_by_lower)
        if canonical is not None:
            return canonical

    return None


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


def scan_shipped_by_mesh_stem_sequence(
    skel_map: dict[str, str],
    mesh_by_lower: dict[str, str],
) -> tuple[dict[tuple[str, str, str], str], dict[str, str]]:
    """Returns:
    - (file_mesh_stem_lower, canonical_mesh_anim, seq_lower) -> resources_take
    - file_mesh_stem_lower -> canonical file_mesh_stem casing on disk
    """
    found: dict[tuple[str, str, str], str] = {}
    stem_casing: dict[str, str] = {}
    if not ANIM_ROOT.is_dir():
        return found, stem_casing

    for anim in sorted(ANIM_ROOT.rglob("*.anim"), key=lambda p: p.relative_to(ANIM_ROOT).as_posix()):
        stem = anim.stem
        file_mesh_stem = clip_mesh_stem(stem)
        if not file_mesh_stem:
            continue

        resources_take = try_resources_take_suffix(file_mesh_stem, stem)
        if resources_take is None:
            continue

        seq = anim_tween_sequence_from_shipped_clip(stem, resources_take)
        if not seq:
            continue
        seq = anim_tween_sequence_for_catalog(seq)

        mesh_anim = resolve_creature_mesh_animation(file_mesh_stem, stem, skel_map, mesh_by_lower)
        if mesh_anim is None:
            continue
        canonical_mesh = canonical_mesh_animation(mesh_anim, mesh_by_lower)
        if canonical_mesh is None:
            continue

        stem_l = file_mesh_stem.lower()
        stem_casing.setdefault(stem_l, file_mesh_stem)

        key = (stem_l, canonical_mesh, seq.lower())
        prev = found.get(key)
        if prev is None or prev == resources_take:
            found[key] = resources_take
        elif prev.lower() != resources_take.lower():
            chosen = resources_take if len(resources_take) > len(prev) else prev
            if chosen != prev:
                found[key] = chosen
            print(
                f"warning: duplicate take for meshStem={file_mesh_stem} meshAnim={canonical_mesh} seq={seq}: kept {chosen!r}, dropped {prev if chosen == resources_take else resources_take!r}",
                file=sys.stderr,
            )
    return found, stem_casing


def scan_shipped_takes() -> dict[str, str]:
    """normalized take -> canonical take as on disk (last .ao_ segment)."""
    takes: dict[str, str] = {}
    if not ANIM_ROOT.is_dir():
        return takes
    for anim in sorted(ANIM_ROOT.rglob("*.anim"), key=lambda p: p.relative_to(ANIM_ROOT).as_posix()):
        m = AO_PATTERN.search(anim.name)
        if not m:
            continue
        take = m.group(1)
        takes[take.lower()] = take
    return takes


def main() -> int:
    tween = load_anim_tween_sequences()
    skel_map = load_skeletal_mesh_animation_map()
    mesh_by_lower = {mesh.lower(): mesh for mesh in tween}
    shipped_by_stem, stem_casing = scan_shipped_by_mesh_stem_sequence(skel_map, mesh_by_lower)
    shipped_tail = scan_shipped_takes()

    # (meshStem, meshAnim, animTweenSequence) -> resourcesTake
    rows_dict: dict[tuple[str, str, str], str] = {}
    stems_by_mesh_anim: dict[str, set[str]] = {}

    for (stem_l, canonical_mesh, seq_l), take in shipped_by_stem.items():
        mesh = mesh_by_lower.get(canonical_mesh.lower())
        if mesh is None:
            continue
        seq = next((s for s in tween[mesh] if s.lower() == seq_l), None)
        if seq is None:
            continue
        mesh_stem = stem_casing[stem_l]
        rows_dict[(mesh_stem, mesh, seq)] = take
        stems_by_mesh_anim.setdefault(mesh, set()).add(stem_l)

    # AnimTween plain locomotion (Wait/Walk/run/atkwait/atk01) where shipped UKX takes only exist
    # under *_Hand (e.g. a_trader_FElf_anim) or *_1HS (e.g. a_fighterguild_teacher_Mhuman_anim).
    # Resolved per (meshStem, meshAnim) so meshes sharing a MeshAnimation keep their own takes.
    for mesh, stem_lowers in sorted(stems_by_mesh_anim.items()):
        for stem_l in sorted(stem_lowers):
            mesh_stem = stem_casing[stem_l]
            for seq in sorted(tween[mesh]):
                if (mesh_stem, mesh, seq) in rows_dict or not PLAIN_LOCO_SEQS.fullmatch(seq):
                    continue
                base = seq.lower()
                for suffix in ("hand", "1hs"):
                    take = shipped_by_stem.get((stem_l, mesh, f"{base}_{suffix}"))
                    if take is not None:
                        rows_dict[(mesh_stem, mesh, seq)] = take
                        break

    # Fallback rows for AnimTween sequences whose mesh has no shipped .anim on disk yet,
    # or whose casing differs from shipped_tail (keyed by meshAnim as meshStem).
    has_mesh_anim_seq = {(m, s) for (_, m, s) in rows_dict}
    for mesh, sequences in sorted(tween.items()):
        for seq in sorted(sequences):
            if (mesh, seq) in has_mesh_anim_seq:
                continue
            canonical = shipped_tail.get(seq.lower())
            if canonical is None or canonical == seq:
                continue
            rows_dict[(mesh, mesh, seq)] = canonical

    lines = [
        "# meshStem\tmeshAnim\tanimTweenSequence\tresourcesTake (generated via scripts/interlude-anim-whitelist.py)",
    ]
    for (mesh_stem, mesh, seq), take in sorted(rows_dict.items(), key=lambda kv: (kv[0][0].lower(), kv[0][1].lower(), kv[0][2].lower())):
        lines.append(f"{mesh_stem}\t{mesh}\t{seq}\t{take}")

    OUT.write_text("\n".join(lines) + "\n", encoding="utf-8")
    print(f"wrote {OUT} ({len(rows_dict)} rows)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
