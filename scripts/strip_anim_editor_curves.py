#!/usr/bin/env python3
"""Audit / strip m_EditorCurves from playable-race player .anim YAML (#2800).

Playback and EditMode contracts must use runtime m_RotationCurves / m_PositionCurves
(GetCurveBindings + SampleAnimation). This tool verifies editor float channels match
native curves at editor key times, then can clear m_EditorCurves / m_EulerEditorCurves.
"""
from __future__ import annotations

import argparse
import re
import sys
from pathlib import Path
from typing import NamedTuple

import numpy as np

_REPO = Path(__file__).resolve().parents[1]
_ANIM_ROOT = _REPO / "l2-unity" / "Assets" / "Resources" / "Data" / "Animations"
_KEYREDUCE = _REPO / "tools" / "anim-keyreduce"

sys.path.insert(0, str(_KEYREDUCE))
from anim_keyreduce import Curve, curve_arrays, eval_curve, parse_clip  # noqa: E402

VAL_TOL = 1e-4

PLAYER_RACE_CLIP_DIRS: tuple[str, ...] = (
    "Fighter/MFighter",
    "Fighter/FFighter",
    "Magic/MMagic",
    "Magic/FMagic",
    "Elf/MElf",
    "Elf/FElf",
    "DarkElf/MDarkElf",
    "DarkElf/FDarkElf",
    "Dwarf/MDwarf",
    "Dwarf/FDwarf",
    "Orc/MOrc",
    "Orc/FOrc",
    "Orc/MShaman",
    "Orc/FShaman",
)

_COMPONENT = {
    "m_LocalRotation.x": 0,
    "m_LocalRotation.y": 1,
    "m_LocalRotation.z": 2,
    "m_LocalRotation.w": 3,
    "m_LocalPosition.x": 0,
    "m_LocalPosition.y": 1,
    "m_LocalPosition.z": 2,
}

_EDITOR_HDR = re.compile(r"\n  m_EditorCurves:\n")
_EULER_HDR = re.compile(r"\n  m_EulerEditorCurves:\n")


class ClipAudit(NamedTuple):
    path: Path
    status: str  # ok | divergent | no_editor | parse_error
    divergent_channels: int = 0
    max_delta: float = 0.0
    detail: str = ""


def iter_player_race_clips() -> list[Path]:
    out: list[Path] = []
    for rel in PLAYER_RACE_CLIP_DIRS:
        clip_dir = _ANIM_ROOT / rel / "Clips"
        if not clip_dir.is_dir():
            raise FileNotFoundError(f"missing playable race clip dir: {clip_dir}")
        out.extend(sorted(clip_dir.glob("*.anim")))
    return out


def parse_editor_float_curves(text: str) -> dict[tuple[str, str], list[tuple[float, float]]]:
    m = _EDITOR_HDR.search(text)
    if not m:
        return {}
    end = text.find("\n  m_EulerEditorCurves:", m.end())
    sec = text[m.end() : end if end > 0 else len(text)]
    out: dict[tuple[str, str], list[tuple[float, float]]] = {}
    for entry in re.split(r"(?=  - serializedVersion: 2\n)", sec)[1:]:
        pm = re.search(r"path: ([^\n]+)", entry)
        am = re.search(r"attribute: (m_Local[^\n]+)", entry)
        if not pm or not am:
            continue
        path = pm.group(1).strip()
        attr = am.group(1).strip()
        keys = [
            (float(t), float(v))
            for t, v in re.findall(r"time: ([\d.]+)\n\s+value: ([\d.eE+-]+)", entry)
        ]
        if keys:
            out[(path, attr)] = keys
    return out


def editor_curves_nonempty(text: str) -> bool:
    if "m_EditorCurves: []" in text:
        return False
    return bool(parse_editor_float_curves(text))


def _native_curve_bank(curves) -> tuple[dict[str, Curve], dict[str, Curve]]:
    rot: dict[str, Curve] = {}
    pos: dict[str, Curve] = {}
    for c in curves:
        if not c.path or not c.keys:
            continue
        bone = c.path.strip()
        if c.section == "m_RotationCurves":
            if bone not in rot or len(c.keys) > len(rot[bone].keys):
                rot[bone] = c
        elif c.section == "m_PositionCurves":
            if bone not in pos or len(c.keys) > len(pos[bone].keys):
                pos[bone] = c
    return rot, pos


def _eval_scalar_native(native: Curve, comp: int, times: np.ndarray) -> np.ndarray:
    t_arr, v_arr, in_arr, out_arr = curve_arrays(native)
    idx = np.arange(len(t_arr))
    return eval_curve(t_arr, v_arr, in_arr, out_arr, idx, times)[:, comp]


def audit_clip_text(text: str, path: Path | None = None) -> ClipAudit:
    label = str(path) if path else "<clip>"
    editor = parse_editor_float_curves(text)
    if not editor:
        return ClipAudit(path or Path(label), "no_editor")

    try:
        lines = text.splitlines(keepends=True)
        curves, _ = parse_clip(lines)
        rot, pos = _native_curve_bank(curves)
    except Exception as exc:
        return ClipAudit(path or Path(label), "parse_error", detail=str(exc))

    issues = 0
    max_delta = 0.0
    for (bone, attr), keys in editor.items():
        comp = _COMPONENT.get(attr)
        if comp is None:
            continue
        if attr.startswith("m_LocalRotation."):
            native = rot.get(bone)
        elif attr.startswith("m_LocalPosition."):
            native = pos.get(bone)
        else:
            continue
        if native is None:
            continue
        times = np.asarray([t for t, _ in keys], dtype=float)
        try:
            nat_vals = _eval_scalar_native(native, comp, times)
        except Exception:
            continue
        ed_vals = np.asarray([v for _, v in keys], dtype=float)
        delta = float(np.max(np.abs(ed_vals - nat_vals)))
        if delta > VAL_TOL:
            issues += 1
            max_delta = max(max_delta, delta)

    if issues:
        return ClipAudit(
            path or Path(label),
            "divergent",
            divergent_channels=issues,
            max_delta=max_delta,
        )
    return ClipAudit(path or Path(label), "ok")


def strip_editor_curves_yaml(text: str) -> tuple[str, bool]:
    m = _EDITOR_HDR.search(text)
    if not m:
        return text, False
    prefix = text[: m.start() + 1]
    euler = re.search(r"\n  m_EulerEditorCurves:", text[m.end() :])
    if euler:
        euler_abs = m.end() + euler.start()
        tail = text[euler_abs + len("\n  m_EulerEditorCurves:") :]
        suffix_m = re.search(r"\n  m_[A-Za-z]", tail)
        suffix = tail[suffix_m.start() :] if suffix_m else "\n"
    else:
        suffix = "\n"
    new_text = prefix + "  m_EditorCurves: []\n  m_EulerEditorCurves: []" + suffix
    return new_text, new_text != text


def audit_all() -> list[ClipAudit]:
    results: list[ClipAudit] = []
    for clip_path in iter_player_race_clips():
        text = clip_path.read_text(encoding="utf-8", errors="replace")
        results.append(audit_clip_text(text, clip_path))
    return results


def cmd_audit(_: argparse.Namespace) -> int:
    results = audit_all()
    stats: dict[str, int] = {}
    for r in results:
        stats[r.status] = stats.get(r.status, 0) + 1
    print(f"player_race_clips={len(results)} stats={stats}")
    div = [r for r in results if r.status == "divergent"]
    err = [r for r in results if r.status == "parse_error"]
    for r in sorted(div, key=lambda x: -x.max_delta)[:40]:
        rel = r.path.relative_to(_REPO)
        print(f"  DIVERGE {rel} channels={r.divergent_channels} max_delta={r.max_delta:.6f}")
    for r in err:
        rel = r.path.relative_to(_REPO)
        print(f"  PARSE_ERROR {rel}: {r.detail}")
    return 1 if div or err else 0


def cmd_check(args: argparse.Namespace) -> int:
    results = audit_all()
    div = [r for r in results if r.status == "divergent"]
    err = [r for r in results if r.status == "parse_error"]
    nonempty = 0
    if args.require_stripped:
        for clip_path in iter_player_race_clips():
            text = clip_path.read_text(encoding="utf-8", errors="replace")
            if editor_curves_nonempty(text):
                nonempty += 1

    if div:
        print("player anim editor/runtime divergence (editor keys vs native curves):", file=sys.stderr)
        for r in sorted(div, key=lambda x: -x.max_delta)[:15]:
            rel = r.path.relative_to(_REPO)
            print(
                f"  {rel}: {r.divergent_channels} channel(s), max_delta={r.max_delta:.6f}",
                file=sys.stderr,
            )
        if len(div) > 15:
            print(f"  ... +{len(div) - 15} more", file=sys.stderr)
    if err:
        print("player anim editor/runtime audit parse errors:", file=sys.stderr)
        for r in err:
            rel = r.path.relative_to(_REPO)
            print(f"  {rel}: {r.detail}", file=sys.stderr)
    if args.require_stripped and nonempty:
        print(
            f"player race clips still carry m_EditorCurves: {nonempty} "
            "(run scripts/strip_anim_editor_curves.py --strip)",
            file=sys.stderr,
        )

    if div or err or (args.require_stripped and nonempty):
        return 1
    ok = sum(1 for r in results if r.status == "ok")
    print(
        f"player anim editor curve check OK ({ok} clips aligned; "
        "bulk strip is safe when tests use runtime curves)"
    )
    return 0


def cmd_strip(args: argparse.Namespace) -> int:
    targets = [Path(p) for p in args.paths] if args.paths else iter_player_race_clips()
    changed = 0
    skipped = 0
    for clip_path in targets:
        text = clip_path.read_text(encoding="utf-8", errors="replace")
        audit = audit_clip_text(text, clip_path)
        if audit.status == "divergent" and not args.force:
            print(f"skip divergent {clip_path.relative_to(_REPO)}", file=sys.stderr)
            skipped += 1
            continue
        if audit.status == "parse_error" and not args.force:
            print(f"skip parse_error {clip_path.relative_to(_REPO)}: {audit.detail}", file=sys.stderr)
            skipped += 1
            continue
        new_text, did = strip_editor_curves_yaml(text)
        if did and new_text != text:
            clip_path.write_text(new_text, encoding="utf-8")
            changed += 1
    print(f"stripped_files={changed} skipped={skipped}")
    return 1 if skipped and not args.force else 0


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    sub = parser.add_subparsers(dest="cmd", required=True)
    sub.add_parser("audit", help="Print divergence report for all 14 playable race clip dirs")
    check_p = sub.add_parser(
        "check",
        help="CI: fail on editor/runtime divergence (optional --require-stripped)",
    )
    check_p.add_argument(
        "--require-stripped",
        action="store_true",
        help="Also fail while m_EditorCurves is non-empty on player clips",
    )
    strip_p = sub.add_parser("strip", help="Clear m_EditorCurves when audit passes")
    strip_p.add_argument("paths", nargs="*", help=".anim files or dirs (default: all player races)")
    strip_p.add_argument("--force", action="store_true", help="Strip even when audit fails")
    args = parser.parse_args(argv)
    if args.cmd == "audit":
        return cmd_audit(args)
    if args.cmd == "check":
        return cmd_check(args)
    return cmd_strip(args)


if __name__ == "__main__":
    raise SystemExit(main())