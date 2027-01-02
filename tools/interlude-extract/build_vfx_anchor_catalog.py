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
    return (delay_f, delay)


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


def _generator_spawn_attachment(
    *,
    has_attach: bool,
    attach_on: int,
    phase: str,
    effect_class: str,
    on_target: bool,
) -> str:
    suffix = _effect_suffix(effect_class)
    if suffix == "_ta" and phase in ("ShotAction", "ExplosionAction"):
        return "TargetCenter"
    if on_target:
        return "TargetCenter"
    if not has_attach:
        attach_on = 0
    if attach_on == 9:
        return "TrailRules"
    if attach_on == 0:
        return "TargetCenter" if on_target else "CasterRoot"
    if attach_on == 1:
        return "CasterPosition"
    if attach_on == 2:
        return "WeaponSocket"
    if attach_on == 3:
        return "LeftWeaponSocket"
    if attach_on in (7, 8, 101, 102):
        return "NamedBone"
    return f"AttachOn={attach_on}"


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


def _compute_attach_sync_changes_vs_file(
    baseline_groups: dict[tuple[int, str, str], list[list[str]]],
    p_header: list[str],
    p_rows: list[list[str]],
) -> list[tuple]:
    pcol = {n: i for i, n in enumerate(p_header)}
    placement_groups: dict[tuple[int, str, str], list[list[str]]] = defaultdict(list)
    for r in p_rows:
        if not r[pcol["effect_class"]].strip():
            continue
        placement_groups[_placement_group_key(r, pcol)].append(r)

    changed: list[tuple] = []
    for group, place_rows in placement_groups.items():
        if group not in baseline_groups:
            continue
        dev_cols = baseline_groups[group]
        if len(dev_cols) == 1:
            pf = _coalesce_placement_for_single_launch(place_rows, pcol, group)
            pairs = [(dev_cols[0], pf)]
        elif len(dev_cols) == len(place_rows):
            ps = sorted(place_rows, key=lambda r: _placement_sort_key(r, pcol))
            ds = sorted(dev_cols, key=_launch_sort_key)
            pairs = list(zip(ds, [_placement_row_fields(r, pcol, group) for r in ps], strict=True))
        else:
            continue
        for cols, pf in pairs:
            before = cols[3] if len(cols) > 3 else ""
            if before == str(pf["attach"]):
                continue
            on_tgt = _launch_defaults_on_target(group[1], cols[7] if len(cols) > 7 else "")
            before_anchor = _generator_spawn_attachment(
                has_attach=before.strip() != "",
                attach_on=int(before) if before.strip() else 0,
                phase=group[1],
                effect_class=group[2],
                on_target=on_tgt,
            )
            after_anchor = _generator_spawn_attachment(
                has_attach=True,
                attach_on=pf["attach"],
                phase=group[1],
                effect_class=group[2],
                on_target=_launch_defaults_on_target(group[1], pf["on_target"]),
            )
            changed.append(
                (
                    group[0],
                    group[1],
                    short_effect(group[2]),
                    before or "<empty>",
                    str(pf["attach"]),
                    before_anchor,
                    after_anchor,
                )
            )
    return changed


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
            targets = sorted(launch_slices, key=_launch_sort_key)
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
            on_tgt = _launch_defaults_on_target(group[1], cols[7] if len(cols) > 7 else "")
            before_anchor = _generator_spawn_attachment(
                has_attach=before_has,
                attach_on=int(before_attach) if before_has else 0,
                phase=group[1],
                effect_class=group[2],
                on_target=on_tgt,
            )
            if before_attach != str(pf["attach"]):
                synced += 1
                after_on_tgt = _launch_defaults_on_target(group[1], pf["on_target"])
                after_anchor = _generator_spawn_attachment(
                    has_attach=True,
                    attach_on=pf["attach"],
                    phase=group[1],
                    effect_class=group[2],
                    on_target=after_on_tgt,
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
        dev_text = subprocess.check_output(
            [
                "git",
                "show",
                "origin/dev:l2-unity/Assets/Editor/L2EffectGenerator/Data/skill-effects.tsv",
            ],
            text=True,
            stderr=subprocess.DEVNULL,
        )
        report_rows = _compute_attach_sync_changes_vs_file(
            _parse_launch_tsv_text(dev_text), p_header, p_rows
        )
    except (subprocess.CalledProcessError, OSError):
        report_rows = changed_rows

    write_phase2_attach_sync_report(placement_groups, data_indices, report_rows)
    print(f"synced launch attach/bone/on_target from placement on {synced} attach column changes")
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
    placement_groups: dict,
    launch_indices: dict,
    changed_rows: list[tuple],
) -> None:
    h5_keys = _load_h5_launch_keys()
    missing = [g for g in placement_groups if g not in launch_indices]
    extra = [g for g in launch_indices if g not in placement_groups]
    extra_h5 = [g for g in extra if g in h5_keys]
    extra_other = [g for g in extra if g not in h5_keys]

    anchor_changed = sum(1 for row in changed_rows if row[5] != row[6])
    if anchor_changed:
        rebake_note = (
            f"Prefab rebake required: **Yes for {anchor_changed} row(s)** where resolved generator spawn "
            "attachment changes (mostly ShotAction `_fl` rows gaining explicit `attach_on=0` with `on_target=0`). "
            f"**No for {len(changed_rows) - anchor_changed} row(s)** where only the TSV documents retail `attach_on` "
            "without changing resolved attachment."
        )
    else:
        rebake_note = (
            "Prefab rebake required: **No** — rows below only added explicit `attach_on` where the "
            "generator already treated omitted attach as default `0`. Resolved spawn attachment is "
            "unchanged before vs after."
        )
    lines = [
        "# Phase 2 attach sync report (#3569)",
        "",
        "Single mechanism: `skill-effects.tsv` is synced from `skill-effect-placement.tsv` "
        "by `build_vfx_anchor_catalog.py` (no runtime overlay, no duplicate StreamingAssets index).",
        "Runtime skill playback reads full placement via `skill-effect-placement.txt` in SkillVisualCatalog.",
        "",
        "## Attach_on TSV sync (generator resolved spawn attachment)",
        "",
        rebake_note,
        "",
        "| skill_id | phase | effect | launch attach before | launch attach after | generator anchor before | generator anchor after |",
        "|---:|---|---|---:|---:|---|---|",
    ]
    for row in sorted(changed_rows):
        lines.append(
            f"| {row[0]} | {row[1]} | `{row[2]}` | {row[3]} | {row[4]} | {row[5]} | {row[6]} |"
        )
    lines.extend(
        [
            "",
            f"Total explicit attach sync rows: **{len(changed_rows)}**",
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
    lines.extend(["", "## Extra launch rows not in Interlude placement", ""])
    lines.append(f"- **{len(extra_h5)}** rows documented as H5-only / manual append")
    lines.append(f"- **{len(extra_other)}** other legacy launch rows (non–Interlude C6)")
    lines.extend(["", "### H5 / manual documented rows (sample)", ""])
    if extra_h5:
        lines.append("| skill_id | phase | effect_class |")
        lines.append("|---:|---|---|")
        for sid, phase, effect in sorted(extra_h5)[:40]:
            lines.append(f"| {sid} | {phase} | `{short_effect(effect)}` |")
        if len(extra_h5) > 40:
            lines.append(f"| … | | ({len(extra_h5) - 40} more in h5-only/manual TSVs) |")
    lines.extend(["", "### Other extra launch rows (sample)", ""])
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
            launch_pairs = sorted(launch_cols, key=_launch_sort_key)
        else:
            raise SystemExit(f"compare: launch/placement row count mismatch for {key}")
        for sample, p in zip(launch_pairs, expected, strict=True):
            if (sample[3] or "") != str(p["attach"]):
                attach_mismatch.append((key, str(p["attach"]), sample[3]))
            launch_bone = sample[4] if len(sample) > 4 else ""
            if (launch_bone or "").strip() != (p["bone"] or "").strip():
                bone_mismatch.append((key, p["bone"], launch_bone))
            launch_ot = sample[7] if len(sample) > 7 else ""
            if (launch_ot or "0") != (p["on_target"] or "0"):
                target_mismatch.append((key, p["on_target"], launch_ot))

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
        f"- Launch keys not in placement (H5/manual/legacy): **{len(extra_in_launch)}**",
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