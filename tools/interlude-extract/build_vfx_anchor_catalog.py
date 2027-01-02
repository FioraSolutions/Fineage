#!/usr/bin/env python3
"""Build the Interlude C6 VFX anchor catalog (#3569): skills, anim notifies, NPC persistent FX.

Reads committed lossless dumps (skill.usk, lineageeffect.u, world/anims/*.ukx.json.gz,
npcgrp.tsv, anim-sequence-notifies) — does not require Cruma or the game client at runtime.

Regenerate skill rows first when usk dumps change:
  python3 tools/interlude-extract/build_skill_effect_placement.py
  python3 tools/interlude-extract/build_vfx_anchor_catalog.py

Outputs under l2-unity/docs/interlude-ref/vfx-anchors/ (see SPEC_INTERLUDE_C6.md).
"""
from __future__ import annotations

import csv
import gzip
import json
import re
import subprocess
from collections import Counter, defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
DOCS = ROOT / "l2-unity/docs/interlude-ref"
OUT = DOCS / "vfx-anchors"
SKILL_PLACEMENT = DOCS / "skills/skill-effect-placement.tsv"
SKILL_EFFECTS_TSV = ROOT / "l2-unity/Assets/Editor/L2EffectGenerator/Data/skill-effects.tsv"
STREAM_PLACEMENT = (
    ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/SkillVisual/skill-effect-placement.txt"
)
PHASE2_ATTACH_REPORT = OUT / "phase2-attach-sync-report.md"
PHASE2_BASELINE_SHA = OUT / "phase2-attach-sync-baseline.sha"
PHASE2_EDITMODE_COUNTS = OUT / "phase2-editmode-expected-counts.json"
LAUNCH_TSV_GIT_PATH = "l2-unity/Assets/Editor/L2EffectGenerator/Data/skill-effects.tsv"
H5_ONLY_TSV = DOCS / "skills/skill-effects-launch-h5-only.tsv"
H5_MANUAL_TSV = DOCS / "skills/skill-effects-launch-manual-append.tsv"
ANIM_NOTIFY_TSV = ROOT / "l2-unity/Assets/StreamingAssets/Data/Meta/AnimNotifies/anim-sequence-notifies.tsv"
ANIM_GZ = DOCS / "sounds/anim-sequence-notifies.tsv.gz"
NPCGRP = DOCS / "dats/npcgrp.tsv"
H5_MAP = DOCS / "skill-effects-h5-map.csv"
H5_PLACEMENT = DOCS / "skill-effects-h5-placement.tsv"
SKILLGRP = DOCS / "dats/skillgrp.tsv"

VISUAL_ATTACH = [0, 2, 3, 7, 8, 9, 101, 102]

PHASE_TO_LAUNCH = {
    "casting": "CastingAction",
    "channeling": "ChannelingAction",
    "preshot": "ShotAction",
    "shot": "ShotAction",
    "explosion": "ExplosionAction",
}

# AnimNotify_Effect.uc defaultproperties
ANIM_NOTIFY_DEFAULTS = {
    "draw_scale": 1.0,
    "draw_scale3d": (1.0, 1.0, 1.0),
    "effect_scale": 1.0,
    "attach": False,
}


def load_tsv(path: Path) -> tuple[list[str], list[list[str]]]:
    lines = path.read_text(encoding="utf-8").splitlines()
    if not lines:
        return [], []
    header = lines[0].split("\t")
    rows = [ln.split("\t") for ln in lines[1:] if ln.strip()]
    return header, rows


def write_tsv(path: Path, header: list[str], rows: list[list[str]]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    body = "\t".join(header) + "\n"
    body += "\n".join("\t".join(r) for r in rows)
    if rows:
        body += "\n"
    path.write_text(body, encoding="utf-8")


def parse_effect_class_ref(ref: str) -> str:
    ref = (ref or "").strip()
    if not ref:
        return ""
    if ":" in ref:
        return ref.split(":")[-1]
    return ref


def prop_bool(p, default: bool) -> tuple[bool, bool]:
    if p is None:
        return default, False
    return bool(p.get("value")), True


def prop_float(p, default=None):
    if p is None:
        return default, False
    v = p.get("value")
    if v is None:
        return default, False
    return float(v), True


def prop_name(p, default: str = "") -> tuple[str, bool]:
    if p is None:
        return default, False
    v = p.get("value")
    if v is None or str(v).lower() == "none":
        return default, False
    return str(v), True


def prop_vec(p) -> tuple[tuple[float, float, float], bool]:
    if p is None:
        return (0.0, 0.0, 0.0), False
    v = p.get("vector") or p.get("value")
    if isinstance(v, dict):
        return (
            float(v.get("x") or 0),
            float(v.get("y") or 0),
            float(v.get("z") or 0),
        ), True
    return (0.0, 0.0, 0.0), False


def prop_rot(p):
    if p is None:
        return None, False
    v = p.get("rotator") or p.get("value")
    if isinstance(v, dict) and any(k in v for k in ("pitch", "yaw", "roll")):
        return (
            int(v.get("pitch") or 0),
            int(v.get("yaw") or 0),
            int(v.get("roll") or 0),
        ), True
    return None, False


def parse_anim_notify_export(exp: dict) -> dict:
    pmap = {p["name"]: p for p in exp.get("properties") or [] if p.get("name")}
    effect_ref = (pmap.get("EffectClass") or {}).get("ref") or (pmap.get("EffectClass") or {}).get("value") or ""
    bone, bone_ser = prop_name(pmap.get("Bone"))
    ox, oy, oz = 0.0, 0.0, 0.0
    off_ser = False
    if "OffsetLocation" in pmap:
        (ox, oy, oz), off_ser = prop_vec(pmap["OffsetLocation"])
    rot = None
    rot_ser = False
    if "OffsetRotation" in pmap:
        rot, rot_ser = prop_rot(pmap["OffsetRotation"])
    attach, attach_ser = prop_bool(pmap.get("Attach"), ANIM_NOTIFY_DEFAULTS["attach"])
    tag, tag_ser = prop_name(pmap.get("Tag"))
    draw, draw_ser = prop_float(pmap.get("DrawScale"), ANIM_NOTIFY_DEFAULTS["draw_scale"])
    ds3 = ANIM_NOTIFY_DEFAULTS["draw_scale3d"]
    ds3_ser = False
    if "DrawScale3D" in pmap:
        ds3, ds3_ser = prop_vec(pmap["DrawScale3D"])
    eff_scale, eff_ser = prop_float(pmap.get("EffectScale"), ANIM_NOTIFY_DEFAULTS["effect_scale"])
    trail, trail_ser = prop_bool(pmap.get("TrailCamera"), False)
    indep, indep_ser = prop_bool(pmap.get("IndependentRotation"), False)
    return {
        "notify_object": exp.get("name") or "",
        "ukx_package": "",
        "effect_class": parse_effect_class_ref(str(effect_ref)),
        "bone": bone,
        "bone_serialized": "1" if bone_ser else "0",
        "offset_x": ox,
        "offset_y": oy,
        "offset_z": oz,
        "offset_serialized": "1" if off_ser else "0",
        "rotation_pitch": "" if rot is None else rot[0],
        "rotation_yaw": "" if rot is None else rot[1],
        "rotation_roll": "" if rot is None else rot[2],
        "rotation_serialized": "1" if rot_ser else "0",
        "attach": "1" if attach else "0",
        "attach_serialized": "1" if attach_ser else "0",
        "tag": tag,
        "tag_serialized": "1" if tag_ser else "0",
        "draw_scale": "" if draw is None else draw,
        "draw_scale_serialized": "1" if draw_ser else "0",
        "draw_scale3d_x": ds3[0],
        "draw_scale3d_y": ds3[1],
        "draw_scale3d_z": ds3[2],
        "draw_scale3d_serialized": "1" if ds3_ser else "0",
        "effect_scale": "" if eff_scale is None else eff_scale,
        "effect_scale_serialized": "1" if eff_ser else "0",
        "trail_camera": "1" if trail else "0",
        "trail_camera_serialized": "1" if trail_ser else "0",
        "independent_rotation": "1" if indep else "0",
        "independent_rotation_serialized": "1" if indep_ser else "0",
    }


_NOTIFY_NUM_RE = re.compile(r"^AnimNotify_Effect(\d+)$")


def print_anim_notify_export_gaps(notify_objects: dict[tuple[str, str], dict]) -> None:
    """Log numbered AnimNotify_Effect export slots absent from UKX dumps (not used by any sequence)."""
    by_pkg: dict[str, list[int]] = defaultdict(list)
    for (pkg, name) in notify_objects:
        m = _NOTIFY_NUM_RE.match(name)
        if m:
            by_pkg[pkg].append(int(m.group(1)))
    for pkg in sorted(by_pkg):
        ids = sorted(by_pkg[pkg])
        present = set(ids)
        missing = [i for i in range(ids[0], ids[-1] + 1) if i not in present]
        if not missing:
            continue
        labels = ", ".join(f"AnimNotify_Effect{n}" for n in missing)
        print(
            f"AnimNotify_Effect skipped ({pkg}.ukx): {labels} — "
            "no export object in committed UKX dump (numeric gap; not referenced by anim sequences)"
        )


def load_anim_notify_objects() -> dict[tuple[str, str], dict]:
    """(package_stem, notify_name) -> placement fields."""
    by_key: dict[tuple[str, str], dict] = {}
    anim_dir = DOCS / "world/anims"
    for gz in sorted(anim_dir.glob("*.ukx.json.gz")):
        pkg = gz.name.replace(".ukx.json.gz", "")
        with gzip.open(gz, "rt", encoding="utf-8") as f:
            data = json.load(f)
        for exp in data.get("exports") or []:
            if exp.get("class") != "AnimNotify_Effect":
                continue
            row = parse_anim_notify_export(exp)
            row["ukx_package"] = pkg
            by_key[(pkg, row["notify_object"])] = row
    return by_key


def anim_notify_sequence_rows(notify_objects: dict[tuple[str, str], dict]) -> list[list[str]]:
    header = [
        "package",
        "animation",
        "sequence",
        "time",
        "notify_object",
        "effect_class",
        "bone",
        "offset_x",
        "offset_y",
        "offset_z",
        "rotation_pitch",
        "rotation_yaw",
        "rotation_roll",
        "attach",
        "tag",
        "draw_scale",
        "draw_scale3d_x",
        "draw_scale3d_y",
        "draw_scale3d_z",
        "effect_scale",
        "trail_camera",
        "independent_rotation",
        "frame_count",
        "rate",
    ]
    src = ANIM_NOTIFY_TSV if ANIM_NOTIFY_TSV.is_file() else None
    if src is None and ANIM_GZ.is_file():
        with gzip.open(ANIM_GZ, "rt", encoding="utf-8") as f:
            raw = f.read().splitlines()
        header_src = raw[0].split("\t")
        data_lines = raw[1:]
    elif src:
        raw = src.read_text(encoding="utf-8").splitlines()
        header_src = raw[0].split("\t")
        data_lines = raw[1:]
    else:
        raise SystemExit("anim-sequence-notifies.tsv missing")
    col = {n: i for i, n in enumerate(header_src)}
    rows_out: list[list[str]] = []
    stats = Counter()
    for line in data_lines:
        if not line.strip():
            continue
        c = line.split("\t")
        cls = c[col["class"]] if "class" in col else ""
        if cls != "AnimNotify_Effect":
            continue
        pkg = c[col["package"]]
        anim = c[col["animation"]]
        seq = c[col["sequence"]]
        tm = c[col["time"]]
        notify = c[col["notify"]]
        key = (pkg, notify)
        obj = notify_objects.get(key)
        if obj is None:
            stats["missing_notify_object"] += 1
            obj = {
                "effect_class": "",
                "bone": "",
                "offset_x": "",
                "offset_y": "",
                "offset_z": "",
                "rotation_pitch": "",
                "rotation_yaw": "",
                "rotation_roll": "",
                "attach": "",
                "tag": "",
                "draw_scale": "",
                "draw_scale3d_x": "",
                "draw_scale3d_y": "",
                "draw_scale3d_z": "",
                "effect_scale": "",
                "trail_camera": "",
                "independent_rotation": "",
            }
        else:
            stats["joined"] += 1
        fc = c[col["frame_count"]] if "frame_count" in col else ""
        rate = c[col["rate"]] if "rate" in col else ""
        rows_out.append(
            [
                pkg,
                anim,
                seq,
                tm,
                notify,
                str(obj["effect_class"]),
                str(obj.get("bone", "")),
                str(obj.get("offset_x", "")),
                str(obj.get("offset_y", "")),
                str(obj.get("offset_z", "")),
                str(obj.get("rotation_pitch", "")),
                str(obj.get("rotation_yaw", "")),
                str(obj.get("rotation_roll", "")),
                str(obj.get("attach", "")),
                str(obj.get("tag", "")),
                str(obj.get("draw_scale", "")),
                str(obj.get("draw_scale3d_x", "")),
                str(obj.get("draw_scale3d_y", "")),
                str(obj.get("draw_scale3d_z", "")),
                str(obj.get("effect_scale", "")),
                str(obj.get("trail_camera", "")),
                str(obj.get("independent_rotation", "")),
                fc,
                rate,
            ]
        )
    print(f"anim-notify-effect sequences: {len(rows_out)} joined={stats['joined']} missing_obj={stats['missing_notify_object']}")
    if stats["missing_notify_object"]:
        print(
            "AnimNotify_Effect sequence bindings with no matching export object — "
            "effect_class/bone columns left empty in anim-notify-effect-sequences.tsv"
        )
    return header, rows_out


def anim_notify_object_tsv(notify_objects: dict[tuple[str, str], dict]) -> tuple[list[str], list[list[str]]]:
    header = [
        "ukx_package",
        "notify_object",
        "effect_class",
        "bone",
        "bone_serialized",
        "offset_x",
        "offset_y",
        "offset_z",
        "offset_serialized",
        "rotation_pitch",
        "rotation_yaw",
        "rotation_roll",
        "rotation_serialized",
        "attach",
        "attach_serialized",
        "tag",
        "tag_serialized",
        "draw_scale",
        "draw_scale_serialized",
        "draw_scale3d_x",
        "draw_scale3d_y",
        "draw_scale3d_z",
        "draw_scale3d_serialized",
        "effect_scale",
        "effect_scale_serialized",
        "trail_camera",
        "trail_camera_serialized",
        "independent_rotation",
        "independent_rotation_serialized",
    ]
    rows: list[list[str]] = []
    for (pkg, name), obj in sorted(notify_objects.items()):
        rows.append(
            [
                pkg,
                name,
                str(obj["effect_class"]),
                str(obj["bone"]),
                obj["bone_serialized"],
                str(obj["offset_x"]),
                str(obj["offset_y"]),
                str(obj["offset_z"]),
                obj["offset_serialized"],
                str(obj["rotation_pitch"]),
                str(obj["rotation_yaw"]),
                str(obj["rotation_roll"]),
                obj["rotation_serialized"],
                obj["attach"],
                obj["attach_serialized"],
                str(obj["tag"]),
                obj["tag_serialized"],
                str(obj["draw_scale"]),
                obj["draw_scale_serialized"],
                str(obj["draw_scale3d_x"]),
                str(obj["draw_scale3d_y"]),
                str(obj["draw_scale3d_z"]),
                obj["draw_scale3d_serialized"],
                str(obj["effect_scale"]),
                obj["effect_scale_serialized"],
                obj["trail_camera"],
                obj["trail_camera_serialized"],
                obj["independent_rotation"],
                obj["independent_rotation_serialized"],
            ]
        )
    print(f"anim-notify-effect objects: {len(rows)}")
    return header, rows


def npc_grp_persistent() -> tuple[list[str], list[list[str]]]:
    header_line = NPCGRP.read_text(encoding="utf-8").splitlines()[0]
    cols = header_line.split("\t")
    col = {n: i for i, n in enumerate(cols)}
    out_header = [
        "npc_tag",
        "mesh",
        "effect",
        "rb_effect_on",
        "rb_effect",
        "rb_effect_fl",
    ]
    rows: list[list[str]] = []
    for line in NPCGRP.read_text(encoding="utf-8").splitlines()[1:]:
        if not line.strip():
            continue
        c = line.split("\t")
        effect = c[col["effect"]].strip() if "effect" in col else ""
        rb_on = c[col["rb_effect_on"]].strip() if "rb_effect_on" in col else ""
        rb = c[col["rb_effect"]].strip() if "rb_effect" in col else ""
        rb_fl = c[col["rb_effect_fl"]].strip() if "rb_effect_fl" in col else ""
        if not any((effect, rb_on, rb, rb_fl)):
            continue
        tag = c[col["tag"]].strip() if "tag" in col else ""
        mesh = c[col["mesh"]].strip() if "mesh" in col else ""
        rows.append([tag, mesh, effect, rb_on, rb, rb_fl])
    print(f"npc-grp persistent effects: {len(rows)}")
    return out_header, rows


def il_h5_fallback_placement() -> tuple[list[str], list[list[str]]]:
    """H5 LineageSkillEffect placement for IL skillgrp rows with empty desc (native-fallback family)."""
    empty_ids: set[int] = set()
    with H5_MAP.open(encoding="utf-8") as f:
        for row in csv.DictReader(f):
            if (row.get("il_skill_name_level1_desc_empty") or "").lower() != "yes":
                continue
            try:
                empty_ids.add(int(row["il_skill_id"]))
            except (KeyError, ValueError):
                continue
    h_header, h_rows = load_tsv(H5_PLACEMENT)
    h_col = {n: i for i, n in enumerate(h_header)}
    out_header = h_header + ["il_empty_desc", "h5_evidence"]
    out_rows: list[list[str]] = []
    for r in h_rows:
        try:
            sid = int(r[h_col["skill_id"]])
        except (ValueError, KeyError):
            continue
        if sid not in empty_ids:
            continue
        cls = r[h_col["class"]] if "class" in h_col else ""
        out_rows.append(r + ["1", f"skill-effects-h5-map.csv empty-desc; class={cls}"])
    print(f"il-empty-desc h5 placement rows: {len(out_rows)} skills={len({int(r[h_col['skill_id']]) for r in out_rows})}")
    return out_header, out_rows


def skill_visual_resolution_index() -> tuple[list[str], list[list[str]]]:
    """skill_id -> skillgrp desc / own usk row / unresolved (lv1)."""
    grp_header, grp_rows = load_tsv(SKILLGRP)
    gcol = {n: i for i, n in enumerate(grp_header)}
    lv1: dict[int, dict] = {}
    for r in grp_rows:
        try:
            sid = int(r[gcol["skill_id"]])
            lv = int(r[gcol["skill_level"]])
        except (KeyError, ValueError):
            continue
        if lv != 1:
            continue
        desc = r[gcol["desc"]].strip().strip("'") if "desc" in gcol else ""
        ani = r[gcol["ani_char"]].strip().strip("'") if "ani_char" in gcol else ""
        lv1[sid] = {"desc": desc, "ani_char": ani}

    usk_ids: set[int] = set()
    if SKILL_PLACEMENT.is_file():
        p_header, p_rows = load_tsv(SKILL_PLACEMENT)
        pcol = {n: i for i, n in enumerate(p_header)}
        for r in p_rows:
            try:
                usk_ids.add(int(r[pcol["skill_id"]]))
            except (KeyError, ValueError):
                continue

    out_header = [
        "skill_id",
        "skillgrp_desc_lv1",
        "skillgrp_ani_char_lv1",
        "has_skill_usk_visual",
        "resolved_visual_key",
        "resolution_source",
    ]
    out_rows: list[list[str]] = []
    for sid in sorted(lv1):
        info = lv1[sid]
        desc = info["desc"]
        has_usk = sid in usk_ids
        if desc:
            key = desc if desc.startswith("skill.") else f"skill.{desc}" if "." not in desc else desc
            source = "skillgrp_desc"
            if not key.startswith("skill."):
                key = desc
        elif has_usk:
            key = f"skill.<package>.{sid}"
            source = "skill_usk_by_id"
        else:
            key = ""
            source = "unresolved_no_desc_no_usk"
        out_rows.append(
            [
                str(sid),
                desc,
                info["ani_char"],
                "1" if has_usk else "0",
                key,
                source,
            ]
        )
    print(f"skill visual resolution index: {len(out_rows)} lv1 skills")
    return out_header, out_rows


def short_effect(name: str) -> str:
    name = (name or "").strip()
    if name.lower().startswith("lineageeffect."):
        return name.split(".", 1)[1]
    return name


def effect_class_launch_name(short: str) -> str:
    short = (short or "").strip()
    if short.lower().startswith("lineageeffect."):
        return short
    return f"LineageEffect.{short}"


def _parse_attach_visual(text: str, *, source: str) -> int:
    text = (text or "").strip()
    if text == "":
        raise SystemExit(f"{source}: attach_on_visual is empty (omitted ≠ zero without explicit 0)")
    try:
        return int(text)
    except ValueError as exc:
        raise SystemExit(f"{source}: attach_on_visual is not an integer: {text!r}") from exc


def _launch_triple_from_cols(cols: list[str]) -> tuple[int, str, str]:
    return (int(cols[0]), cols[1], cols[2])


def _launch_sort_key(cols: list[str]) -> tuple:
    delay = cols[5].strip() if len(cols) > 5 else ""
    try:
        delay_f = float(delay) if delay else 0.0
    except ValueError:
        delay_f = delay
    bone = (cols[4] if len(cols) > 4 else "").strip()
    on_raw = (cols[7] if len(cols) > 7 else "").strip()
    attach = (cols[3] if len(cols) > 3 else "").strip()
    return (delay_f, delay, bone, on_raw, attach)


def _placement_group_key(r: list[str], pcol: dict[str, int]) -> tuple[int, str, str]:
    effect = effect_class_launch_name(r[pcol["effect_class"]].strip())
    phase = PHASE_TO_LAUNCH.get(r[pcol["phase"]], r[pcol["phase"]])
    return (int(r[pcol["skill_id"]]), phase, effect)


def _placement_sort_key(r: list[str], pcol: dict[str, int]) -> tuple:
    delay = r[pcol["spawn_delay"]].strip()
    try:
        delay_f = float(delay) if delay else 0.0
    except ValueError:
        delay_f = delay
    ox = r[pcol["offset_x"]].strip()
    oy = r[pcol["offset_y"]].strip()
    oz = r[pcol["offset_z"]].strip()
    return (delay_f, delay, ox, oy, oz)


def _placement_row_fields(r: list[str], pcol: dict[str, int], group: tuple) -> dict:
    return {
        "attach": _parse_attach_visual(
            r[pcol["attach_on_visual"]], source=f"placement {group} delay={r[pcol['spawn_delay']]}"
        ),
        "bone": (r[pcol["attach_bone_name"]] or "").strip(),
        "on_target": (r[pcol["b_spawn_on_target"]] or "0").strip(),
        "spawn_delay": r[pcol["spawn_delay"]].strip(),
    }


def _coalesce_placement_for_single_launch(rows: list[list[str]], pcol: dict[str, int], group: tuple) -> dict:
    fields = [_placement_row_fields(r, pcol, group) for r in rows]
    attaches = {f["attach"] for f in fields}
    bones = {f["bone"] for f in fields}
    on_targets = {f["on_target"] for f in fields}
    if len(attaches) > 1:
        raise SystemExit(
            f"placement group {group} has conflicting attach_on_visual for one launch row: {sorted(attaches)}"
        )
    if len(bones) > 1:
        raise SystemExit(f"placement group {group} has conflicting attach_bone_name for one launch row: {bones}")
    if len(on_targets) > 1:
        raise SystemExit(
            f"placement group {group} has conflicting b_spawn_on_target for one launch row: {on_targets}"
        )
    return fields[0]


def _effect_suffix(effect_class: str) -> str:
    name = short_effect(effect_class)
    us = name.rfind("_")
    return name[us:] if us >= 0 else ""


def _launch_defaults_on_target(phase: str, on_target_col: str) -> bool:
    if on_target_col.strip():
        return on_target_col.strip() in ("1", "true", "True")
    return phase in ("ShotAction", "ExplosionAction")


def _generator_attach_nine_mirror(phase: str, effect_class: str, on_target_eff: bool) -> str:
    """Mirrors L2EffectSkillLaunchTable.ResolveAttachment attach_on=9 after explicit on_target checks."""
    suffix = _effect_suffix(effect_class)
    if _is_shot_phase(phase) and suffix == "_cs":
        return "CasterTrail"
    if suffix == "_ta":
        if _is_shot_like_impact_phase(phase):
            return "TargetCenter" if on_target_eff else "CasterCenter"
        return "TargetCenter" if on_target_eff else "CasterCenter"
    if _is_shot_like_impact_phase(phase):
        return "TargetTrail"
    if suffix == "_ca":
        return "CasterRoot"
    return "CasterTrail"


def _generator_spawn_attachment(
    *,
    has_attach: bool,
    attach_on: int,
    phase: str,
    effect_class: str,
    on_target_raw: str,
) -> str:
    """Mirrors L2EffectSkillLaunchTable.ResolveAttachment (generator / prefab bake path)."""
    on_eff = _launch_defaults_on_target(phase, on_target_raw)
    explicit_off = (on_target_raw or "").strip() not in ("", "<empty>") and not on_eff
    suffix = _effect_suffix(effect_class)
    if not explicit_off and suffix == "_ta" and phase in ("ShotAction", "ExplosionAction"):
        return "TargetCenter"
    if on_eff:
        return "TargetCenter"
    if not has_attach:
        attach_on = 0
    if attach_on == 9:
        return _generator_attach_nine_mirror(phase, effect_class, on_eff)
    if attach_on == 0:
        return "CasterRoot"
    if attach_on == 1:
        return "CasterPosition"
    if attach_on == 2:
        return "WeaponSocket"
    if attach_on == 3:
        return "LeftWeaponSocket"
    if attach_on in (7, 8, 101, 102):
        return "NamedBone"
    return f"AttachOn={attach_on}"


def _normalize_launch_phase(phase: str) -> str:
    if not phase:
        return ""
    if phase.endswith("Action"):
        return phase[: -len("Action")].lower()
    return phase.lower()


def _is_shot_phase(phase: str) -> bool:
    p = _normalize_launch_phase(phase)
    return p in ("preshot", "shot")


def _is_shot_like_impact_phase(phase: str) -> bool:
    p = _normalize_launch_phase(phase)
    return p in ("preshot", "shot", "explosion", "union_target")


def _is_cast_bound_phase(phase: str) -> bool:
    p = _normalize_launch_phase(phase)
    return p in ("casting", "channeling")


def _runtime_spawn_attachment(
    *,
    phase: str,
    effect_class: str,
    attach_on: int,
    on_target: bool,
    skill_id: int,
) -> str:
    """Mirrors SkillVisualCatalog.TryMapAttach (stationary; no projectile WorldHitPoint)."""
    suffix = _effect_suffix(effect_class)
    if attach_on == 0:
        return "TargetCenter" if on_target else "CasterRoot"
    if attach_on == 1:
        return "CasterPosition"
    if attach_on == 2:
        return "WeaponSocket"
    if attach_on == 3:
        return "LeftWeaponSocket"
    if attach_on in (7, 8, 101, 102):
        return "TargetCenter" if on_target else "CasterCenter"
    if attach_on == 9:
        if _is_shot_phase(phase) and suffix == "_cs":
            return "CasterTrail"
        if suffix == "_ta":
            if _is_shot_like_impact_phase(phase):
                return "TargetCenter" if on_target else "CasterCenter"
            return "TargetCenter" if on_target else "CasterCenter"
        if _is_shot_like_impact_phase(phase):
            return "TargetTrail"
        if suffix == "_ca":
            return "CasterRoot"
        return "CasterTrail"
    return f"AttachOn={attach_on}"


def _launch_row_snapshot(cols: list[str], group: tuple[int, str, str]) -> dict:
    phase = group[1]
    effect = group[2]
    attach_s = cols[3].strip() if len(cols) > 3 else ""
    has_attach = attach_s != ""
    attach_on = int(attach_s) if has_attach else 0
    bone = (cols[4] if len(cols) > 4 else "").strip()
    on_raw = (cols[7] if len(cols) > 7 else "").strip()
    on_eff = _launch_defaults_on_target(phase, on_raw)
    delay = cols[5].strip() if len(cols) > 5 else ""
    on_raw_stored = on_raw or "<empty>"
    gen = _generator_spawn_attachment(
        has_attach=has_attach,
        attach_on=attach_on,
        phase=phase,
        effect_class=effect,
        on_target_raw=on_raw,
    )
    catalog = _runtime_spawn_attachment(
        phase=phase,
        effect_class=effect,
        attach_on=attach_on,
        on_target=on_eff,
        skill_id=group[0],
    )
    return {
        "attach_raw": attach_s or "<empty>",
        "bone": bone,
        "on_target_raw": on_raw_stored,
        "on_target_eff": on_eff,
        "delay": delay or "0",
        "gen_anchor": gen,
        "catalog_attach": catalog,
        "sort": _launch_sort_key(cols),
    }


def _sort_launch_cols_stable(cols_list: list[list[str]]) -> list[list[str]]:
    return [cols for _, cols in sorted(enumerate(cols_list), key=lambda t: (_launch_sort_key(t[1]), t[0]))]


def _validate_launch_zip_ties(cols_list: list[list[str]], group: tuple) -> None:
    """Same launch sort key twice is only allowed when attach/bone/on_target match (offsets may differ in placement)."""
    by_key: dict[tuple, list[dict]] = defaultdict(list)
    for cols in cols_list:
        snap = _launch_row_snapshot(cols, group)
        by_key[snap["sort"]].append(snap)
    for sort_k, snaps in by_key.items():
        if len(snaps) <= 1:
            continue
        for field in ("attach_raw", "bone", "on_target_raw"):
            vals = {s[field] for s in snaps}
            if len(vals) > 1:
                raise SystemExit(
                    f"launch group {group} has {len(snaps)} rows sharing launch sort {sort_k!r} "
                    f"but differing {field}: {sorted(vals)}"
                )


def _categorize_launch_row_change(before: dict, after: dict) -> str:
    tags: list[str] = []
    if before["attach_raw"] != after["attach_raw"]:
        tags.append("attach_column")
    if before["on_target_raw"] != after["on_target_raw"]:
        tags.append("on_target_column")
    if before["bone"] != after["bone"]:
        tags.append("bone_column")
    if before["on_target_eff"] != after["on_target_eff"]:
        tags.append("on_target_effective")
    if before["gen_anchor"] != after["gen_anchor"]:
        tags.append("generator_anchor")
    if before["catalog_attach"] != after["catalog_attach"]:
        tags.append("catalog_attach")
    if not tags:
        return "other"
    if before["gen_anchor"] != after["gen_anchor"] and before["attach_raw"] == after["attach_raw"]:
        return "anchor_shift_on_target"
    if (
        before["attach_raw"] != after["attach_raw"]
        and before["gen_anchor"] == after["gen_anchor"]
        and before["catalog_attach"] == after["catalog_attach"]
    ):
        return "attach_documentation_only"
    return "+".join(tags)


def _read_pinned_baseline_launch_tsv() -> tuple[str, str]:
    if PHASE2_BASELINE_SHA.is_file():
        sha = PHASE2_BASELINE_SHA.read_text(encoding="utf-8").splitlines()[0].strip()
    else:
        sha = subprocess.check_output(["git", "rev-parse", "origin/dev"], text=True, stderr=subprocess.DEVNULL).strip()
        PHASE2_BASELINE_SHA.write_text(sha + "\n", encoding="utf-8")
    text = subprocess.check_output(
        ["git", "show", f"{sha}:{LAUNCH_TSV_GIT_PATH}"],
        text=True,
        stderr=subprocess.DEVNULL,
    )
    return sha, text


def _compute_full_launch_sync_changes(
    baseline_groups: dict[tuple[int, str, str], list[list[str]]],
    current_groups: dict[tuple[int, str, str], list[list[str]]],
    placement_groups: dict,
) -> tuple[list[tuple], Counter, list[tuple]]:
    """All launch rows whose synced columns or resolved anchors differ vs pinned baseline."""
    changed: list[tuple] = []
    categories: Counter = Counter()
    attach_nine_anchor_shifts: list[tuple] = []

    for group in placement_groups:
        if group not in baseline_groups or group not in current_groups:
            continue
        b_rows = _sort_launch_cols_stable(baseline_groups[group])
        c_rows = _sort_launch_cols_stable(current_groups[group])
        if len(b_rows) != len(c_rows):
            raise SystemExit(
                f"baseline/current launch row count mismatch for {group}: "
                f"{len(b_rows)} vs {len(c_rows)}"
            )
        _validate_launch_zip_ties(b_rows, group)
        _validate_launch_zip_ties(c_rows, group)
        for b_cols, c_cols in zip(b_rows, c_rows, strict=True):
            before = _launch_row_snapshot(b_cols, group)
            after = _launch_row_snapshot(c_cols, group)
            if (
                before["attach_raw"] == after["attach_raw"]
                and before["bone"] == after["bone"]
                and before["on_target_raw"] == after["on_target_raw"]
                and before["gen_anchor"] == after["gen_anchor"]
                and before["catalog_attach"] == after["catalog_attach"]
            ):
                continue
            cat = _categorize_launch_row_change(before, after)
            categories[cat] += 1
            changed.append(
                (
                    group[0],
                    group[1],
                    short_effect(group[2]),
                    before["delay"],
                    before["attach_raw"],
                    after["attach_raw"],
                    before["on_target_raw"],
                    after["on_target_raw"],
                    before["gen_anchor"],
                    after["gen_anchor"],
                    before["catalog_attach"],
                    after["catalog_attach"],
                    cat,
                )
            )
            def _raw_attach(raw: str) -> int:
                if raw in ("", "<empty>"):
                    return 0
                return int(raw)

            if (
                _raw_attach(before["attach_raw"]) == 9 or _raw_attach(after["attach_raw"]) == 9
            ) and before["catalog_attach"] != after["catalog_attach"]:
                attach_nine_anchor_shifts.append(
                    (group[0], group[1], short_effect(group[2]), before["catalog_attach"], after["catalog_attach"])
                )
    return changed, categories, attach_nine_anchor_shifts


def _placement_empty_effect_rows(pcol: dict[str, int], p_rows: list[list[str]]) -> list[tuple]:
    rows: list[tuple] = []
    for r in p_rows:
        if r[pcol["effect_class"]].strip():
            continue
        phase = PHASE_TO_LAUNCH.get(r[pcol["phase"]], r[pcol["phase"]])
        rows.append(
            (
                int(r[pcol["skill_id"]]),
                phase,
                int(r[pcol["action_index"]]),
                r[pcol["phase"]],
            )
        )
    return rows


def _multi_row_launch_groups(launch_indices: dict) -> list[tuple[int, str, str, int]]:
    out: list[tuple[int, str, str, int]] = []
    for group, indices in launch_indices.items():
        if len(indices) > 1:
            out.append((group[0], group[1], short_effect(group[2]), len(indices)))
    return sorted(out)


def _estimate_editmode_skip_counts(
    placement_groups: dict,
    launch_groups: dict,
) -> dict[str, int]:
    missing_placement_groups = sum(1 for g in placement_groups if g not in launch_groups)
    extra_launch_only = sum(1 for g in launch_groups if g not in placement_groups)
    skipped_catalog = 0
    for _group, cols_list in launch_groups.items():
        for cols in cols_list:
            attach_s = cols[3].strip() if len(cols) > 3 else ""
            if not attach_s:
                continue
            if _group not in placement_groups:
                skipped_catalog += 1
    return {
        "skipped_missing_placement_groups": missing_placement_groups,
        "extra_launch_only_groups_max": extra_launch_only,
        "skipped_catalog_no_placement_group": skipped_catalog,
    }


def _parse_launch_tsv_text(text: str) -> dict[tuple[int, str, str], list[list[str]]]:
    groups: dict[tuple[int, str, str], list[list[str]]] = defaultdict(list)
    for line in text.splitlines():
        if line.startswith("#") or not line.strip() or line.startswith("skill_id"):
            continue
        c = line.split("\t")
        if len(c) < 3:
            continue
        groups[_launch_triple_from_cols(c)].append(c)
    return groups


def _launch_cols_from_placement_fields(group: tuple[int, str, str], pf: dict) -> list[str]:
    bone = (pf["bone"] or "").strip()
    if pf["attach"] in (0, 9) and not bone:
        bone = ""
    delay = (pf["spawn_delay"] or "").strip()
    if delay in ("0", "0.0"):
        delay = ""
    return [
        str(group[0]),
        group[1],
        group[2],
        str(pf["attach"]),
        bone,
        delay,
        "",
        (pf["on_target"] or "").strip(),
    ]


def _rebuild_launch_data_indices(parsed_lines: list) -> dict[tuple[int, str, str], list[int]]:
    data_indices: dict[tuple[int, str, str], list[int]] = defaultdict(list)
    for i, entry in enumerate(parsed_lines):
        if not isinstance(entry, list) or len(entry) < 3:
            continue
        data_indices[_launch_triple_from_cols(entry)].append(i)
    return data_indices


_PHASE_LAUNCH_ORDER = {
    "CastingAction": 0,
    "ChannelingAction": 1,
    "ShotAction": 2,
    "ExplosionAction": 3,
}


def _launch_row_order_key(cols: list[str]) -> tuple:
    return (
        int(cols[0]),
        _PHASE_LAUNCH_ORDER.get(cols[1], 99),
        cols[2],
        cols[5].strip() if len(cols) > 5 else "",
    )


def _insert_launch_row_after_skill_block(parsed_lines: list, skill_id: int, cols: list[str]) -> None:
    new_key = _launch_row_order_key(cols)
    insert_at = len(parsed_lines)
    saw_skill = False
    for i, entry in enumerate(parsed_lines):
        if not isinstance(entry, list) or not entry or entry[0] != str(skill_id):
            if saw_skill:
                insert_at = i
                break
            continue
        saw_skill = True
        if _launch_row_order_key(entry) > new_key:
            insert_at = i
            break
    parsed_lines.insert(insert_at, cols)


def _placement_fields_for_new_launch_group(
    place_rows: list[list[str]], pcol: dict[str, int], group: tuple
) -> list[dict]:
    place_sorted = sorted(place_rows, key=lambda r: _placement_sort_key(r, pcol))
    if len(place_sorted) == 1:
        return [_placement_row_fields(place_sorted[0], pcol, group)]
    delay_keys = {(r[pcol["spawn_delay"]] or "0").strip() for r in place_sorted}
    if len(delay_keys) == 1:
        return [_coalesce_placement_for_single_launch(place_sorted, pcol, group)]
    return [_placement_row_fields(r, pcol, group) for r in place_sorted]


def _append_missing_placement_launch_groups(
    *,
    placement_groups: dict[tuple[int, str, str], list[list[str]]],
    parsed_lines: list,
    pcol: dict[str, int],
) -> int:
    """Add launch rows for every placement group absent from skill-effects.tsv (generator bake path)."""
    data_indices = _rebuild_launch_data_indices(parsed_lines)
    missing = sorted(g for g in placement_groups if g not in data_indices)
    if not missing:
        return 0
    appended = 0
    for group in missing:
        place_rows = placement_groups[group]
        for pf in _placement_fields_for_new_launch_group(place_rows, pcol, group):
            _insert_launch_row_after_skill_block(
                parsed_lines, group[0], _launch_cols_from_placement_fields(group, pf)
            )
            appended += 1
    return appended


def sync_launch_tsv_from_placement() -> int:
    """Single source: write retail attach/bone/on_target into skill-effects.tsv (generator only)."""
    p_header, p_rows = load_tsv(SKILL_PLACEMENT)
    pcol = {n: i for i, n in enumerate(p_header)}
    placement_groups: dict[tuple[int, str, str], list[list[str]]] = defaultdict(list)
    for r in p_rows:
        effect_short = r[pcol["effect_class"]].strip()
        if not effect_short:
            continue
        placement_groups[_placement_group_key(r, pcol)].append(r)

    lines = SKILL_EFFECTS_TSV.read_text(encoding="utf-8").splitlines()
    data_indices: dict[tuple[int, str, str], list[int]] = defaultdict(list)
    parsed_lines: list = []
    for i, line in enumerate(lines):
        if line.startswith("#") or not line.strip() or line.startswith("skill_id\t"):
            parsed_lines.append(line)
            continue
        cols = line.split("\t")
        if len(cols) < 3:
            parsed_lines.append(line)
            continue
        parsed_lines.append(cols)
        data_indices[_launch_triple_from_cols(cols)].append(len(parsed_lines) - 1)

    appended_groups = _append_missing_placement_launch_groups(
        placement_groups=placement_groups,
        parsed_lines=parsed_lines,
        pcol=pcol,
    )
    if appended_groups:
        data_indices = _rebuild_launch_data_indices(parsed_lines)

    changed_rows: list[tuple] = []
    synced = 0
    for group, indices in data_indices.items():
        if group not in placement_groups:
            continue
        launch_slices = [parsed_lines[i] for i in indices if isinstance(parsed_lines[i], list)]
        place_rows = placement_groups[group]
        if len(launch_slices) == 1:
            field_list = [_coalesce_placement_for_single_launch(place_rows, pcol, group)]
            targets = launch_slices
        elif len(launch_slices) == len(place_rows):
            place_sorted = sorted(place_rows, key=lambda r: _placement_sort_key(r, pcol))
            targets = _sort_launch_cols_stable(launch_slices)
            _validate_launch_zip_ties(targets, group)
            field_list = [_placement_row_fields(r, pcol, group) for r in place_sorted]
        else:
            raise SystemExit(
                f"skill-effects.tsv row count {len(launch_slices)} != placement "
                f"{len(place_rows)} for {group}"
            )

        for cols, pf in zip(targets, field_list, strict=True):
            while len(cols) < 8:
                cols.append("")
            before_attach = cols[3]
            before_has = before_attach.strip() != ""
            ot_col = cols[7] if len(cols) > 7 else ""
            before_anchor = _generator_spawn_attachment(
                has_attach=before_has,
                attach_on=int(before_attach) if before_has else 0,
                phase=group[1],
                effect_class=group[2],
                on_target_raw=ot_col,
            )
            if before_attach != str(pf["attach"]):
                synced += 1
                after_anchor = _generator_spawn_attachment(
                    has_attach=True,
                    attach_on=pf["attach"],
                    phase=group[1],
                    effect_class=group[2],
                    on_target_raw=pf["on_target"],
                )
                changed_rows.append(
                    (
                        group[0],
                        group[1],
                        short_effect(group[2]),
                        before_attach or "<empty>",
                        str(pf["attach"]),
                        before_anchor,
                        after_anchor,
                    )
                )
            cols[3] = str(pf["attach"])
            if pf["attach"] in (0, 9) and not pf["bone"]:
                cols[4] = ""
            else:
                cols[4] = pf["bone"]
            cols[7] = pf["on_target"]

    out: list[str] = []
    for entry in parsed_lines:
        out.append("\t".join(entry) if isinstance(entry, list) else entry)
    SKILL_EFFECTS_TSV.write_text("\n".join(out) + "\n", encoding="utf-8")
    try:
        baseline_sha, baseline_text = _read_pinned_baseline_launch_tsv()
        baseline_groups = _parse_launch_tsv_text(baseline_text)
        current_groups = _parse_launch_tsv_text(SKILL_EFFECTS_TSV.read_text(encoding="utf-8"))
        report_rows, report_categories, attach_nine_shifts = _compute_full_launch_sync_changes(
            baseline_groups, current_groups, placement_groups
        )
    except (subprocess.CalledProcessError, OSError) as exc:
        baseline_sha = "unavailable"
        report_rows = changed_rows
        report_categories = Counter()
        attach_nine_shifts = []

    empty_effect = _placement_empty_effect_rows(pcol, p_rows)
    multi_row = _multi_row_launch_groups(data_indices)
    editmode_counts = _estimate_editmode_skip_counts(
        placement_groups, _parse_launch_tsv_text(SKILL_EFFECTS_TSV.read_text(encoding="utf-8"))
    )
    PHASE2_EDITMODE_COUNTS.write_text(
        json.dumps(editmode_counts, indent=2) + "\n",
        encoding="utf-8",
    )

    write_phase2_attach_sync_report(
        baseline_sha=baseline_sha,
        placement_groups=placement_groups,
        launch_indices=data_indices,
        changed_rows=report_rows,
        categories=report_categories,
        attach_nine_shifts=attach_nine_shifts,
        empty_effect_rows=empty_effect,
        multi_row_groups=multi_row,
        editmode_counts=editmode_counts,
    )
    print(
        f"appended {appended_groups} launch row(s) for placement-only groups; "
        f"synced attach/bone/on_target on {synced} attach column change(s)"
    )
    return synced


def _load_h5_launch_keys() -> set[tuple[int, str, str]]:
    keys: set[tuple[int, str, str]] = set()
    for path in (H5_ONLY_TSV, H5_MANUAL_TSV):
        if not path.is_file():
            continue
        for line in path.read_text(encoding="utf-8").splitlines():
            if line.startswith("#") or not line.strip() or line.startswith("skill_id"):
                continue
            c = line.split("\t")
            if len(c) < 3:
                continue
            keys.add((int(c[0]), c[1], c[2]))
    return keys


def write_phase2_attach_sync_report(
    *,
    baseline_sha: str,
    placement_groups: dict,
    launch_indices: dict,
    changed_rows: list[tuple],
    categories: Counter,
    attach_nine_shifts: list[tuple],
    empty_effect_rows: list[tuple],
    multi_row_groups: list[tuple],
    editmode_counts: dict[str, int],
) -> None:
    h5_keys = _load_h5_launch_keys()
    missing = [g for g in placement_groups if g not in launch_indices]
    extra = [g for g in launch_indices if g not in placement_groups]
    extra_h5 = [g for g in extra if g in h5_keys]
    extra_other = [g for g in extra if g not in h5_keys]

    gen_anchor_changed = sum(1 for row in changed_rows if row[8] != row[9])
    catalog_anchor_changed = sum(1 for row in changed_rows if row[10] != row[11])

    lines = [
        "# Phase 2 attach sync report (#3569)",
        "",
        "Single mechanism: `skill-effects.tsv` is synced from `skill-effect-placement.tsv` "
        "by `build_vfx_anchor_catalog.py` (no runtime overlay, no duplicate StreamingAssets index).",
        "",
        f"**Baseline launch table:** git `{baseline_sha}` (`{LAUNCH_TSV_GIT_PATH}`). "
        f"Pinned in `{PHASE2_BASELINE_SHA.name}` so post-merge regenerations keep the same before/after table.",
        "",
        "## Runtime vs generator prefab bake",
        "",
        "**In-game skill casts:** `SkillVisualPlayback` builds `CompositePart` from `SkillVisualCatalog` "
        "(full `skill-effect-placement.txt`) and **overwrites** `part.spawnAttachmentPoint = action.Attachment` "
        "(see `SkillVisualPlayback.cs` — placement table only; prefab YAML `spawnAttachmentPoint` is not used).",
        "Projectile start height / offsets come from placement (`offset_*`, `b_relative_to_cylinder`) via "
        "`TryResolveOffset`, not from `CasterRoot` feet on the baked prefab alone.",
        "",
        "**L2EffectGenerator / baked prefabs:** `skill-effects.tsv` drives `L2EffectSkillLaunchTable.CreateV2Part` "
        "(Editor-only `#if UNITY_EDITOR`). Generator anchor changes matter for **prefab YAML** and Editor preview, "
        f"not live cast attachment. Generator spawn anchor changed on **{gen_anchor_changed}** of **{len(changed_rows)}** "
        "synced rows → Mac Unity rebake is a **follow-up** for prefab parity, not a gameplay blocker.",
        "",
        "## Change summary (all synced launch rows vs baseline)",
        "",
        f"- Total launch rows with any column or resolved-anchor delta: **{len(changed_rows)}** "
        f"(matches `git diff {baseline_sha}` → current `skill-effects.tsv` interlude-matched rows).",
        f"- Generator resolved anchor changed: **{gen_anchor_changed}**",
        f"- Catalog-resolved attach changed (SkillVisualCatalog rules on launch-row fields; "
        f"live casts read `skill-effect-placement.txt` directly): **{catalog_anchor_changed}**",
        "",
        "### By category",
        "",
    ]
    for cat, count in categories.most_common():
        lines.append(f"- `{cat}`: **{count}**")
    lines.extend(
        [
            "",
            "### `attach_on=9` catalog attach shifts (baseline launch TSV → current)",
            "",
        ]
    )
    if attach_nine_shifts:
        lines.append("| skill_id | phase | effect | catalog before (old launch row) | catalog after |")
        lines.append("|---:|---|---|---|---|")
        for row in attach_nine_shifts:
            lines.append(f"| {row[0]} | {row[1]} | `{row[2]}` | {row[3]} | {row[4]} |")
    else:
        lines.append("**None.** All `attach_on=9` rows keep the same catalog attachment before vs after sync.")
    lines.extend(
        [
            "",
            "## Full before/after table",
            "",
            "| skill_id | phase | effect | spawn_delay | attach before | attach after | on_target before | on_target after | "
            "generator before (old launch row) | generator after (current) | "
            "catalog before (old launch row) | catalog after (current) | change |",
            "|---:|---|---|---:|---:|---:|---|---:|---|---:|---|---:|---|",
        ]
    )
    for row in sorted(changed_rows):
        lines.append(
            f"| {row[0]} | {row[1]} | `{row[2]}` | {row[3]} | {row[4]} | {row[5]} | {row[6]} | {row[7]} | "
            f"{row[8]} | {row[9]} | {row[10]} | {row[11]} | `{row[12]}` |"
        )
    lines.extend(
        [
            "",
            f"## Retail placement groups missing from launch table ({len(missing)})",
            "",
        ]
    )
    if missing:
        lines.append("| skill_id | phase | effect_class |")
        lines.append("|---:|---|---|")
        for sid, phase, effect in sorted(missing):
            lines.append(f"| {sid} | {phase} | `{short_effect(effect)}` |")
    else:
        lines.append("(none)")
    lines.extend(
        [
            "",
            "## Placement LocateEffect rows with empty `effect_class` (not launch keys)",
            "",
            "These are the two skills that explain “9 missing” retail **actions** vs **7** missing launch **groups**:",
            "",
            "| skill_id | launch phase | placement phase | action_index |",
            "|---:|---|---|---:|",
        ]
    )
    for sid, phase, action_idx, place_phase in sorted(empty_effect_rows):
        lines.append(f"| {sid} | {phase} | {place_phase} | {action_idx} |")
    lines.extend(
        [
            "",
            "## Multi-row launch groups (one triple, many placement actions)",
            "",
            "Runtime reads every row from `skill-effect-placement.txt` (offsets/delays differ). "
            "Generator `skill-effects.tsv` keeps one launch row per placement row, zipped by `spawn_delay`.",
            "",
            "| skill_id | phase | effect | launch_row_count |",
            "|---:|---|---:|---:|",
        ]
    )
    for sid, phase, effect, count in multi_row_groups:
        if count < 2:
            continue
        lines.append(f"| {sid} | {phase} | `{effect}` | {count} |")
    lines.extend(["", "## Extra launch groups not in placement TSV", ""])
    lines.append(f"- **{len(extra_h5)}** H5-only / manual documented launch groups")
    lines.append(
        f"- **{len(extra_other)}** Interlude server skill ids **without** a matching `skill.usk` placement row "
        "(still Interlude C6 skills; generator legacy launch data)"
    )
    lines.extend(["", "### H5 / manual documented groups", ""])
    if extra_h5:
        lines.append("| skill_id | phase | effect_class |")
        lines.append("|---:|---|---|")
        for sid, phase, effect in sorted(extra_h5):
            lines.append(f"| {sid} | {phase} | `{short_effect(effect)}` |")
    lines.extend(["", "### Interlude skills without placement row (sample)", ""])
    if extra_other:
        lines.append("| skill_id | phase | effect_class |")
        lines.append("|---:|---|---|")
        for sid, phase, effect in sorted(extra_other)[:40]:
            lines.append(f"| {sid} | {phase} | `{short_effect(effect)}` |")
        if len(extra_other) > 40:
            lines.append(f"| … | | ({len(extra_other) - 40} more) |")
    lines.append("")
    PHASE2_ATTACH_REPORT.write_text("\n".join(lines) + "\n", encoding="utf-8")


def compare_fineage_launch_table() -> str:
    p_header, p_rows = load_tsv(SKILL_PLACEMENT)
    pcol = {n: i for i, n in enumerate(p_header)}
    placement_groups: dict[tuple[int, str, str], list[list[str]]] = defaultdict(list)
    for r in p_rows:
        if not r[pcol["effect_class"]].strip():
            continue
        placement_groups[_placement_group_key(r, pcol)].append(r)

    launch_groups = _parse_launch_tsv_text(SKILL_EFFECTS_TSV.read_text(encoding="utf-8"))

    missing_in_launch = []
    attach_mismatch = []
    bone_mismatch = []
    target_mismatch = []
    extra_in_launch = []

    for key, place_rows in placement_groups.items():
        if key not in launch_groups:
            missing_in_launch.append(key)
            continue
        launch_cols = launch_groups[key]
        if len(launch_cols) == 1:
            expected = [_coalesce_placement_for_single_launch(place_rows, pcol, key)]
            launch_pairs = launch_cols
        elif len(launch_cols) == len(place_rows):
            expected = [
                _placement_row_fields(r, pcol, key)
                for r in sorted(place_rows, key=lambda r: _placement_sort_key(r, pcol))
            ]
            launch_pairs = _sort_launch_cols_stable(launch_cols)
        else:
            raise SystemExit(f"compare: launch/placement row count mismatch for {key}")
        for sample, p in zip(launch_pairs, expected, strict=True):
            if (sample[3] or "") != str(p["attach"]):
                attach_mismatch.append((key, str(p["attach"]), sample[3]))
            launch_bone = sample[4] if len(sample) > 4 else ""
            if (launch_bone or "").strip() != (p["bone"] or "").strip():
                bone_mismatch.append((key, p["bone"], launch_bone))
            launch_ot = sample[7] if len(sample) > 7 else ""
            launch_eff = _launch_defaults_on_target(key[1], launch_ot)
            place_eff = _launch_defaults_on_target(key[1], p["on_target"])
            if launch_eff != place_eff or (launch_ot or "").strip() != (p["on_target"] or "0").strip():
                target_mismatch.append(
                    (
                        key,
                        f"{p['on_target']!r} (effective={place_eff})",
                        f"{launch_ot!r} (effective={launch_eff})",
                    )
                )

    for key in launch_groups:
        if key not in placement_groups:
            extra_in_launch.append(key)

    lines = [
        "# Fineage vs Interlude placement mismatch summary",
        "",
        "Authoritative serialized source: `skills/skill-effect-placement.tsv` (lossless skill.usk dump; not offset math).",
        "Compared target: `Assets/Editor/L2EffectGenerator/Data/skill-effects.tsv` (generator launch table).",
        "",
        "## Counts",
        "",
        f"- Placement groups (skill+phase+effect): **{len(placement_groups)}**",
        f"- Launch table groups: **{len(launch_groups)}**",
        f"- Placement keys missing from launch table: **{len(missing_in_launch)}**",
        f"- Launch keys not in placement TSV (H5/manual + Interlude skills without skill.usk row): **{len(extra_in_launch)}**",
        f"- Attach enum mismatches: **{len(attach_mismatch)}**",
        f"- Bone mismatches: **{len(bone_mismatch)}**",
        f"- on_target mismatches: **{len(target_mismatch)}**",
        "",
        "## Categories",
        "",
        "### Missing from launch table (skill.usk data not in generator TSV)",
        "",
    ]
    if missing_in_launch:
        lines.append("| skill_id | phase | effect |")
        lines.append("|---:|---|---|")
        for sid, phase, effect in sorted(missing_in_launch)[:80]:
            lines.append(f"| {sid} | {phase} | `{effect}` |")
        if len(missing_in_launch) > 80:
            lines.append(f"| … | | ({len(missing_in_launch) - 80} more) |")
    else:
        lines.append("(none)")
    lines.extend(["", "### Attach mismatches", ""])
    if attach_mismatch:
        lines.append("| skill_id | phase | effect | placement attach_on_visual | launch attach_on |")
        lines.append("|---:|---|---|---:|---:|")
        for (sid, phase, effect), pv, lv in sorted(attach_mismatch)[:50]:
            lines.append(f"| {sid} | {phase} | `{effect}` | {pv} | {lv} |")
        if len(attach_mismatch) > 50:
            lines.append(f"| … | | | | ({len(attach_mismatch) - 50} more) |")
    else:
        lines.append("(none)")
    lines.extend(
        [
            "",
            "### Fields present in placement but absent from launch TSV",
            "",
            "The launch table has no columns for `offset_*`, `b_relative_to_cylinder`, `flying_time`,",
            "`draw_scale`, projectile `Speed`/`AccSpeed`, or actor rotation defaults — runtime must read",
            "`skill-effect-placement.txt` / JSON for those.",
            "",
        ]
    )
    return "\n".join(lines) + "\n"


def write_manifest(stats: dict) -> None:
    manifest = {
        "issue": 3569,
        "interlude_sources": {
            "skill_visual": "Animations/skill.usk (SkillVisualEffect / SkillAction_LocateEffect)",
            "effect_defaults": "system/lineageeffect.u",
            "engine_script": "system/Engine.u (SkillAction_LocateEffect.uc, AnimNotify_Effect.uc)",
            "anim_notifies": "animations/*.ukx MeshAnimation sequences + AnimNotify_Effect exports",
            "npc_persistent": "system/npcgrp.dat -> dats/npcgrp.tsv",
            "il_empty_desc_h5": "skill-effects-h5-placement.tsv (H5 evidence for Engine.dll fallbacks)",
        },
        "outputs": {
            "spec": "vfx-anchors/SPEC_INTERLUDE_C6.md",
            "skill_placement": "skills/skill-effect-placement.tsv",
            "anim_notify_sequences": "vfx-anchors/anim-notify-effect-sequences.tsv",
            "anim_notify_objects": "vfx-anchors/anim-notify-effect-objects.tsv",
            "npc_persistent": "vfx-anchors/npc-grp-persistent-effects.tsv",
            "il_h5_fallback": "vfx-anchors/il-empty-desc-h5-placement.tsv",
            "skill_resolution": "vfx-anchors/skill-visual-resolution-lv1.tsv",
            "phase2_attach_sync_report": "vfx-anchors/phase2-attach-sync-report.md",
            "fineage_mismatch": "vfx-anchors/fineage-launch-mismatch.md",
        },
        "stats": stats,
    }
    (OUT / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")


def main() -> None:
    if not SKILL_PLACEMENT.is_file():
        raise SystemExit(f"run build_skill_effect_placement.py first; missing {SKILL_PLACEMENT}")
    OUT.mkdir(parents=True, exist_ok=True)

    notify_objects = load_anim_notify_objects()
    print_anim_notify_export_gaps(notify_objects)
    h1, r1 = anim_notify_object_tsv(notify_objects)
    write_tsv(OUT / "anim-notify-effect-objects.tsv", h1, r1)

    h2, r2 = anim_notify_sequence_rows(notify_objects)
    write_tsv(OUT / "anim-notify-effect-sequences.tsv", h2, r2)

    h3, r3 = npc_grp_persistent()
    write_tsv(OUT / "npc-grp-persistent-effects.tsv", h3, r3)

    h4, r4 = il_h5_fallback_placement()
    write_tsv(OUT / "il-empty-desc-h5-placement.tsv", h4, r4)

    h5, r5 = skill_visual_resolution_index()
    write_tsv(OUT / "skill-visual-resolution-lv1.tsv", h5, r5)

    attach_synced = sync_launch_tsv_from_placement()

    mismatch = compare_fineage_launch_table()
    (OUT / "fineage-launch-mismatch.md").write_text(mismatch, encoding="utf-8")

    _, p_rows = load_tsv(SKILL_PLACEMENT)
    stats = {
        "skill_placement_rows": len(p_rows),
        "phase2_attach_sync_rows": attach_synced,
        "anim_notify_objects": len(r1),
        "anim_notify_sequence_bindings": len(r2),
        "npc_persistent_rows": len(r3),
        "il_empty_desc_h5_rows": len(r4),
        "skill_resolution_lv1_rows": len(r5),
        "streaming_placement_matches_docs": STREAM_PLACEMENT.is_file()
        and STREAM_PLACEMENT.read_text(encoding="utf-8") == SKILL_PLACEMENT.read_text(encoding="utf-8"),
    }
    write_manifest(stats)
    print("manifest ->", OUT / "manifest.json")
    print("stats", stats)


if __name__ == "__main__":
    main()