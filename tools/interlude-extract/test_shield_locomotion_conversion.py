#!/usr/bin/env python3
"""Unit tests for UKX→Unity shield quaternion policy (policy epoch 4)."""
from __future__ import annotations

import json
import math
import sys
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(Path(__file__).resolve().parent))
from shield_anim_yaml import (
    RETAIL_LOCOMOTION_CYCLE_FRAMES,
    convert_retail_shield_to_unity,
    find_shield_bone_path,
    qnorm,
    unity_wait_quat_from_clip_text,
)
from patch_shield_locomotion_clips import build_key_times

FIXTURE = REPO / "l2-unity/Assets/Tests/EditMode/Fixtures/shield-locomotion-retail-unity.json"
DEV_FSHAMAN = REPO / "l2-unity/Assets/Tests/EditMode/Fixtures/shield-locomotion-fshaman-run-origin-dev.json"
FSHAMAN_RUN = (
    REPO
    / "l2-unity/Assets/Resources/Data/Animations/Orc/FShaman/Clips/FShaman_m000_b.ao_Run_1HS_FShaman.anim"
)


def angle_deg(a: dict[str, float], b: dict[str, float]) -> float:
    d = abs(sum(a[k] * b[k] for k in "xyzw"))
    return math.degrees(math.acos(min(1.0, d))) * 2.0


def sample_clip_quat_at(yaml: str, bone_path: str, time: float) -> dict[str, float]:
    import re

    curves: dict[str, list[tuple[float, float]]] = {}
    for comp in "xyzw":
        marker = f"    attribute: m_LocalRotation.{comp}\n    path: {bone_path}\n"
        idx = yaml.find(marker)
        if idx < 0:
            raise AssertionError(f"missing curve {comp}")
        chunk = yaml[:idx]
        start = chunk.rfind("      m_Curve:\n")
        seg = yaml[start:idx]
        curves[comp] = [
            (float(m.group(1)), float(m.group(2)))
            for m in re.finditer(r"        time: ([0-9.]+)\n        value: ([^\n]+)", seg)
        ]

    def eval_curve(keys: list[tuple[float, float]], t: float) -> float:
        if t <= keys[0][0]:
            return keys[0][1]
        for i in range(1, len(keys)):
            if t <= keys[i][0]:
                t0, v0 = keys[i - 1]
                t1, v1 = keys[i]
                u = (t - t0) / (t1 - t0) if t1 > t0 else 0.0
                return v0 + (v1 - v0) * u
        return keys[-1][1]

    q = {c: eval_curve(curves[c], time) for c in "xyzw"}
    return qnorm(q)


class ShieldLocomotionConversionTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls) -> None:
        cls.fixture = json.loads(FIXTURE.read_text())

    def test_policy_epoch(self) -> None:
        self.assertEqual(4, self.fixture["policyEpoch"])
        self.assertEqual(20, self.fixture.get("retailLocomotionCycleFrames", 20))

    def test_wait_pose_matches_unity_clip_all_bodies(self) -> None:
        anim_root = REPO / "l2-unity/Assets/Resources/Data/Animations"
        failures: list[str] = []
        for body in self.fixture["bodies"]:
            if "error" in body:
                continue
            race = body["race"]
            wait_name = body["waitClip"]
            fam = body["family"]
            wait_path = anim_root / fam / race / "Clips" / wait_name
            wait_yaml = wait_path.read_text(encoding="utf-8", errors="replace")
            uw = unity_wait_quat_from_clip_text(wait_yaml)
            self.assertIsNotNone(uw, race)
            converted = convert_retail_shield_to_unity(body["retailWait"])
            ang = angle_deg(converted, uw)  # type: ignore[arg-type]
            if ang > 0.05:
                failures.append(f"{race}: {ang:.4f}°")
        if failures:
            self.fail("\n".join(failures))

    def test_fixture_unity_keys_use_direct_conversion(self) -> None:
        for body in self.fixture["bodies"]:
            if "error" in body:
                continue
            for gait, hold in body.get("gaits", {}).items():
                if hold.get("missing"):
                    continue
                for i, uk in enumerate(hold["unityKeys"]):
                    rk = hold["retailKeys"][i]
                    converted = convert_retail_shield_to_unity(rk)
                    ang = angle_deg(converted, uk)
                    self.assertLess(ang, 1.0, f"{body['race']} {gait} key {i}: {ang:.3f}°")

    def test_fshaman_run_times_frame_over_20_with_loop(self) -> None:
        body = next(b for b in self.fixture["bodies"] if b["race"] == "FShaman")
        hold = body["gaits"]["run"]
        clip_end = 0.8333334
        keyframes = build_key_times(clip_end, hold)
        self.assertEqual(21, len(keyframes))
        self.assertAlmostEqual(0.0, keyframes[0][0])
        self.assertAlmostEqual(clip_end, keyframes[-1][0])
        self.assertEqual(keyframes[0][1], keyframes[-1][1])
        for i, (t, _) in enumerate(keyframes[:-1]):
            frame = hold["retailFrameTimes"][i]
            self.assertAlmostEqual(clip_end * frame / RETAIL_LOCOMOTION_CYCLE_FRAMES, t, places=5)
        loop_jump = angle_deg(keyframes[0][1], keyframes[-2][1])
        self.assertGreater(loop_jump, 1.0, "expect visible swing before loop closure")

    def test_fshaman_run_matches_origin_dev_samples(self) -> None:
        dev = json.loads(DEV_FSHAMAN.read_text())
        yaml = FSHAMAN_RUN.read_text(encoding="utf-8", errors="replace")
        bone = find_shield_bone_path(yaml)
        self.assertIsNotNone(bone)
        angles: list[float] = []
        for sample in dev["samples"]:
            t = sample["time"]
            expected = sample["rotation"]
            actual = sample_clip_quat_at(yaml, bone, t)  # type: ignore[arg-type]
            angles.append(angle_deg(actual, expected))
        self.assertLessEqual(max(angles), 2.0, f"max dev delta {max(angles):.3f}°")
        clip_end = 0.8333334
        loop_ang = angle_deg(
            sample_clip_quat_at(yaml, bone, 0.0),
            sample_clip_quat_at(yaml, bone, clip_end),
        )
        self.assertLess(loop_ang, 0.05, f"loop seam {loop_ang:.3f}°")


if __name__ == "__main__":
    raise SystemExit(unittest.main())