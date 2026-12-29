#!/usr/bin/env python3
"""Audit MobSkillAnimgrp coverage gaps against retail Interlude UKX (anim-sequences.tsv).

Reads the same tables the EditMode coverage test uses, classifies every gap with retail
evidence, and emits the committed expected-gap list for MobSkillAnimgrpCoverage3027EditModeTests.

Usage:
  python3 scripts/mobskillanimgrp-coverage-gap-audit.py
  python3 scripts/mobskillanimgrp-coverage-gap-audit.py --write-expected
"""
from __future__ import annotations

import argparse
import re
import sys
from collections import Counter, defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
MOBSKILL = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/MobSkillAnimgrp_Interlude.txt"
NPCGRP_FINEAGE = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/Npcgrp_Classic.txt"
NPCGRP_RETAIL = ROOT / "l2-unity/docs/interlude-ref/dats/npcgrp.tsv"
ANIM_TWEEN = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/AnimTween.txt"
SKEL_MESH = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/InterludeSkeletalMeshAnimation.tsv"
TAKE_CATALOG = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/InterludeAnimResourceTake.tsv"
ANIM_SEQ_RETAIL = ROOT / "l2-unity/docs/interlude-ref/sounds/anim-sequences.tsv"
ANIM_SEQ_STREAMING = (
    ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/AnimNotifies/anim-sequences.tsv"
)
ANIM_ROOT = ROOT / "l2-unity/Assets/Resources/Data/Animations"
OUT_EXPECTED = (
    ROOT
    / "l2-unity/docs/interlude-ref/animations/mobskillanimgrp-coverage-expected-gaps-3027.tsv"
)
OUT_SUMMARY = ROOT / "l2-unity/docs/interlude-ref/animations/mobskillanimgrp-coverage-gap-summary-3027.txt"

AO_PATTERN = re.compile(r"\.ao_([^./\\]+)\.anim$", re.IGNORECASE)

# Mirror MobSkillAnimgrpSequenceCatalog.TryAnimatorStateName (every seq maps today).
def maps_to_animator_state(seq: str) -> bool:
    s = (seq or "").strip()
    if not s:
        return False
    if s == "Wait":
        s = "wait"
    else:
        s = s.lower()
    return True


def normalize_seq_query(seq: str) -> str | None:
    s = (seq or "").strip()
    if not s:
        return None
    if s == "Wait":
        s = "wait"
    else:
        s = s.lower()
    if s == "spwait01":
        return "spwait01"
    return s


def mesh_stem_from_mesh_name(mesh: str) -> str:
    if not mesh:
        return ""
    if "." in mesh:
        mesh = mesh.rsplit(".", 1)[-1]
    for sep in ("/", "\\"):
        if sep in mesh:
            mesh = mesh.rsplit(sep, 1)[-1]
    return mesh.lower()


def index_of_mesh_lod_suffix(stem: str) -> int:
    for i in range(len(stem) - 2):
        if stem[i] != "_":
            continue
        if stem[i + 1].lower() == "m" and stem[i + 2].isdigit():
            return i
    return -1


def derive_mesh_anim_key(mesh_stem: str) -> str:
    stem = mesh_stem
    m = index_of_mesh_lod_suffix(stem)
    if m > 0:
        stem = stem[:m]
    return stem + "_anim"


def parse_mobskill_rows() -> list[tuple[int, int, str]]:
    rows: list[tuple[int, int, str]] = []
    for line in MOBSKILL.read_text(encoding="utf-8", errors="replace").splitlines():
        if "skill_begin" not in line:
            continue
        npc_id = skill_id = 0
        seq = None
        for field in line.split("\t"):
            if "=" not in field:
                continue
            k, v = field.split("=", 1)
            k = k.strip()
            v = v.strip()
            if v.startswith("[") and v.endswith("]"):
                v = v[1:-1]
            if k == "npc_id":
                npc_id = int(v)
            elif k == "skill_id":
                skill_id = int(v)
            elif k == "seq_name":
                seq = v
        if npc_id and skill_id and seq:
            rows.append((npc_id, skill_id, seq))
    return rows


def parse_npcgrp_fineage() -> dict[int, str]:
    out: dict[int, str] = {}
    for line in NPCGRP_FINEAGE.read_text(encoding="utf-8", errors="replace").splitlines():
        if "npc_begin" not in line:
            continue
        npc_id = 0
        mesh = ""
        for field in line.split("\t"):
            if "=" not in field:
                continue
            k, v = field.split("=", 1)
            if k == "npc_id":
                npc_id = int(v.strip())
            elif k == "mesh_name":
                v = v.strip()
                if v.startswith("[") and v.endswith("]"):
                    v = v[1:-1]
                mesh = v
        if npc_id:
            out[npc_id] = mesh
    return out


def parse_npcgrp_retail() -> dict[int, str]:
    out: dict[int, str] = {}
    for line in NPCGRP_RETAIL.read_text(encoding="utf-8", errors="replace").splitlines():
        if not line.strip() or line.startswith("#"):
            continue
        cols = line.split("\t")
        if len(cols) < 3:
            continue
        try:
            npc_id = int(cols[0])
        except ValueError:
            continue
        out[npc_id] = cols[2]  # mesh_name column in extracted tsv
    return out


def load_skel_map() -> dict[str, tuple[str, str]]:
    """meshStem.lower -> (meshAnim, package)."""
    m: dict[str, tuple[str, str]] = {}
    for line in SKEL_MESH.read_text(encoding="utf-8", errors="replace").splitlines():
        if not line.strip() or line.startswith("#"):
            continue
        cols = line.split("\t")
        if len(cols) < 2:
            continue
        stem, anim = cols[0].strip(), cols[1].strip()
        pkg = cols[2].strip() if len(cols) > 2 else ""
        if stem and anim:
            m[stem.lower()] = (anim, pkg)
    return m


def load_anim_tween() -> dict[str, dict[str, str]]:
    """meshAnim -> lower(seq) -> canonical seq."""
    by_mesh: dict[str, dict[str, str]] = defaultdict(dict)
    for line in ANIM_TWEEN.read_text(encoding="utf-8", errors="replace").splitlines():
        if not line.strip() or line.startswith("#") or line.startswith("package"):
            continue
        cols = line.split("\t")
        if len(cols) < 3:
            continue
        mesh, seq = cols[1].strip(), cols[2].strip()
        if mesh and seq:
            by_mesh[mesh][seq.lower()] = seq
    return by_mesh


def load_retail_sequences() -> dict[tuple[str, str], set[str]]:
    """(meshAnim.lower, seq.lower) -> set of packages."""
    path = ANIM_SEQ_RETAIL if ANIM_SEQ_RETAIL.is_file() else ANIM_SEQ_STREAMING
    out: dict[tuple[str, str], set[str]] = defaultdict(set)
    for line in path.read_text(encoding="utf-8", errors="replace").splitlines():
        if not line.strip() or line.startswith("package"):
            continue
        cols = line.split("\t")
        if len(cols) < 3:
            continue
        pkg, anim, seq = cols[0].strip(), cols[1].strip(), cols[2].strip()
        if anim and seq:
            out[(anim.lower(), seq.lower())].add(pkg)
    return out


def load_take_catalog() -> set[tuple[str, str, str]]:
    keys: set[tuple[str, str, str]] = set()
    for line in TAKE_CATALOG.read_text(encoding="utf-8", errors="replace").splitlines():
        if not line.strip() or line.startswith("#"):
            continue
        cols = line.split("\t")
        if len(cols) >= 4:
            keys.add((cols[0].lower(), cols[1].lower(), cols[2].lower()))
            keys.add((cols[1].lower(), cols[1].lower(), cols[2].lower()))
        elif len(cols) >= 3:
            keys.add((cols[0].lower(), cols[0].lower(), cols[1].lower()))
    return keys


def scan_shipped_clips(mesh_stem: str, take_lower: str) -> bool:
    stem_l = mesh_stem.lower()
    tail = take_lower.lower()
    for pkg in ("LineageMonsters", "LineageMonsters2", "LineageMonsters3", "LineageNPCs", "LineageNPCs4"):
        folder = ANIM_ROOT / pkg / stem_l
        if not folder.is_dir():
            continue
        for anim in folder.glob("*.anim"):
            m = AO_PATTERN.search(anim.name)
            if m and m.group(1).lower() == tail:
                return True
            # also match full take string embedded
            if tail in anim.stem.lower():
                return True
    return False


def resolve_creature_mesh_animation(mesh_stem: str, skel: dict[str, tuple[str, str]], tween_meshes: set[str]) -> str | None:
    if mesh_stem:
        hit = skel.get(mesh_stem.lower())
        if hit:
            anim = hit[0]
            if anim.lower() in {m.lower() for m in tween_meshes}:
                return anim
            return anim
    derived = derive_mesh_anim_key(mesh_stem)
    if derived.lower() in {m.lower() for m in tween_meshes}:
        # find canonical casing
        for m in tween_meshes:
            if m.lower() == derived.lower():
                return m
    return None


def resolve_anim_tween_seq(mesh_anim: str, query: str, tween: dict[str, dict[str, str]]) -> str | None:
    rows = tween.get(mesh_anim)
    if not rows:
        for k, v in tween.items():
            if k.lower() == mesh_anim.lower():
                rows = v
                mesh_anim = k
                break
    if not rows:
        return None
    return rows.get(query.lower())


def retail_has_sequence(mesh_anim: str, anim_tween_seq: str, retail_seq: dict[tuple[str, str], set[str]]) -> bool:
    if not mesh_anim or not anim_tween_seq:
        return False
    return (mesh_anim.lower(), anim_tween_seq.lower()) in retail_seq


def audit() -> tuple[list[dict], Counter, int, int]:
    mob_rows = parse_mobskill_rows()
    fg_npc = parse_npcgrp_fineage()
    rt_npc = parse_npcgrp_retail()
    skel = load_skel_map()
    tween = load_anim_tween()
    tween_meshes = set(tween.keys())
    retail_seq = load_retail_sequences()
    catalog_keys = load_take_catalog()

    gaps: list[dict] = []
    mapped = 0
    with_seq = 0
    unmapped_catalog = 0

    for npc_id, skill_id, seq in mob_rows:
        if not seq.strip():
            continue
        with_seq += 1
        if not maps_to_animator_state(seq):
            unmapped_catalog += 1
            gaps.append(
                {
                    "npc_id": npc_id,
                    "skill_id": skill_id,
                    "seq_name": seq,
                    "kind": "no_animator_state_mapping",
                    "detail": "catalog",
                }
            )
            continue

        grp_mesh = fg_npc.get(npc_id)
        if not grp_mesh:
            rt_mesh = rt_npc.get(npc_id, "")
            kind = "fineage_missing_npcgrp"
            if npc_id not in rt_npc:
                kind = "retail_npcgrp_absent"
            gaps.append(
                {
                    "npc_id": npc_id,
                    "skill_id": skill_id,
                    "seq_name": seq,
                    "kind": kind,
                    "detail": rt_mesh or "",
                }
            )
            continue

        mesh_stem = mesh_stem_from_mesh_name(grp_mesh)
        mesh_anim = resolve_creature_mesh_animation(mesh_stem, skel, tween_meshes)
        if not mesh_anim:
            gaps.append(
                {
                    "npc_id": npc_id,
                    "skill_id": skill_id,
                    "seq_name": seq,
                    "kind": "fineage_missing_mesh_animation",
                    "detail": mesh_stem,
                }
            )
            continue

        query = normalize_seq_query(seq)
        anim_tween_seq = resolve_anim_tween_seq(mesh_anim, query or "", tween)
        if not anim_tween_seq:
            # Still check UKX for raw seq query (case variants)
            q = query or ""
            retail_hit = retail_has_sequence(mesh_anim, q, retail_seq)
            kind = "retail_animtween_and_ukx_absent" if not retail_hit else "retail_ukx_without_animtween_row"
            gaps.append(
                {
                    "npc_id": npc_id,
                    "skill_id": skill_id,
                    "seq_name": seq,
                    "kind": kind,
                    "detail": f"{mesh_stem}\t{mesh_anim}\t{q}",
                }
            )
            continue

        in_retail = retail_has_sequence(mesh_anim, anim_tween_seq, retail_seq)
        has_catalog = (
            (mesh_stem, mesh_anim.lower(), anim_tween_seq.lower()) in catalog_keys
            or (mesh_anim.lower(), mesh_anim.lower(), anim_tween_seq.lower()) in catalog_keys
        )
        take_guess = anim_tween_seq  # often identity on monsters
        has_clip = scan_shipped_clips(mesh_stem, take_guess)
        if not has_clip and has_catalog:
            # catalog may use different take spelling — still check folder for any spatk*
            has_clip = any(
                scan_shipped_clips(mesh_stem, part)
                for part in (anim_tween_seq, (query or ""))
            )

        if in_retail and has_clip and has_catalog:
            # Would load in Unity if paths match
            mapped += 1
            continue

        if in_retail and not has_clip:
            gaps.append(
                {
                    "npc_id": npc_id,
                    "skill_id": skill_id,
                    "seq_name": seq,
                    "kind": "retail_sequence_present_clip_not_imported",
                    "detail": f"{mesh_stem}\t{mesh_anim}\t{anim_tween_seq}",
                }
            )
            continue

        if in_retail and has_clip and not has_catalog:
            gaps.append(
                {
                    "npc_id": npc_id,
                    "skill_id": skill_id,
                    "seq_name": seq,
                    "kind": "retail_clip_imported_catalog_missing",
                    "detail": f"{mesh_stem}\t{mesh_anim}\t{anim_tween_seq}",
                }
            )
            continue

        if not in_retail:
            gaps.append(
                {
                    "npc_id": npc_id,
                    "skill_id": skill_id,
                    "seq_name": seq,
                    "kind": "retail_mesh_animation_sequence_absent",
                    "detail": f"{mesh_stem}\t{mesh_anim}\t{anim_tween_seq}",
                }
            )
            continue

        # retail + clip partial?
        mapped += 1

    kinds = Counter(g["kind"] for g in gaps)
    return gaps, kinds, with_seq, mapped


def write_expected(gaps: list[dict]) -> None:
    allowed_kinds = {
        "retail_mesh_animation_sequence_absent",
        "retail_animtween_and_ukx_absent",
        "retail_npcgrp_absent",
    }
    lines = [
        "# MobSkillAnimgrp coverage expected gaps (#3027 PR2).",
        "# Each row is proven absent from retail Interlude UKX npcgrp or MeshAnimation sequences.",
        "# Evidence: tools/interlude-extract anim-sequences.tsv + docs/interlude-ref/dats/npcgrp.tsv",
        "# Regenerate: python3 scripts/mobskillanimgrp-coverage-gap-audit.py --write-expected",
        "npc_id\tskill_id\tseq_name\tgap_kind\tdetail",
    ]
    for g in sorted(gaps, key=lambda x: (x["kind"], x["npc_id"], x["skill_id"])):
        if g["kind"] not in allowed_kinds:
            continue
        lines.append(
            f"{g['npc_id']}\t{g['skill_id']}\t{g['seq_name']}\t{g['kind']}\t{g['detail']}"
        )
    OUT_EXPECTED.parent.mkdir(parents=True, exist_ok=True)
    OUT_EXPECTED.write_text("\n".join(lines) + "\n", encoding="utf-8")
    print(f"wrote {OUT_EXPECTED} ({len(lines) - 5} rows)")


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--write-expected", action="store_true")
    args = ap.parse_args()

    gaps, kinds, with_seq, mapped = audit()
    summary_lines = [
        f"with_seq={with_seq} mapped={mapped} gaps={len(gaps)}",
        "kinds:",
    ]
    for k, c in kinds.most_common():
        summary_lines.append(f"  {k}\t{c}")
    OUT_SUMMARY.parent.mkdir(parents=True, exist_ok=True)
    OUT_SUMMARY.write_text("\n".join(summary_lines) + "\n", encoding="utf-8")
    print("\n".join(summary_lines))

    blocking = {k: c for k, c in kinds.items() if k not in {
        "retail_mesh_animation_sequence_absent",
        "retail_animtween_and_ukx_absent",
        "retail_npcgrp_absent",
    }}
    if blocking:
        print("\nBLOCKING gap kinds (not provably retail-absent):", file=sys.stderr)
        for k, c in sorted(blocking.items(), key=lambda x: -x[1]):
            print(f"  {k}\t{c}", file=sys.stderr)

    if args.write_expected:
        write_expected(gaps)
    return 1 if blocking else 0


if __name__ == "__main__":
    sys.exit(main())