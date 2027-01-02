using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 1HS walk/run Shield_L_Bone must match retail UKX locomotion hold (fixture), not wait_1HS or bind-pose swings.
/// </summary>
public sealed class ShieldLocomotionSocketEditModeTests
{
    const string ShieldBoneSuffix = "/" + L2AnimClipPipeline.ShieldSocketBoneName;
    const float MaxAngleDeg = 1f;
    const int ImperialCrusaderShield = 6377;
    const int FineageOneHandSword = 6364;

    static readonly (string family, string race)[] PlayableBodies =
    {
        ("Fighter", "MFighter"), ("Fighter", "FFighter"),
        ("Elf", "MElf"), ("Elf", "FElf"),
        ("DarkElf", "MDarkElf"), ("DarkElf", "FDarkElf"),
        ("Dwarf", "MDwarf"), ("Dwarf", "FDwarf"),
        ("Orc", "MOrc"), ("Orc", "FOrc"), ("Orc", "MShaman"), ("Orc", "FShaman"),
        ("Magic", "MMagic"), ("Magic", "FMagic"),
    };

    [OneTimeSetUp]
    public void LoadCatalogs()
    {
        LineageWarriorAnimAlias.EnsureLoaded();
        ShieldRetailLocomotionFixture.EnsureLoaded();
        ShieldLocomotionNonShieldDigest.EnsureLoaded();
    }

    [Test]
    public void Policy_epoch_matches_fixture()
    {
        Assert.AreEqual(
            L2AnimClipPipeline.ShieldSocketHoldPolicyEpoch,
            ShieldRetailLocomotionFixture.PolicyEpochFromFixture());
    }

    [Test]
    public void Walk_and_run_shield_hold_matches_retail_fixture_for_all_playable_bodies()
    {
        var failures = new List<string>();
        foreach ((string family, string race) in PlayableBodies)
        {
            if (!ShieldRetailLocomotionFixture.TryGetBody(race, out ShieldRetailLocomotionFixture.BodyHold body))
            {
                failures.Add($"{race}: missing fixture body row");
                continue;
            }

            foreach (string gait in new[] { "walk", "run" })
            {
                if (!body.Gaits.TryGetValue(gait, out ShieldRetailLocomotionFixture.GaitHold hold))
                {
                    failures.Add($"{race} {gait}: no retail UKX / clip entry in fixture");
                    continue;
                }

                AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(hold.AssetPath);
                Assert.IsNotNull(clip, hold.AssetPath);
                string bonePath = FindShieldPath(clip);
                if (bonePath == null)
                {
                    failures.Add($"{race} {gait}: missing {L2AnimClipPipeline.ShieldSocketBoneName} on {clip.name}");
                    continue;
                }

                float clipEnd = Mathf.Max(clip.length, 1e-5f);
                var sampleTimes = BuildSampleTimes(clipEnd, hold);
                for (int i = 0; i < sampleTimes.Count; i++)
                {
                    float t = sampleTimes[i];
                    Quaternion expected = EvaluateExpected(clipEnd, hold, t);
                    if (!TrySampleQuaternion(clip, bonePath, t, out Quaternion actual))
                    {
                        failures.Add($"{race} {gait} t={t}: could not sample shield rotation");
                        continue;
                    }

                    float angle = Quaternion.Angle(actual, expected);
                    if (angle > MaxAngleDeg)
                    {
                        failures.Add(
                            $"{race} {gait} t={t:F4} angle={angle:F3}° vs retail (clip {clip.name})");
                    }
                }

                if (gait == "run" && race == "FShaman")
                {
                    int keyCount = CountShieldRotationKeys(clip, bonePath);
                    Assert.AreEqual(
                        21,
                        keyCount,
                        "FShaman run must keep 20 retail keys plus loop closure at clip end, got "
                            + keyCount);
                }
            }
        }

        if (failures.Count > 0)
            Assert.Fail(string.Join("\n", failures));
    }

    [Test]
    public void Retail_locomotion_differs_from_wait_when_fixture_says_so()
    {
        Assert.Greater(AngleFor("MFighter", "walk"), 10f);
        Assert.Greater(AngleFor("FOrc", "walk"), 20f);
        Assert.Greater(AngleFor("FShaman", "walk"), 20f);
        Assert.Less(AngleFor("FFighter", "walk"), 1f);
    }

    [Test]
    public void Locomotion_clips_preserve_non_shield_curves_from_dev_baseline()
    {
        var failures = new List<string>();
        foreach ((string family, string race) in PlayableBodies)
        {
            if (!ShieldRetailLocomotionFixture.TryGetBody(race, out var body))
                continue;
            foreach (var hold in body.Gaits.Values)
            {
                if (string.IsNullOrEmpty(hold.AssetPath))
                    continue;
                AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(hold.AssetPath);
                Assert.IsNotNull(clip, hold.AssetPath);
                string bonePath = FindShieldPath(clip);
                Assert.IsNotNull(bonePath, hold.AssetPath);
                string disk = Path.Combine(Application.dataPath, "..", hold.AssetPath).Replace('\\', '/');
                string yaml = File.ReadAllText(disk);
                if (!ShieldLocomotionNonShieldDigest.TryGetExpectedDigest(hold.AssetPath, out string expected))
                {
                    failures.Add(hold.AssetPath + ": missing dev non-shield digest");
                    continue;
                }

                string actual = ShieldLocomotionNonShieldDigest.DigestExcludingShieldRotation(yaml, bonePath);
                if (!string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase))
                    failures.Add(hold.AssetPath + ": non-shield YAML differs from origin/dev baseline");
            }
        }

        if (failures.Count > 0)
            Assert.Fail(string.Join("\n", failures));
    }

    [Test]
    public void Locomotion_clips_preserve_curve_trailer_counts_from_dev_baseline()
    {
        var failures = new List<string>();
        foreach ((string family, string race) in PlayableBodies)
        {
            if (!ShieldRetailLocomotionFixture.TryGetBody(race, out var body))
                continue;
            foreach (var hold in body.Gaits.Values)
            {
                if (string.IsNullOrEmpty(hold.AssetPath))
                    continue;
                if (!ShieldLocomotionNonShieldDigest.TryGetExpectedCurveTrailerCounts(
                        hold.AssetPath,
                        out var expected))
                {
                    failures.Add(hold.AssetPath + ": missing dev curve trailer counts");
                    continue;
                }

                string disk = Path.Combine(Application.dataPath, "..", hold.AssetPath).Replace('\\', '/');
                var actual = ShieldLocomotionNonShieldDigest.CountCurveTrailers(File.ReadAllText(disk));
                if (actual.PreInfinity != expected.PreInfinity
                    || actual.PostInfinity != expected.PostInfinity
                    || actual.RotationOrder != expected.RotationOrder)
                {
                    failures.Add(
                        hold.AssetPath
                        + ": curve trailers pre="
                        + actual.PreInfinity
                        + "/"
                        + expected.PreInfinity
                        + " post="
                        + actual.PostInfinity
                        + "/"
                        + expected.PostInfinity
                        + " rot="
                        + actual.RotationOrder
                        + "/"
                        + expected.RotationOrder);
                }
            }
        }

        if (failures.Count > 0)
            Assert.Fail(string.Join("\n", failures));
    }

    [Test]
    public void FFighter_walk_shield_matches_wait_clip_at_time_zero()
    {
        const string race = "FFighter";
        Assert.IsTrue(ShieldRetailLocomotionFixture.TryGetBody(race, out var body));
        Assert.IsTrue(body.Gaits.TryGetValue("walk", out var walk));
        Assert.Less(walk.UnityVsWaitAngleDeg, 1f);

        Assert.IsFalse(string.IsNullOrEmpty(body.WaitClipName));
        string waitAsset = $"Assets/Resources/Data/Animations/{body.Family}/{race}/Clips/{body.WaitClipName}";
        AnimationClip waitClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(waitAsset);
        AnimationClip walkClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(walk.AssetPath);
        string shieldPath = FindShieldPath(walkClip);
        Assert.IsNotNull(shieldPath);
        Assert.IsTrue(TrySampleQuaternion(walkClip, shieldPath, 0f, out Quaternion walkQ));
        Assert.IsTrue(TrySampleQuaternion(waitClip, shieldPath, 0f, out Quaternion waitQ));
        Assert.Less(Quaternion.Angle(walkQ, waitQ), MaxAngleDeg);
    }

    [Test]
    public void ConvertRetail_wait_pose_matches_imported_wait_clip_shield()
    {
        const float MaxWaitAngleDeg = 0.05f;
        var failures = new List<string>();
        foreach ((string family, string race) in PlayableBodies)
        {
            if (!ShieldRetailLocomotionFixture.TryGetBody(race, out var body))
                continue;
            Quaternion converted = L2AnimClipPipeline.ConvertRetailShieldLocalToUnity(body.RetailWait);
            float angle = Quaternion.Angle(converted, body.UnityWait);
            if (angle > MaxWaitAngleDeg)
            {
                failures.Add(
                    $"{race}: retail wait (x,y,-z,w) angle={angle:F4}° vs unity wait clip "
                        + $"(fixture {body.ConvertedWaitVsUnityWaitAngleDeg:F4}°)");
            }
        }

        if (failures.Count > 0)
            Assert.Fail(string.Join("\n", failures));
    }

    [Test]
    public void ConvertRetail_locomotion_keys_match_fixture_unity_keys()
    {
        var failures = new List<string>();
        foreach ((string family, string race) in PlayableBodies)
        {
            if (!ShieldRetailLocomotionFixture.TryGetBody(race, out var body))
                continue;
            foreach (string gait in new[] { "walk", "run" })
            {
                if (!body.Gaits.TryGetValue(gait, out var hold))
                    continue;
                for (int i = 0; i < hold.UnityKeys.Length; i++)
                {
                    Quaternion retailKey = hold.RetailKeys != null && i < hold.RetailKeys.Length
                        ? hold.RetailKeys[i]
                        : hold.UnityKeys[i];
                    Quaternion converted = L2AnimClipPipeline.ConvertRetailShieldLocalToUnity(retailKey);
                    float angFixture = Quaternion.Angle(converted, hold.UnityKeys[i]);
                    if (angFixture > MaxAngleDeg)
                    {
                        failures.Add(
                            $"{race} {gait} key={i}: ConvertRetail != fixture unity key (angle {angFixture:F3}°)");
                    }
                }
            }
        }

        if (failures.Count > 0)
            Assert.Fail(string.Join("\n", failures));
    }

    [Test]
    public void FShaman_run_shield_matches_origin_dev_ten_key_curve()
    {
        const string runAsset =
            "Assets/Resources/Data/Animations/Orc/FShaman/Clips/FShaman_m000_b.ao_Run_1HS_FShaman.anim";
        const float MaxDevAngleDeg = 2f;
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(runAsset);
        Assert.IsNotNull(clip);
        string bonePath = FindShieldPath(clip);
        Assert.IsNotNull(bonePath);

        if (!ShieldFShamanRunOriginDevFixture.TryGetSamples(out var samples))
            Assert.Fail("missing FShaman run origin/dev shield fixture");

        var failures = new List<string>();
        float maxAngle = 0f;
        for (int i = 0; i < samples.Count; i++)
        {
            float t = samples[i].time;
            Quaternion expected = samples[i].rotation;
            if (!TrySampleQuaternion(clip, bonePath, t, out Quaternion actual))
            {
                failures.Add($"t={t}: could not sample branch run clip");
                continue;
            }

            float angle = Quaternion.Angle(actual, expected);
            maxAngle = Mathf.Max(maxAngle, angle);
            if (angle > MaxDevAngleDeg)
                failures.Add($"t={t:F7} angle={angle:F3}° vs origin/dev");
        }

        if (failures.Count > 0)
            Assert.Fail(string.Join("\n", failures) + $"\nmax angle={maxAngle:F3}°");
    }

    [Test]
    public void Sword_plus_shield_resolves_walk_1HS_locomotion_state()
    {
        WeapongrpTable table = WeapongrpTable.TryLoadForEditModeTests();
        Assert.IsTrue(table.WeaponGrps.TryGetValue(FineageOneHandSword, out Weapongrp sword));
        Assert.IsTrue(table.WeaponGrps.TryGetValue(ImperialCrusaderShield, out Weapongrp shield));

        CombatStyleProfile swordStyle = CombatStyleProfileResolver.Resolve(sword, FineageOneHandSword);
        CombatStyleProfile shieldStyle = CombatStyleProfileResolver.Resolve(shield, ImperialCrusaderShield);
        Assert.AreEqual("1HS", swordStyle.AnimSuffix);
        Assert.AreEqual(swordStyle.AnimSuffix, shieldStyle.AnimSuffix);

        string walkState = PlayerLocomotionPose.Resolve(
            swordStyle.AnimSuffix,
            PlayerLocomotionPose.WalkFamily);
        Assert.AreEqual("walk_1HS", walkState);
        Assert.IsTrue(L2AnimClipPipeline.IsOneHandShieldLocomotionClipName(
            "MFighter_m000_b.ao_" + walkState + "_MFighter"));
    }

    static float AngleFor(string race, string gait)
    {
        Assert.IsTrue(ShieldRetailLocomotionFixture.TryGetBody(race, out var body));
        Assert.IsTrue(body.Gaits.TryGetValue(gait, out var hold));
        return hold.UnityVsWaitAngleDeg;
    }

    static List<float> BuildSampleTimes(float clipEnd, ShieldRetailLocomotionFixture.GaitHold hold)
    {
        var times = new List<float> { 0f };
        if (hold.UnityKeys.Length == 1)
        {
            times.Add(clipEnd * 0.25f);
            times.Add(clipEnd * 0.5f);
            times.Add(clipEnd * 0.75f);
            times.Add(clipEnd);
            return times;
        }

        float cycle = L2AnimClipPipeline.RetailLocomotionCycleFrames;
        for (int i = 0; i < hold.UnityKeys.Length; i++)
        {
            float frame = hold.KeyTimes != null && i < hold.KeyTimes.Length ? hold.KeyTimes[i] : i;
            times.Add(clipEnd * (frame / cycle));
        }

        times.Add(clipEnd);

        for (int i = 0; i < hold.UnityKeys.Length; i++)
        {
            float t0 = clipEnd * (hold.KeyTimes != null && i < hold.KeyTimes.Length
                ? hold.KeyTimes[i] / cycle
                : i / cycle);
            float t1 = i + 1 < hold.UnityKeys.Length
                ? clipEnd * (hold.KeyTimes != null ? hold.KeyTimes[i + 1] / cycle : (i + 1) / cycle)
                : clipEnd;
            times.Add((t0 + t1) * 0.5f);
        }

        return times;
    }

    static Quaternion EvaluateExpected(float clipEnd, ShieldRetailLocomotionFixture.GaitHold hold, float time)
    {
        if (hold.UnityKeys.Length == 1)
            return hold.UnityKeys[0];

        float cycle = L2AnimClipPipeline.RetailLocomotionCycleFrames;
        var keyTimes = new float[hold.UnityKeys.Length + 1];
        var keys = new Quaternion[hold.UnityKeys.Length + 1];
        for (int i = 0; i < hold.UnityKeys.Length; i++)
        {
            float frame = hold.KeyTimes != null && i < hold.KeyTimes.Length ? hold.KeyTimes[i] : i;
            keyTimes[i] = clipEnd * (frame / cycle);
            keys[i] = hold.UnityKeys[i];
        }

        keyTimes[hold.UnityKeys.Length] = clipEnd;
        keys[hold.UnityKeys.Length] = hold.UnityKeys[0];

        return EvaluateComponentLinear(keys, keyTimes, time);
    }

    /// <summary>Matches Unity AnimationCurve linear evaluation on quaternion components.</summary>
    static Quaternion EvaluateComponentLinear(Quaternion[] keys, float[] keyTimes, float time)
    {
        if (keys.Length == 0)
            return Quaternion.identity;
        if (time <= keyTimes[0])
            return keys[0];
        for (int i = 1; i < keys.Length; i++)
        {
            if (time <= keyTimes[i])
            {
                float span = keyTimes[i] - keyTimes[i - 1];
                float u = span > 1e-6f ? (time - keyTimes[i - 1]) / span : 0f;
                Quaternion a = keys[i - 1];
                Quaternion b = keys[i];
                var q = new Quaternion(
                    Mathf.Lerp(a.x, b.x, u),
                    Mathf.Lerp(a.y, b.y, u),
                    Mathf.Lerp(a.z, b.z, u),
                    Mathf.Lerp(a.w, b.w, u));
                q.Normalize();
                return q;
            }
        }

        return keys[keys.Length - 1];
    }

    static int CountShieldRotationKeys(AnimationClip clip, string path)
    {
        var so = new SerializedObject(clip);
        so.Update();
        SerializedProperty array = so.FindProperty("m_RotationCurves");
        if (array == null || !array.isArray)
            return 0;
        for (int i = 0; i < array.arraySize; i++)
        {
            SerializedProperty entry = array.GetArrayElementAtIndex(i);
            SerializedProperty p = entry.FindPropertyRelative("path");
            if (p == null || p.stringValue != path)
                continue;
            SerializedProperty keys = entry.FindPropertyRelative("curve.m_Curve");
            return keys != null && keys.isArray ? keys.arraySize : 0;
        }

        return 0;
    }

    static string FindShieldPath(AnimationClip clip)
    {
        EditorCurveBinding[] binds = AnimationUtility.GetCurveBindings(clip);
        for (int i = 0; i < binds.Length; i++)
        {
            if (binds[i].path != null && binds[i].path.EndsWith(ShieldBoneSuffix, StringComparison.Ordinal))
                return binds[i].path;
        }

        return null;
    }

    static bool TrySampleQuaternion(AnimationClip clip, string path, float time, out Quaternion q)
    {
        if (TryReadNativeQuaternion(clip, path, time, out q))
            return true;

        q = default;
        EditorCurveBinding bindX = EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.x");
        if (!TryGetRotationComponentCurve(clip, bindX, out AnimationCurve x))
            return false;
        EditorCurveBinding bindY = EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.y");
        EditorCurveBinding bindZ = EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.z");
        EditorCurveBinding bindW = EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.w");
        if (!TryGetRotationComponentCurve(clip, bindY, out AnimationCurve y)
            || !TryGetRotationComponentCurve(clip, bindZ, out AnimationCurve z)
            || !TryGetRotationComponentCurve(clip, bindW, out AnimationCurve w))
            return false;

        q = new Quaternion(x.Evaluate(time), y.Evaluate(time), z.Evaluate(time), w.Evaluate(time));
        q.Normalize();
        return true;
    }

    /// <summary>Runtime curve bindings from <see cref="AnimationUtility.GetCurveBindings"/>.</summary>
    static bool TryGetRotationComponentCurve(AnimationClip clip, EditorCurveBinding binding, out AnimationCurve curve)
    {
        curve = null;
        foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(clip))
        {
            if (b.path != binding.path || b.propertyName != binding.propertyName)
                continue;
            curve = AnimationUtility.GetEditorCurve(clip, b);
            return curve != null;
        }

        return false;
    }

    static bool TryReadNativeQuaternion(AnimationClip clip, string path, float time, out Quaternion q)
    {
        q = default;
        var so = new SerializedObject(clip);
        so.Update();
        SerializedProperty array = so.FindProperty("m_RotationCurves");
        if (array == null || !array.isArray)
            return false;
        for (int i = 0; i < array.arraySize; i++)
        {
            SerializedProperty entry = array.GetArrayElementAtIndex(i);
            SerializedProperty p = entry.FindPropertyRelative("path");
            if (p == null || p.stringValue != path)
                continue;
            SerializedProperty keys = entry.FindPropertyRelative("curve.m_Curve");
            if (keys == null || !keys.isArray || keys.arraySize == 0)
                return false;
            int best = 0;
            float bestDt = float.MaxValue;
            for (int k = 0; k < keys.arraySize; k++)
            {
                float kt = keys.GetArrayElementAtIndex(k).FindPropertyRelative("time").floatValue;
                float dt = Mathf.Abs(kt - time);
                if (dt < bestDt)
                {
                    bestDt = dt;
                    best = k;
                }
            }

            if (keys.arraySize > 1 && time > keys.GetArrayElementAtIndex(0).FindPropertyRelative("time").floatValue)
            {
                for (int k = 1; k < keys.arraySize; k++)
                {
                    float t1 = keys.GetArrayElementAtIndex(k).FindPropertyRelative("time").floatValue;
                    if (time > t1)
                        continue;
                    float t0 = keys.GetArrayElementAtIndex(k - 1).FindPropertyRelative("time").floatValue;
                    Quaternion q0 = ReadNativeKey(keys.GetArrayElementAtIndex(k - 1));
                    Quaternion q1 = ReadNativeKey(keys.GetArrayElementAtIndex(k));
                    float u = (time - t0) / Mathf.Max(t1 - t0, 1e-6f);
                    q = Quaternion.Slerp(q0, q1, u);
                    return true;
                }
            }

            q = ReadNativeKey(keys.GetArrayElementAtIndex(best));
            return true;
        }

        return false;
    }

    static Quaternion ReadNativeKey(SerializedProperty key)
    {
        SerializedProperty v = key.FindPropertyRelative("value");
        var q = new Quaternion(
            v.FindPropertyRelative("x").floatValue,
            v.FindPropertyRelative("y").floatValue,
            v.FindPropertyRelative("z").floatValue,
            v.FindPropertyRelative("w").floatValue);
        q.Normalize();
        return q;
    }
}