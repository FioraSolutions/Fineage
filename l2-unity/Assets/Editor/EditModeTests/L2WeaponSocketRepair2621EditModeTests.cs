using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2621 — L2WeaponSocketRepair must not rewrite Interlude sequence socket tracks to body bind pose,
/// and MOrc clips must carry Orc.ukx metre coordinates in BOTH runtime m_PositionCurves and m_EditorCurves.
/// </summary>
public sealed class L2WeaponSocketRepair2621EditModeTests
{
    const string WaitHandMOrc =
        "Assets/Resources/Data/Animations/Orc/MOrc/Clips/MOrc_m000_b.ao_Wait_Hand_MOrc.anim";

    const string AtkWaitHandMOrc =
        "Assets/Resources/Data/Animations/Orc/MOrc/Clips/MOrc_m000_b.ao_AtkWait_Hand_MOrc.anim";

    /// <summary>Orc.ukx Wait_Hand_MOrc Weapon_R_Bone (metres), not body bind -0.103008084.</summary>
    static readonly Vector3 UkXWeaponR = new Vector3(-0.08903901f, 0.022056093f, 0.029716856f);

    /// <summary>Orc.ukx Wait_Hand_MOrc Weapon_L_Bone (metres), not body bind -0.10300822.</summary>
    static readonly Vector3 UkXWeaponL = new Vector3(-0.09247361f, 0.017467028f, -0.036930377f);

    const float BindX = -0.103008084f;

    [Test]
    public void ShouldRetarget_skips_WaitHand_intentional_track_not_drift_pin()
    {
        var authored = new L2WeaponSocketRepairPolicy.SocketTRS
        {
            pos = new Vector3(BindX, 0.011401991f, 0.036937486f),
            rot = Quaternion.identity,
        };
        // Pre-repair rig drift is 1.5 cm away from body bind and well outside ChannelTolerance (2 mm)
        // from the authored Orc.ukx Wait_Hand track (-0.08903901 m).
        var rigPin = new L2WeaponSocketRepairPolicy.SocketTRS
        {
            pos = new Vector3(-0.118f, 0.01f, 0.037f),
            rot = Quaternion.identity,
        };

        Assert.IsFalse(
            L2WeaponSocketRepairPolicy.ShouldRetargetConstantCurve(
                "m_LocalPosition.x", UkXWeaponR.x, authored, rigPin),
            "Wait_Hand_MOrc X is an authored Orc.ukx track, not a rig-drift pin");

        float driftPin = rigPin.pos.x + 0.001f;
        Assert.IsTrue(
            L2WeaponSocketRepairPolicy.ShouldRetargetConstantCurve(
                "m_LocalPosition.x", driftPin, authored, rigPin),
            "Constants that pin the pre-repair rig offset should still retarget to body bind");

        Assert.IsFalse(
            L2WeaponSocketRepairPolicy.ShouldRetargetConstantCurve(
                "m_LocalPosition.x", authored.pos.x, authored, rigPin),
            "Curves already at body bind must not be rewritten");

        Assert.IsTrue(
            float.IsNaN(L2WeaponSocketRepairPolicy.AuthoredChannel("m_LocalScale.x", authored)),
            "Unsupported channels must return NaN");
        Assert.IsFalse(
            L2WeaponSocketRepairPolicy.ShouldRetargetConstantCurve(
                "m_LocalScale.x", driftPin, authored, rigPin),
            "Unsupported channels must never be retargeted");
    }

    [Test]
    public void Wait_Hand_MOrc_anim_Weapon_R_Bone_matches_Orc_ukx_metres()
    {
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(WaitHandMOrc);
        Assert.IsNotNull(clip, WaitHandMOrc);

        AssertCurveConstantAllKeys(clip, "Weapon_R_Bone", "m_LocalPosition.x", UkXWeaponR.x, 1e-5f);
        AssertCurveConstantAllKeys(clip, "Weapon_R_Bone", "m_LocalPosition.y", UkXWeaponR.y, 1e-5f);
        AssertCurveConstantAllKeys(clip, "Weapon_R_Bone", "m_LocalPosition.z", UkXWeaponR.z, 1e-5f);

        AssertCurveConstantAllKeys(clip, "Weapon_L_Bone", "m_LocalPosition.x", UkXWeaponL.x, 1e-5f);
        AssertCurveConstantAllKeys(clip, "Weapon_L_Bone", "m_LocalPosition.y", UkXWeaponL.y, 1e-5f);
        AssertCurveConstantAllKeys(clip, "Weapon_L_Bone", "m_LocalPosition.z", UkXWeaponL.z, 1e-5f);

        float actualX = SampleConstant(clip, "Weapon_R_Bone", "m_LocalPosition.x");
        Assert.Less(Mathf.Abs(actualX - UkXWeaponR.x), Mathf.Abs(actualX - BindX),
            "Weapon_R_Bone X must match Orc.ukx track, not body bind pose");
    }

    [Test]
    public void Wait_Hand_and_AtkWait_Hand_MOrc_runtime_SampleAnimation_matches_Orc_ukx_metres()
    {
        AssertRuntimeSampleMatches(WaitHandMOrc, UkXWeaponR, UkXWeaponL);
        AssertRuntimeSampleMatches(AtkWaitHandMOrc, UkXWeaponR, UkXWeaponL);
    }

    [Test]
    public void Playable_Wait_Hand_clips_non_MOrc_unchanged_by_socket_repair_scope()
    {
        // L2WeaponSocketRepair only touches Orc-family clip dirs; spot-check MFighter parity clip.
        string path = "Assets/Resources/Data/Animations/Fighter/MFighter/Clips/MFighter_m000_b.ao_wait_Hand_MFighter.anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        Assert.IsNotNull(clip);
        float x = SampleConstant(clip, "Weapon_R_Bone", "m_LocalPosition.x");
        Assert.Greater(Mathf.Abs(x - BindX), 1e-4f,
            "Non-orc Wait_Hand must not carry MOrc bind stomp");
    }

    static void AssertRuntimeSampleMatches(string clipPath, Vector3 expectedR, Vector3 expectedL)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
        Assert.IsNotNull(clip, clipPath);

        string pathR = FindBonePath(clip, "Weapon_R_Bone");
        string pathL = FindBonePath(clip, "Weapon_L_Bone");

        var root = new GameObject("MOrcSocketSampleRoot");
        try
        {
            Transform weaponR = EnsureHierarchy(root.transform, pathR);
            Transform weaponL = EnsureHierarchy(root.transform, pathL);

            foreach (float t in new[] { 0f, clip.length * 0.5f, clip.length })
            {
                clip.SampleAnimation(root, t);
                AssertVec3Near(expectedR, weaponR.localPosition, 1e-5f, $"{clip.name} runtime Weapon_R_Bone @ t={t}");
                AssertVec3Near(expectedL, weaponL.localPosition, 1e-5f, $"{clip.name} runtime Weapon_L_Bone @ t={t}");
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    static string FindBonePath(AnimationClip clip, string socketBone)
    {
        foreach (var b in AnimationUtility.GetCurveBindings(clip))
        {
            if (b.propertyName == "m_LocalPosition.x"
                && b.path.IndexOf(socketBone, StringComparison.Ordinal) >= 0)
                return b.path;
        }
        Assert.Fail($"{clip.name}: no m_LocalPosition.x binding containing {socketBone}");
        return null;
    }

    static Transform EnsureHierarchy(Transform root, string slashPath)
    {
        Transform cur = root;
        foreach (string seg in slashPath.Split('/'))
        {
            Transform child = cur.Find(seg);
            if (child == null)
            {
                var go = new GameObject(seg);
                go.transform.SetParent(cur, false);
                child = go.transform;
            }
            cur = child;
        }
        return cur;
    }

    static void AssertVec3Near(Vector3 expected, Vector3 actual, float tol, string label)
    {
        Assert.AreEqual(expected.x, actual.x, tol, label + " .x");
        Assert.AreEqual(expected.y, actual.y, tol, label + " .y");
        Assert.AreEqual(expected.z, actual.z, tol, label + " .z");
    }

    static void AssertCurveConstantAllKeys(AnimationClip clip, string socketBone, string property, float expected, float tol)
    {
        foreach (var b in AnimationUtility.GetCurveBindings(clip))
        {
            if (b.propertyName != property || b.path.IndexOf(socketBone, StringComparison.Ordinal) < 0)
                continue;
            var c = AnimationUtility.GetEditorCurve(clip, b);
            Assert.IsNotNull(c, clip.name + " missing " + property + " on " + socketBone);
            Assert.Greater(c.length, 0);
            for (int i = 0; i < c.length; i++)
            {
                Assert.AreEqual(expected, c.keys[i].value, tol,
                    $"{clip.name} {socketBone} {property} key[{i}] (t={c.keys[i].time})");
            }
            return;
        }
        Assert.Fail($"{clip.name}: no curve {property} on path containing {socketBone}");
    }

    static float SampleConstant(AnimationClip clip, string socketBone, string property)
    {
        foreach (var b in AnimationUtility.GetCurveBindings(clip))
        {
            if (b.propertyName != property || b.path.IndexOf(socketBone, StringComparison.Ordinal) < 0)
                continue;
            var c = AnimationUtility.GetEditorCurve(clip, b);
            Assert.IsNotNull(c, clip.name + " missing " + property + " on " + socketBone);
            Assert.Greater(c.length, 0);
            return c.keys[0].value;
        }
        Assert.Fail($"{clip.name}: no curve {property} on path containing {socketBone}");
        return float.NaN;
    }
}
