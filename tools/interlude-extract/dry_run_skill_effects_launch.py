#!/usr/bin/env python3
"""Dry-run: launch-table coverage and UseCastWindow deltas for committed composite packs."""
from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
TSV = ROOT / "l2-unity/Assets/Editor/L2EffectGenerator/Data/skill-effects.tsv"
EFFECTS = ROOT / "l2-unity/Assets/Resources/Data/Effects"
GLOBAL_EFFECT = ROOT / "l2-unity/Assets/Scripts/Database/Effects/GlobalEffect.asset"
SKILLGRP = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/Skillgrp_Interlude.txt"
OUT = ROOT / "l2-unity/docs/interlude-ref/skills/skill-effects-launch-dry-run-report.txt"

sys.path.insert(0, str(ROOT / "tools/interlude-extract"))
from sync_skill_effects_launch_table import (  # noqa: E402
    composite_skill_class_pairs,
    launch_class_for_composite_part,
)


def parse_tsv_rows(path: Path) -> dict[tuple[int, str, str], dict]:
    rows: dict[tuple[int, str, str], dict] = {}
    header = False
    for line in path.read_text(encoding="utf-8").splitlines():
        if not line.strip() or line.startswith("#"):
            continue
        cols = line.split("\t")
        if not header:
            header = True
            if cols[0] == "skill_id":
                continue
        try:
            sid = int(cols[0])
        except ValueError:
            continue
        phase = cols[1]
        effect = cols[2]
        key = (sid, phase, effect)
        rows[key] = {
            "attach_on": cols[3] if len(cols) > 3 else "",
            "on_target": cols[7] if len(cols) > 7 else "",
        }
    return rows


def load_global_effect_composite_skill_ids() -> dict[str, list[int]]:
    """pack folder name -> GlobalEffect ids (composite prefab comment)."""
    if not GLOBAL_EFFECT.is_file():
        return {}
    mapping: dict[str, list[int]] = {}
    current_id: int | None = None
    for line in GLOBAL_EFFECT.read_text(encoding="utf-8").splitlines():
        m_id = re.match(r"^\s*- id: (\d+)\s*$", line)
        if m_id:
            current_id = int(m_id.group(1))
            continue
        m_comment = re.match(r"^\s*comment: (\S+_composite\.prefab)\s*$", line)
        if m_comment and current_id is not None:
            comp_name = m_comment.group(1)
            pack_name = comp_name[: -len("_composite.prefab")]
            mapping.setdefault(pack_name, []).append(current_id)
    return mapping


def composite_part_names(pack: Path) -> list[str]:
    composite = pack / f"{pack.name}_composite.prefab"
    if not composite.is_file():
        return []
    return re.findall(
        r"^\s*-?\s*name:\s+(\S+)\s*$",
        composite.read_text(encoding="utf-8"),
        re.MULTILINE,
    )


def load_skillgrp_visual_map() -> dict[int, int]:
    if not SKILLGRP.is_file():
        return {}
    skill_re = re.compile(r"skill_id=(\d+)")
    visual_re = re.compile(r"skill_visual_effect=\[(\d+)\]")
    out: dict[int, int] = {}
    for line in SKILLGRP.read_text(encoding="utf-8").splitlines():
        if "skill_begin" not in line:
            continue
        sm = skill_re.search(line)
        vm = visual_re.search(line)
        if sm and vm:
            out[int(sm.group(1))] = int(vm.group(1))
    return out


def skill_has_any_launch_row(rows: dict, sid: int) -> bool:
    return any(k[0] == sid for k in rows)


def resolve_launch_table_id(
    skill_or_visual_id: int, rows: dict, skillgrp: dict[int, int]
) -> int:
    if skill_or_visual_id <= 0:
        return skill_or_visual_id
    if skill_has_any_launch_row(rows, skill_or_visual_id):
        return skill_or_visual_id
    visual = skillgrp.get(skill_or_visual_id, 0)
    if (
        visual > 0
        and visual != skill_or_visual_id
        and skill_has_any_launch_row(rows, visual)
    ):
        return visual
    return skill_or_visual_id


def resolve_pack_preferred_skill_ids(
    pack_name: str, ge_map: dict[str, list[int]]
) -> list[int]:
    """Candidate preferredSkillId values (GlobalEffect binds, then folder _vNN suffix)."""
    ids: list[int] = []
    if pack_name in ge_map:
        ids.extend(ge_map[pack_name])
    match = re.search(r"_v(\d+)$", pack_name)
    if match:
        sid = int(match.group(1))
        if sid not in ids:
            ids.append(sid)
    return ids


def parts_covered(
    rows: dict,
    skillgrp: dict[int, int],
    preferred_ids: list[int],
    pack: Path,
    part_names: list[str],
) -> tuple[int, int] | None:
    """Return (preferred_id, launch_table_id) when all parts have launch rows."""
    launch_classes = [launch_class_for_composite_part(pack, p) for p in part_names]
    for pref in preferred_ids:
        launch_sid = resolve_launch_table_id(pref, rows, skillgrp)
        if all(find_rows_for_class(rows, launch_sid, short) for short in launch_classes):
            return pref, launch_sid
    return None


def suffix_rules_use_cast(suffix: str, class_name: str) -> bool:
    if suffix == "_ta" or suffix == "_ave":
        return False
    if class_name and "beam" in class_name.lower():
        return False
    return True


def folder_suffix_for_part(part_name: str) -> str:
    for suffix in ("_ca", "_pr", "_cs", "_fl", "_ave", "_ta"):
        if part_name.endswith(suffix):
            return suffix
    return ""


def explosion_phase_rows(rows: dict, sid: int, short_class: str) -> bool:
    prefix = f"LineageEffect.{short_class}"
    for (skill_id, phase, effect), _ in rows.items():
        if skill_id == sid and phase == "ExplosionAction" and effect.lower() == prefix.lower():
            return True
    return False


def find_rows_for_class(rows: dict, sid: int, short_class: str) -> list[tuple[str, str]]:
    prefix = f"LineageEffect.{short_class}"
    found = []
    for (skill_id, phase, effect), _ in rows.items():
        if skill_id == sid and effect.lower() == prefix.lower():
            found.append((phase, effect))
    return found


def main() -> int:
    if not TSV.is_file():
        print("missing skill-effects.tsv", file=sys.stderr)
        return 1

    rows = parse_tsv_rows(TSV)
    ge_map = load_global_effect_composite_skill_ids()
    skillgrp = load_skillgrp_visual_map()
    missing: list[str] = []
    skipped: list[str] = []
    use_cast_changes: list[str] = []
    sync_scope_missing: list[str] = []

    for pack in sorted(EFFECTS.iterdir()):
        if not pack.is_dir():
            continue
        composite_path = pack / f"{pack.name}_composite.prefab"
        if not composite_path.is_file():
            continue

        preferred_ids = resolve_pack_preferred_skill_ids(pack.name, ge_map)
        part_names = composite_part_names(pack)
        if not part_names:
            continue

        if not preferred_ids:
            skipped.append(f"{pack.name}\tno preferred skill_id (not in GlobalEffect; no _vNN suffix)")
            continue

        covered = parts_covered(rows, skillgrp, preferred_ids, pack, part_names)
        if covered is None:
            if pack.name not in ge_map:
                skipped.append(
                    f"{pack.name}\tpreferred={preferred_ids}\t"
                    f"deco/unbound (no launch rows for composite parts)"
                )
                continue
            pref, launch_sid = preferred_ids[0], resolve_launch_table_id(
                preferred_ids[0], rows, skillgrp
            )
            for part_label in part_names:
                short = launch_class_for_composite_part(pack, part_label)
                if not find_rows_for_class(rows, launch_sid, short):
                    missing.append(
                        f"{pack.name}\tpreferred={pref}\tlaunch_table={launch_sid}\t"
                        f"part={part_label}\tclass={short}\tmissing launch rows"
                    )
            continue

        pref, launch_sid = covered
        for part_label in part_names:
            short = launch_class_for_composite_part(pack, part_label)
            launch = find_rows_for_class(rows, launch_sid, short)
            suffix = folder_suffix_for_part(part_label)
            old_cast = suffix_rules_use_cast(suffix, short)
            new_cast = old_cast and not explosion_phase_rows(rows, launch_sid, short)
            if old_cast != new_cast:
                use_cast_changes.append(
                    f"{pack.name}\t{part_label}\tclass={short}\t"
                    f"UseCastWindow {old_cast} -> {new_cast}\t"
                    f"launch_table={launch_sid}\tphases={launch}"
                )

    for skill_id, short_class in sorted(composite_skill_class_pairs()):
        launch_sid = resolve_launch_table_id(skill_id, rows, skillgrp)
        if not find_rows_for_class(rows, launch_sid, short_class):
            sync_scope_missing.append(
                f"sync_pair\tskill={skill_id}\tlaunch_table={launch_sid}\tclass={short_class}"
            )

    lines = [
        "dry_run_skill_effects_launch.py",
        f"sync_scope_missing={len(sync_scope_missing)}",
        f"missing_classes_global_effect={len(missing)}",
        f"skipped_packs={len(skipped)}",
        f"use_cast_window_changes={len(use_cast_changes)}",
        "",
    ]
    if sync_scope_missing:
        lines.append("=== Sync composite pairs missing launch rows (PR1 gate) ===")
        lines.extend(sync_scope_missing)
        lines.append("")
    if skipped:
        lines.append("=== Skipped (no GlobalEffect / no skill id) ===")
        lines.extend(skipped)
        lines.append("")
    if missing:
        lines.append("=== Missing launch rows (bake would fail) ===")
        lines.extend(missing)
        lines.append("")
    if use_cast_changes:
        lines.append("=== UseCastWindow deltas (suffix-only vs launch ExplosionAction) ===")
        lines.extend(use_cast_changes)
        lines.append("")

    OUT.write_text("\n".join(lines) + "\n", encoding="utf-8")
    print(OUT.read_text(encoding="utf-8"))
    return 1 if sync_scope_missing else 0


if __name__ == "__main__":
    raise SystemExit(main())