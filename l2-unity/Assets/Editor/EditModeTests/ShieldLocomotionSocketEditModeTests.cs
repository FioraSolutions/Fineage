using System;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Walk_1HS / Run_1HS must carry the same Shield_L_Bone hold as Wait_1HS, not the skeletal bind pose.
/// </summary>
public sealed class ShieldLocomotionSocketEditModeTests
{
    const string ShieldBoneSuffix = "/" + L2AnimClipPipeline.ShieldSocketBoneName;
    const int ImperialCrusaderShield = 6377;
    const int FineageOneHandSword = 6364;

    static readonly (string family, string race)[] PlayableBodies =
    {
        ("Fighter", "MFighter"), ("Fighter", "FFighter"),
        ("Elf", "MElf"), ("Elf", "FElf"),
        ("DarkElf", "MDarkElf"), ("DarkElf", "FDarkElf"),
        ("Dwarf", "MDwarf"), ("Dwarf", "FDwarf"),
        ("Orc", "MOrc"), ("Orc", "FOrc"),
        ("Magic", "MMagic"), ("Magic", "FMagic"),
        ("Shaman", "MShaman"), ("Shaman", "FShaman"),
    };

    [OneTimeSetUp]
    public void LoadCatalogs() => LineageWarriorAnimAlias.EnsureLoaded();

    [Test]
    public void Policy_epoch_is_current()
    {
        Assert.GreaterOrEqual(L2AnimClipPipeline.ShieldSocketHoldPolicyEpoch, 1);
    }

    [Test]
    public void Walk_and_run_1HS_shield_hold_matches_wait_for_all_playable_bodies()
    {
        const float minDot = 0.5f;
        foreach ((string family, string race) in PlayableBodies)
        {
            string clipsDir = $"Assets/Resources/Data/Animations/{family}/{race}/Clips";
            if (!AssetDatabase.IsValidFolder(clipsDir))
                continue;

            AnimationClip wait = LoadFirst(clipsDir, $"*wait_1HS*{race}.anim");
            if (wait == null)
                continue;

            if (!TryShieldQuaternion(wait, 0f, out Quaternion waitQ))
                continue;

            foreach (string gait in new[] { "walk", "run" })
            {
                AnimationClip locomotion = LoadFirst(clipsDir, $"*{gait}_1HS*{race}.anim");
                if (locomotion == null)
                    continue;

                Assert.IsTrue(
                    TryShieldQuaternion(locomotion, 0f, out Quaternion locoQ),
                    $"{race} {gait}_1HS missing {L2AnimClipPipeline.ShieldSocketBoneName} rotation: {locomotion.name}");

                float dot = Quaternion.Dot(locoQ, waitQ);
                Assert.GreaterOrEqual(
                    dot,
                    minDot,
                    $"{race} {gait}_1HS shield hold diverges from wait (dot={dot:F4}): {locomotion.name}");
            }
        }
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

    [Test]
    public void MFighter_walk_1HS_resolves_wait_1HS_clip_name()
    {
        const string walk = "MFighter_m000_b.ao_walk_1HS_MFighter";
        string wait = L2AnimClipPipeline.ToWaitOneHandShieldClipName(walk);
        Assert.AreEqual("MFighter_m000_b.ao_wait_1HS_MFighter", wait);
    }

    [Test]
    public void AlignShieldSocketHoldFromWait_restores_MFighter_walk_from_bind_stomp()
    {
        string clipsDir = "Assets/Resources/Data/Animations/Fighter/MFighter/Clips";
        AnimationClip walk = LoadFirst(clipsDir, "MFighter_m000_b.ao_walk_1HS_MFighter.anim");
        AnimationClip wait = LoadFirst(clipsDir, "MFighter_m000_b.ao_wait_1HS_MFighter.anim");
        Assert.IsNotNull(walk);
        Assert.IsNotNull(wait);

        AnimationClip copy = UnityEngine.Object.Instantiate(walk);
        copy.name = walk.name + "_shield_hold_test";
        try
        {
            Assert.IsTrue(L2AnimClipPipeline.AlignShieldSocketHoldFromWait(copy, wait));
            Assert.IsTrue(TryShieldQuaternion(copy, 0f, out Quaternion fixedQ));
            Assert.IsTrue(TryShieldQuaternion(wait, 0f, out Quaternion waitQ));
            float dot = Quaternion.Dot(fixedQ, waitQ);
            Assert.GreaterOrEqual(dot, 0.99f, "aligned walk shield should match wait hold");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(copy);
        }
    }

    static AnimationClip LoadFirst(string folder, string fileGlob)
    {
        string[] guids = AssetDatabase.FindAssets("t:AnimationClip", new[] { folder });
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            string name = Path.GetFileName(path);
            if (!GlobMatch(name, fileGlob))
                continue;
            return AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        }

        return null;
    }

    static bool GlobMatch(string name, string pattern)
    {
        if (pattern.StartsWith("*", StringComparison.Ordinal))
            pattern = pattern.Substring(1);
        return name.EndsWith(pattern, StringComparison.OrdinalIgnoreCase)
            || name.IndexOf(pattern.TrimStart('*'), StringComparison.OrdinalIgnoreCase) >= 0;
    }

    static bool TryShieldQuaternion(AnimationClip clip, float time, out Quaternion q)
    {
        q = default;
        EditorCurveBinding[] binds = AnimationUtility.GetCurveBindings(clip);
        string path = null;
        for (int i = 0; i < binds.Length; i++)
        {
            if (binds[i].path != null && binds[i].path.EndsWith(ShieldBoneSuffix, StringComparison.Ordinal))
            {
                path = binds[i].path;
                break;
            }
        }

        if (path == null)
        {
            if (!TryReadNativeQuaternion(clip, time, out q, out path))
                return false;
        }

        if (!TrySampleQuaternion(clip, path, time, out q))
            return TryReadNativeQuaternion(clip, time, out q, out _);
        return true;
    }

    static bool TrySampleQuaternion(AnimationClip clip, string path, float time, out Quaternion q)
    {
        q = default;
        var x = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.x"));
        var y = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.y"));
        var z = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.z"));
        var w = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation.w"));
        if (x == null || y == null || z == null || w == null)
            return false;
        q = new Quaternion(x.Evaluate(time), y.Evaluate(time), z.Evaluate(time), w.Evaluate(time));
        return true;
    }

    static bool TryReadNativeQuaternion(AnimationClip clip, float time, out Quaternion q, out string path)
    {
        q = default;
        path = null;
        var so = new SerializedObject(clip);
        so.Update();
        SerializedProperty array = so.FindProperty("m_RotationCurves");
        if (array == null || !array.isArray)
            return false;
        for (int i = 0; i < array.arraySize; i++)
        {
            SerializedProperty entry = array.GetArrayElementAtIndex(i);
            SerializedProperty p = entry.FindPropertyRelative("path");
            if (p == null || !p.stringValue.EndsWith(ShieldBoneSuffix, StringComparison.Ordinal))
                continue;
            path = p.stringValue;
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

            SerializedProperty v = keys.GetArrayElementAtIndex(best).FindPropertyRelative("value");
            q = new Quaternion(
                v.FindPropertyRelative("x").floatValue,
                v.FindPropertyRelative("y").floatValue,
                v.FindPropertyRelative("z").floatValue,
                v.FindPropertyRelative("w").floatValue);
            return true;
        }

        return false;
    }
}