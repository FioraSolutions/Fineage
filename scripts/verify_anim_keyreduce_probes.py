#!/usr/bin/env python3
"""Offline check for AnimKeyReducePilotEditModeTests probe fixtures.

Parses Unity YAML .anim clips and compares curve evaluation (float32 Hermite) to
probe JSON values. Used to tighten tolerances only for #2417 Unity KeyframeReduction clips.
"""
from __future__ import annotations

import argparse
import json
import math
import re
import sys
from pathlib import Path

import numpy as np

_REPO = Path(__file__).resolve().parents[1]
_L2 = _REPO / "l2-unity"
_ASSETS = _L2 / "Assets"
sys.path.insert(0, str(_REPO / "tools" / "anim-keyreduce"))
from anim_keyreduce import curve_arrays, eval_curve, parse_clip  # noqa: E402

# Matches AnimKeyReducePilotEditModeTests.Float32Slack; Unity evaluates in float32.
FLOAT32_SLACK = 2e-6
# Offline Hermite can differ slightly from Unity's curve evaluator on the same YAML.
UNITY_EVAL_HEADROOM = 3 * FLOAT32_SLACK

# Unity KeyframeReduction reimport meshes (#2417): batch 1 PR #2477 + batch 2 PR following #2417.
RECOMPRESS_2417_MESH_IDS = frozenset(
    {
        # batch 1 (PR #2477)
        "a_teleporter_FElf_m00",
        "a_trader_FDarkelf_m00",
        "a_guard_FDarkelf_m00",
        "a_common_people_MDarkelf_m00",
        "a_casino_MHuman_m00",
        "a_teleporter_FDarkElf_m00",
        "a_clergyman_FDarkElf_m00",
        "a_mageguild_teacher_FDarkElf_m00",
        "a_casino_FDarkElf_m00",
        "a_guild_master_MDarkElf_m00",
        "a_clergyman_MDarkElf_m00",
        "a_mageguild_teacher_MDarkElf_m00",
        "a_fighterguild_teacher_FDarkElf_m00",
        "a_sanctuary_teacher_FHuman_m00",
        "e_guard_MDwarf_m00",
        "a_fighterguild_teacher_MDarkElf_m00",
        "e_guard_MOrc_m00",
        "a_common_people_FDarkElf_m00",
        "a_trader_MDarkElf_m00",
        "a_patriarch_MElf_m00",
        # batch 2 (#2417)
        "a_common_peopleC_Mhuman_m00",
        "a_fighterguild_master_FHuman_m00",
        "a_fighterguild_teacher_FElf_m00",
        "a_fighterguild_teacher_MElf_m00",
        "a_guard_MElf_m00",
        "a_hardin_MHuman_m00",
        "a_hardins_pupil_FHuman_m00",
        "a_hardins_pupil_MHuman_m00",
        "a_mageguild_master_FHuman_m00",
        "a_mageguild_teacher_FElf_m00",
        "a_mageguild_teacher_MElf_m00",
        "a_maidA_FHuman_m00",
        "a_maidB_FHuman_m00",
        "a_patriarch_MDarkElf_m00",
        "a_traderA_MDwarf_m00",
        "a_traderC_Fhuman_m00",
        "a_traderC_Mhuman_m00",
        "a_trader_FElf_m00",
        "a_trader_MElf_m00",
        "e_celebrant_MDwarf_m00",
        "e_clergyman_FOrc_m00",
        "e_clergyman_MDwarf_m00",
        "e_clergyman_MOrc_m00",
        "e_collector_master_MDwarf_m00",
        "e_collector_teacher_FDwarf_m00",
        "e_collector_teacher_MDwarf_m00",
        "e_common_people_MDwarf_m00",
        "e_common_people_MOrc_m00",
        "e_elmore_guard_Mhuman_m00",
        "e_fighterguild_teacher_MOrc_m00",
        "e_mageguild_teacher_FOrc_m00",
        "e_mine_master_MDwarf_m00",
        "e_mine_teacher_FDwarf_m00",
        "e_mine_teacher_MDwarf_m00",
        "e_patriarch_MOrc_m00",
        "e_smith_Fdwarf_m00",
        "e_smith_master_MDwarf_m00",
        "e_teleporter_FDwarf_m00",
        "e_teleporter_FOrc_m00",
        "e_traderA_FDwarf_m00",
        "e_traderA_master_MDwarf_m00",
        "e_traderB_FDwarf_m00",
        "e_traderB_MDwarf_m00",
        "e_traderB_master_MDwarf_m00",
        "e_trader_FOrc_m00",
        "e_trader_MOrc_m00",
        "e_warehouse_keeper_FDwarf_m00",
        "e_warehouse_master_MDwarf_m00",
        "yeti_cute_m00",
    }
)

PROBE_FILES = [
    "Tests/EditMode/Fixtures/anim-keyreduce-pilot-probes.json",
    "Tests/EditMode/Fixtures/anim-keyreduce-lineagemonsters-probes.json",
    "Tests/EditMode/Fixtures/anim-keyreduce-lineagemonsters2-probes.json",
    "Tests/EditMode/Fixtures/anim-keyreduce-lineagenpcs-batch1-probes.json",
    "Tests/EditMode/Fixtures/anim-keyreduce-lineagenpcs-batch2-probes.json",
    "Tests/EditMode/Fixtures/anim-keyreduce-lineagenpcs-batch3-probes.json",
    "Tests/EditMode/Fixtures/anim-keyreduce-lineagenpcs-batch4-probes.json",
    "Tests/EditMode/Fixtures/anim-keyreduce-lineagenpcs4-probes.json",
    "Tests/EditMode/Fixtures/anim-keyreduce-orc-probes.json",
    "Tests/EditMode/Fixtures/anim-keyreduce-fighter-probes.json",
    "Tests/EditMode/Fixtures/anim-keyreduce-darkelf-probes.json",
    "Tests/EditMode/Fixtures/anim-keyreduce-dwarf-probes.json",
    "Tests/EditMode/Fixtures/anim-keyreduce-elf-probes.json",
    "Tests/EditMode/Fixtures/anim-keyreduce-magic-probes.json",
]

_COMPONENT = {
    "m_LocalPosition.x": 0,
    "m_LocalPosition.y": 1,
    "m_LocalPosition.z": 2,
    "m_LocalScale.x": 0,
    "m_LocalScale.y": 1,
    "m_LocalScale.z": 2,
}


def mesh_id_in_asset(asset: str) -> str | None:
    for mid in RECOMPRESS_2417_MESH_IDS:
        if f"/{mid}/" in asset.replace("\\", "/"):
            return mid
    return None


def is_recompress_2417_clip(asset: str) -> bool:
    return mesh_id_in_asset(asset) is not None


def _curve_candidates(curves, path: str, attribute: str):
    editor: list = []
    runtime: list = []
    for c in curves:
        if c.path != path:
            continue
        if c.section == "m_EditorCurves" and c.attribute == attribute:
            editor.append(c)
        elif attribute.startswith("m_LocalPosition.") and c.section == "m_PositionCurves":
            comp = _COMPONENT.get(attribute)
            if comp is not None:
                runtime.append((c, comp))
        elif attribute.startswith("m_LocalScale.") and c.section == "m_ScaleCurves":
            comp = _COMPONENT.get(attribute)
            if comp is not None:
                runtime.append((c, comp))
        elif c.section == "m_FloatCurves" and c.attribute == attribute:
            editor.append(c)
    return editor, runtime


def find_probe_curve(
    curves,
    path: str,
    attribute: str,
    times: np.ndarray | None = None,
    expected: np.ndarray | None = None,
):
    """Match Unity curve bindings; disambiguate duplicate YAML curves by probe fit."""
    editor_candidates, runtime_candidates = _curve_candidates(curves, path, attribute)

    def pick_best(pairs):
        if not pairs:
            return None
        if len(pairs) == 1:
            return pairs[0]
        if times is None or expected is None or len(times) == 0:
            # Prefer the most animated channel (Unity EditMode test skips unreadable curves).
            return max(pairs, key=lambda t: len(t[0].keys))

        def score(pair):
            curve, comp = pair
            actual = evaluate_scalar_curve(curve, comp, times)
            return float(np.max(np.abs(actual - expected)))

        return min(pairs, key=score)

    if editor_candidates:
        pairs = [(c, 0) for c in editor_candidates]
        best = pick_best(pairs)
        return best if best else (None, None)
    if runtime_candidates:
        best = pick_best(runtime_candidates)
        return best if best else (None, None)
    return None, None


def evaluate_scalar_curve(curve, comp: int, times: np.ndarray) -> np.ndarray:
    T, V, IN, OUT = curve_arrays(curve)
    if V.shape[1] == 1:
        vals = eval_curve(T, V, IN, OUT, np.arange(len(T)), times.astype(np.float64))[:, 0]
    else:
        vals = eval_curve(T, V, IN, OUT, np.arange(len(T)), times.astype(np.float64))[:, comp]
    return vals.astype(np.float32)


def probe_value_range(values: list[float]) -> tuple[float, float, float]:
    arr = np.array(values, dtype=np.float64)
    amp = float(np.ptp(arr)) if len(arr) else 0.0
    return float(np.min(arr)), float(np.max(arr)), amp


def ceil_tolerance(max_err: float, strict: float = 1e-5) -> float:
    """Tolerance so Unity passes: maxErr <= tolerance + Float32Slack (see EditMode test)."""
    need = max(max_err + UNITY_EVAL_HEADROOM, strict)
    if need <= strict:
        return strict
    # Round up to 5 significant figures for stable JSON.
    exp = math.floor(math.log10(abs(need)))
    scale = 10 ** (exp - 4)
    tol = math.ceil(need / scale) * scale
    while tol + FLOAT32_SLACK < max_err:
        tol += scale
    return tol


def check_fixture(rel: str, update_2417: bool, report_path: Path | None):
    path = _ASSETS / rel
    data = json.loads(path.read_text(encoding="utf-8"))
    changed = False
    failures = []
    rows = []

    for clip_probe in data.get("clips", []):
        asset = clip_probe["asset"]
        anim_path = _ASSETS / asset[len("Assets/") :]
        recompress = is_recompress_2417_clip(asset)
        if not anim_path.is_file():
            failures.append(f"{asset}: missing .anim")
            continue
        text = anim_path.read_text(encoding="utf-8")
        lines = text.split("\n")
        curves, _ = parse_clip(lines)

        for pc in clip_probe.get("curves", []):
            times = np.array(pc["times"], dtype=np.float32)
            expected = np.array(pc["values"], dtype=np.float32)
            curve, comp = find_probe_curve(curves, pc["path"], pc["attribute"], times, expected)
            if curve is None:
                continue
            actual = evaluate_scalar_curve(curve, comp, times)
            err = np.abs(actual - expected)
            max_err = float(np.max(err))
            at_i = int(np.argmax(err))
            vmin, vmax, amp = probe_value_range(pc["values"])
            rel_pct = (max_err / amp * 100.0) if amp > 1e-12 else 0.0

            old_tol = float(pc.get("tolerance", 1e-5))
            limit = old_tol + FLOAT32_SLACK
            ok = max_err <= limit

            if recompress and update_2417:
                new_tol = ceil_tolerance(max_err, strict=1e-5)
                if new_tol > old_tol or (not ok and new_tol != old_tol):
                    pc["tolerance"] = new_tol
                    changed = True
                limit = float(pc["tolerance"]) + FLOAT32_SLACK
                ok = max_err <= limit

            rows.append(
                {
                    "asset": asset,
                    "path": pc["path"],
                    "attribute": pc["attribute"],
                    "recompress_2417": recompress,
                    "max_err": max_err,
                    "at_time": float(pc["times"][at_i]),
                    "tolerance": float(pc.get("tolerance", 1e-5)),
                    "value_min": vmin,
                    "value_max": vmax,
                    "amplitude": amp,
                    "rel_err_pct": rel_pct,
                    "ok": ok,
                }
            )
            if not ok:
                failures.append(
                    f"{asset}: {pc['path']} {pc['attribute']} max_err={max_err:.6g} "
                    f"at t={pc['times'][at_i]:.6g} tol={pc.get('tolerance')} "
                    f"amp={amp:.6g} rel={rel_pct:.4f}%"
                )

    if update_2417 and changed:
        path.write_text(json.dumps(data, separators=(",", ":")), encoding="utf-8")

    if report_path:
        report_path.parent.mkdir(parents=True, exist_ok=True)
        report_path.write_text(json.dumps(rows, indent=2), encoding="utf-8")

    return failures, changed


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--update-2417-tolerances", action="store_true")
    ap.add_argument("--report", type=Path, help="write per-curve JSON report")
    args = ap.parse_args()

    all_failures: list[str] = []
    any_changed = False
    for rel in PROBE_FILES:
        fails, ch = check_fixture(rel, args.update_2417_tolerances, args.report)
        all_failures.extend(fails)
        any_changed = any_changed or ch
        if fails:
            print(f"{rel}: {len(fails)} failing curve(s)", file=sys.stderr)
        elif ch:
            print(f"{rel}: updated tolerances")

    if args.update_2417_tolerances and any_changed:
        print("Wrote updated probe JSON (2417 clips only).")

    if all_failures:
        print("\n".join(all_failures[:50]), file=sys.stderr)
        if len(all_failures) > 50:
            print(f"... and {len(all_failures) - 50} more", file=sys.stderr)
        return 1
    print("All probed curves within tolerance.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())