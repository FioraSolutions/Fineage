#!/usr/bin/env python3
"""Add-only sync from Interlude skill-effects-engine.tsv and H5 placement into skill-effects.tsv.

Rules (#2982 PR1 / Batch 68):
  - Interlude engine rows win; never overwrite existing skill-effects.tsv rows.
  - H5 rows are appended only when Interlude has no row for the same
    (skill_id, phase, effect_class) key.
  - Field mismatches vs existing rows are reported, not written.
  - Emits skill-effects-launch-h5-only.tsv documenting every H5-only append.
"""
from __future__ import annotations

import argparse
import csv
import sys
from dataclasses import dataclass
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
TSV = ROOT / "l2-unity/Assets/Editor/L2EffectGenerator/Data/skill-effects.tsv"
ENGINE = ROOT / "l2-unity/docs/interlude-ref/skill-effects-engine.tsv"
H5 = ROOT / "l2-unity/docs/interlude-ref/skill-effects-h5-placement.tsv"
H5_ONLY_DOC = (
    ROOT / "l2-unity/docs/interlude-ref/skills/skill-effects-launch-h5-only.tsv"
)
REPORT = ROOT / "l2-unity/docs/interlude-ref/skills/skill-effects-launch-sync-report.txt"

PHASE_IL = {
    "casting": "CastingAction",
    "cast": "CastingAction",
    "channeling": "ChannelingAction",
    "channel": "ChannelingAction",
    "preshot": "ShotAction",
    "shot": "ShotAction",
    "explosion": "ExplosionAction",
    "hit": "ExplosionAction",
}

COLUMNS = [
    "skill_id",
    "phase",
    "effect_class",
    "attach_on",
    "bone",
    "spawn_delay",
    "scale",
    "on_target",
]


@dataclass(frozen=True)
class Row:
    skill_id: int
    phase: str
    effect_class: str
    attach_on: str
    bone: str
    spawn_delay: str
    scale: str
    on_target: str

    def key(self) -> tuple[int, str, str]:
        return (self.skill_id, self.phase, self.effect_class)

    def to_tsv_fields(self) -> list[str]:
        return [
            str(self.skill_id),
            self.phase,
            self.effect_class,
            self.attach_on,
            self.bone,
            self.spawn_delay,
            self.scale,
            self.on_target,
        ]


def normalize_class(name: str) -> str:
    name = (name or "").strip()
    if not name:
        return ""
    if name.lower().startswith("lineageeffect."):
        return "LineageEffect." + name.split(".", 1)[1]
    return "LineageEffect." + name


def parse_launch_tsv(path: Path) -> tuple[list[str], list[Row]]:
    prefix: list[str] = []
    rows: list[Row] = []
    past_header = False
    for line in path.read_text(encoding="utf-8").splitlines():
        if line.startswith("#") or not line.strip():
            prefix.append(line)
            continue
        cols = line.split("\t")
        if not past_header:
            past_header = True
            if cols and cols[0].strip() == "skill_id":
                prefix.append(line)
                continue
        if len(cols) < 3:
            continue
        try:
            sid = int(cols[0].strip())
        except ValueError:
            continue
        effect = cols[2].strip()
        if not effect:
            continue
        rows.append(
            Row(
                skill_id=sid,
                phase=cols[1].strip(),
                effect_class=effect,
                attach_on=cols[3].strip() if len(cols) > 3 else "",
                bone=cols[4].strip() if len(cols) > 4 else "",
                spawn_delay=cols[5].strip() if len(cols) > 5 else "",
                scale=cols[6].strip() if len(cols) > 6 else "",
                on_target=cols[7].strip() if len(cols) > 7 else "",
            )
        )
    return prefix, rows


def row_from_engine(record: dict) -> Row | None:
    phase_raw = (record.get("phase") or "").strip().lower()
    phase = PHASE_IL.get(phase_raw)
    if not phase:
        return None
    effect = normalize_class(record.get("effect") or "")
    if not effect:
        return None
    try:
        sid = int(record["skill_id"])
    except (KeyError, ValueError):
        return None
    attach = (record.get("attach_on") or "").strip()
    if attach == "0" and (record.get("attach_name") or "").strip() == "none":
        attach = ""
    bone = (record.get("bone") or "").strip()
    delay = (record.get("delay") or "").strip()
    if delay in ("0", "0.0"):
        delay = ""
    on_target = "1" if (record.get("on_target") or "").strip() in ("1", "true") else ""
    return Row(sid, phase, effect, attach, bone, delay, "", on_target)


def row_from_h5(record: dict) -> Row | None:
    phase_raw = (record.get("phase") or "").strip().lower()
    phase = PHASE_IL.get(phase_raw)
    if not phase:
        return None
    effect = normalize_class(record.get("effect_class") or "")
    if not effect:
        return None
    try:
        sid = int(record["skill_id"])
    except (KeyError, ValueError):
        return None
    attach = (record.get("attach_on") or "").strip()
    bone = (record.get("attach_bone_name") or "").strip()
    delay = (record.get("spawn_delay") or "").strip()
    scale = (record.get("scale_size") or "").strip()
    on_target = "1" if (record.get("b_spawn_on_target") or "").strip() == "1" else ""
    if (record.get("b_on_multi_target") or "").strip() == "1" and not on_target:
        on_target = "1"
    return Row(sid, phase, effect, attach, bone, delay, scale, on_target)


def fields_differ(a: Row, b: Row) -> list[str]:
    diffs: list[str] = []
    for name in ("attach_on", "bone", "spawn_delay", "scale", "on_target"):
        av = getattr(a, name)
        bv = getattr(b, name)
        if av != bv:
            diffs.append(f"{name}: existing={av!r} candidate={bv!r}")
    return diffs


def _composite_part_names(pack: Path) -> list[str] | None:
    import re

    composite = pack / f"{pack.name}_composite.prefab"
    if not composite.is_file():
        return None
    names = re.findall(
        r"^\s*-?\s*name:\s+(\S+)\s*$",
        composite.read_text(encoding="utf-8"),
        re.MULTILINE,
    )
    return names if names else None


def _uc_class_name(uc_path: Path) -> str | None:
    import re

    if not uc_path.is_file():
        return None
    match = re.search(r"class\s+(\S+)\s+extends\s+(\S+)", uc_path.read_text(encoding="utf-8", errors="replace"))
    return match.group(1).lower() if match else None


def launch_class_for_composite_part(pack: Path, part_name: str) -> str:
    """Map composite part label to LineageEffect.uc short class (strip duplicate _N suffixes)."""
    import re

    short = part_name.lower()
    stripped = re.sub(r"_\d+$", "", short)
    candidates = [
        pack / short / f"{stripped}.uc",
        pack / stripped / f"{stripped}.uc",
        pack / short / f"{short}.uc",
        pack / f"{short}.uc",
    ]
    for uc in candidates:
        cls = _uc_class_name(uc)
        if cls:
            return cls
    return stripped


def _load_skillgrp_visual_map() -> dict[int, int]:
    import re

    skillgrp = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/Skillgrp_Interlude.txt"
    if not skillgrp.is_file():
        return {}
    skill_re = re.compile(r"skill_id=(\d+)")
    visual_re = re.compile(r"skill_visual_effect=\[(\d+)\]")
    out: dict[int, int] = {}
    for line in skillgrp.read_text(encoding="utf-8").splitlines():
        if "skill_begin" not in line:
            continue
        sm = skill_re.search(line)
        vm = visual_re.search(line)
        if sm and vm:
            out[int(sm.group(1))] = int(vm.group(1))
    return out


def _resolve_launch_table_id(
    skill_or_visual_id: int, existing_skill_ids: set[int], skillgrp: dict[int, int]
) -> int:
    if skill_or_visual_id <= 0:
        return skill_or_visual_id
    if skill_or_visual_id in existing_skill_ids:
        return skill_or_visual_id
    visual = skillgrp.get(skill_or_visual_id, 0)
    if visual > 0 and visual != skill_or_visual_id and visual in existing_skill_ids:
        return visual
    return skill_or_visual_id


def _global_effect_pack_skill_ids() -> dict[str, list[int]]:
    import re

    asset = ROOT / "l2-unity/Assets/Scripts/Database/Effects/GlobalEffect.asset"
    if not asset.is_file():
        return {}
    mapping: dict[str, list[int]] = {}
    current_id: int | None = None
    for line in asset.read_text(encoding="utf-8").splitlines():
        m_id = re.match(r"^\s*- id: (\d+)\s*$", line)
        if m_id:
            current_id = int(m_id.group(1))
            continue
        m_comment = re.match(r"^\s*comment: (\S+)_composite\.prefab\s*$", line)
        if m_comment and current_id is not None:
            mapping.setdefault(m_comment.group(1), []).append(current_id)
    return mapping


def composite_skill_class_pairs() -> set[tuple[int, str]]:
    """(skill_visual_id, effect_class_short) pairs required by committed composite packs."""
    import re

    effects = ROOT / "l2-unity/Assets/Resources/Data/Effects"
    ge_map = _global_effect_pack_skill_ids()
    skillgrp = _load_skillgrp_visual_map()
    _, existing_rows = parse_launch_tsv(TSV)
    existing_skill_ids = {r.skill_id for r in existing_rows}
    by_skill_class: set[tuple[int, str]] = {
        (r.skill_id, r.effect_class.replace("LineageEffect.", "").lower()) for r in existing_rows
    }
    pairs: set[tuple[int, str]] = set()
    for pack in effects.iterdir():
        if not pack.is_dir():
            continue
        match = re.search(r"_v(\d+)$", pack.name)
        if not match:
            continue
        suffix_id = int(match.group(1))
        preferred_id = ge_map[pack.name][0] if pack.name in ge_map else suffix_id
        launch_table_id = _resolve_launch_table_id(
            preferred_id, existing_skill_ids, skillgrp
        )
        if (
            launch_table_id == preferred_id
            and preferred_id not in existing_skill_ids
            and suffix_id in existing_skill_ids
        ):
            launch_table_id = suffix_id
        part_names = _composite_part_names(pack)
        if part_names:
            launch_classes = [launch_class_for_composite_part(pack, name) for name in part_names]
            if pack.name not in ge_map and not all(
                (launch_table_id, cls) in by_skill_class for cls in launch_classes
            ):
                continue
            for cls in launch_classes:
                pairs.add((launch_table_id, cls))
            continue
        uc_paths = list(pack.glob("*.uc"))
        for sub in pack.iterdir():
            if sub.is_dir():
                uc_paths.extend(sub.glob("*.uc"))
        for uc in uc_paths:
            pairs.add((launch_table_id, uc.stem.lower()))
    return pairs


def load_manual_append(path: Path) -> list[Row]:
    if not path.is_file():
        return []
    out: list[Row] = []
    for line in path.read_text(encoding="utf-8").splitlines():
        if not line.strip() or line.startswith("#"):
            continue
        cols = line.split("\t")
        if len(cols) < 3:
            continue
        try:
            sid = int(cols[0])
        except ValueError:
            continue
        out.append(
            Row(
                skill_id=sid,
                phase=cols[1].strip(),
                effect_class=normalize_class(cols[2].strip()),
                attach_on=cols[3].strip() if len(cols) > 3 else "",
                bone=cols[4].strip() if len(cols) > 4 else "",
                spawn_delay=cols[5].strip() if len(cols) > 5 else "",
                scale=cols[6].strip() if len(cols) > 6 else "",
                on_target=cols[7].strip() if len(cols) > 7 else "",
            )
        )
    return out


def load_tsv_dict(path: Path) -> list[dict]:
    lines = path.read_text(encoding="utf-8").splitlines()
    if not lines:
        return []
    header = lines[0].split("\t")
    out: list[dict] = []
    for line in lines[1:]:
        if not line.strip():
            continue
        cols = line.split("\t")
        out.append({header[i]: cols[i] if i < len(cols) else "" for i in range(len(header))})
    return out


def h5_only_reason(skill_id: int, effect_class: str) -> str:
    short = effect_class.replace("LineageEffect.", "")
    return (
        f"IL skill.usk has no SkillVisualEffect row for visual id {skill_id} "
        f"(skillgrp visual/desc empty or ani-only); H5 LineageSkillEffect.u:l2_{skill_id}_skill "
        f"lists {short} with the same phase/timing as retail IL fly/impact family "
        f"(see l2-unity/docs/interlude-ref/skill-fly-effects.md and skill-effects-h5-map.csv)."
    )


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument(
        "--write",
        action="store_true",
        help="Append new rows to skill-effects.tsv (default: report only).",
    )
    args = parser.parse_args()

    if not TSV.is_file():
        print(f"missing {TSV}", file=sys.stderr)
        return 1

    prefix, existing = parse_launch_tsv(TSV)
    by_key = {r.key(): r for r in existing}

    engine_rows: list[Row] = []
    for rec in load_tsv_dict(ENGINE):
        r = row_from_engine(rec)
        if r:
            engine_rows.append(r)

    h5_rows: list[Row] = []
    for rec in load_tsv_dict(H5):
        r = row_from_h5(rec)
        if r:
            h5_rows.append(r)

    composite_pairs = composite_skill_class_pairs()
    interlude_keys = {r.key() for r in engine_rows}
    append: list[Row] = []
    h5_only_records: list[tuple[Row, str]] = []
    conflicts: list[str] = []
    skipped_existing = 0

    for cand in engine_rows:
        k = cand.key()
        short = cand.effect_class.replace("LineageEffect.", "").lower()
        if (cand.skill_id, short) not in composite_pairs and k not in by_key:
            continue
        if k in by_key:
            diffs = fields_differ(by_key[k], cand)
            if diffs:
                conflicts.append(
                    f"INTERLUDE vs existing key={k}: " + "; ".join(diffs)
                )
            skipped_existing += 1
            continue
        if k not in {a.key() for a in append}:
            append.append(cand)

    manual_path = ROOT / "l2-unity/docs/interlude-ref/skills/skill-effects-launch-manual-append.tsv"
    manual_rows = load_manual_append(manual_path)

    for cand in manual_rows:
        k = cand.key()
        if k in by_key or k in {a.key() for a in append}:
            if k in by_key:
                diffs = fields_differ(by_key[k], cand)
                if diffs:
                    conflicts.append(f"MANUAL vs existing key={k}: " + "; ".join(diffs))
            continue
        append.append(cand)

    for cand in h5_rows:
        k = cand.key()
        short = cand.effect_class.replace("LineageEffect.", "").lower()
        if (cand.skill_id, short) not in composite_pairs:
            continue
        if k in by_key or k in {a.key() for a in append}:
            if k in by_key:
                diffs = fields_differ(by_key[k], cand)
                if diffs and k not in interlude_keys:
                    conflicts.append(f"H5 vs existing key={k}: " + "; ".join(diffs))
            continue
        if k in interlude_keys:
            continue
        append.append(cand)
        short = cand.effect_class.replace("LineageEffect.", "")
        h5_only_records.append((cand, h5_only_reason(cand.skill_id, short)))

    report_lines = [
        "sync_skill_effects_launch_table.py report",
        f"existing_rows={len(existing)}",
        f"append_interlude={sum(1 for r in append if r.key() in interlude_keys)}",
        f"append_h5_only={sum(1 for r in append if r.key() not in interlude_keys)}",
        f"conflicts={len(conflicts)}",
        "",
    ]
    if conflicts:
        report_lines.append("=== Conflicts (not overwritten) ===")
        report_lines.extend(conflicts)
        report_lines.append("")
    if append:
        report_lines.append("=== Rows to append ===")
        for r in sorted(append, key=lambda x: (x.skill_id, x.phase, x.effect_class)):
            src = "interlude" if r.key() in interlude_keys else "h5-only"
            report_lines.append("\t".join(r.to_tsv_fields()) + f"\t# source={src}")
        report_lines.append("")

    REPORT.parent.mkdir(parents=True, exist_ok=True)
    REPORT.write_text("\n".join(report_lines) + "\n", encoding="utf-8")
    print(REPORT.read_text(encoding="utf-8"))

    if h5_only_records or args.write:
        H5_ONLY_DOC.parent.mkdir(parents=True, exist_ok=True)
        with H5_ONLY_DOC.open("w", encoding="utf-8", newline="") as fh:
            w = csv.writer(fh, delimiter="\t", lineterminator="\n")
            w.writerow(
                [
                    "skill_id",
                    "phase",
                    "effect_class",
                    "reason",
                    "interlude_absent_because",
                ]
            )
            for row, reason in sorted(
                h5_only_records, key=lambda t: (t[0].skill_id, t[0].phase, t[0].effect_class)
            ):
                w.writerow(
                    [
                        row.skill_id,
                        row.phase,
                        row.effect_class,
                        reason,
                        "no matching row in skill-effects-engine.tsv",
                    ]
                )

    if args.write and append:
        with TSV.open("a", encoding="utf-8") as fh:
            for r in sorted(append, key=lambda x: (x.skill_id, x.phase, x.effect_class)):
                fh.write("\n" + "\t".join(r.to_tsv_fields()))
        print(f"appended {len(append)} rows to {TSV}", file=sys.stderr)

    return 0


if __name__ == "__main__":
    raise SystemExit(main())