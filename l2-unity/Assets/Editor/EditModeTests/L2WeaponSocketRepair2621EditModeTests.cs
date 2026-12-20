using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2621 — L2WeaponSocketRepair must not rewrite Interlude sequence socket tracks to body bind pose.
/// </summary>
public sealed class L2WeaponSocketRepair2621EditModeTests
{
    const string WaitHandMOrc =
        "Assets/Resources/Data/Animations/Orc/MOrc/Clips/MOrc_m000_b.ao_Wait_Hand_MOrc.anim";

    /// <summary>Orc.ukx Wait_Hand_MOrc Weapon_R_Bone (metres), not body bind -0.103008084.</summary>
    const float UkXWeaponRx = -0.08903901f;

    const float UkXWeaponRy = 0.022056093f;
    const float UkXWeaponRz = 0.029716856f;

    [Test]
    public void ShouldRetarget_skips_WaitHand_intentional_track_not_drift_pin()
    {
        var authored = new L2WeaponSocketRepairPolicy.SocketTRS
        {
            pos = new Vector3(-0.103008084f, 0.011401991f, 0.036937486f),
            rot = Quaternion.identity,
        };
        var rigPin = new L2WeaponSocketRepairPolicy.SocketTRS
        {
            pos = new Vector3(-0.091f, 0.01f, 0.037f),
            rot = Quaternion.identity,
        };

        Assert.IsFalse(
            L2WeaponSocketRepairPolicy.ShouldRetargetConstantCurve(
                "m_LocalPosition.x", UkXWeaponRx, authored, rigPin),
            "Wait_Hand_MOrc X is an authored Orc.ukx track, not a rig-drift pin");

        float driftPin = rigPin.pos.x + 0.001f;
        Assert.IsTrue(
            L2WeaponSocketRepairPolicy.ShouldRetargetConstantCurve(
                "m_LocalPosition.x", driftPin, authored, rigPin),
            "Constants that pin the pre-repair rig offset should still retarget to body bind");
    }

    [Test]
    public void Wait_Hand_MOrc_anim_Weapon_R_Bone_matches_Orc_ukx_metres()
    {
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(WaitHandMOrc);
        Assert.IsNotNull(clip, WaitHandMOrc);

        AssertCurveConstant(clip, "Weapon_R_Bone", "m_LocalPosition.x", UkXWeaponRx, 1e-5f);
        AssertCurveConstant(clip, "Weapon_R_Bone", "m_LocalPosition.y", UkXWeaponRy, 1e-5f);
        AssertCurveConstant(clip, "Weapon_R_Bone", "m_LocalPosition.z", UkXWeaponRz, 1e-5f);

        const float bindX = -0.103008084f;
        float actualX = SampleConstant(clip, "Weapon_R_Bone", "m_LocalPosition.x");
        Assert.Less(Mathf.Abs(actualX - UkXWeaponRx), Mathf.Abs(actualX - bindX),
            "Weapon_R_Bone X must match Orc.ukx track, not body bind pose");
    }

    [Test]
    public void Playable_Wait_Hand_clips_non_MOrc_unchanged_by_socket_repair_scope()
    {
        // L2WeaponSocketRepair only touches Orc-family clip dirs; spot-check MFighter parity clip.
        string path = "Assets/Resources/Data/Animations/Fighter/MFighter/Clips/MFighter_m000_b.ao_wait_Hand_MFighter.anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        Assert.IsNotNull(clip);
        float x = SampleConstant(clip, "Weapon_R_Bone", "m_LocalPosition.x");
        Assert.Greater(Mathf.Abs(x - (-0.103008084f)), 1e-4f,
            "Non-orc Wait_Hand must not carry MOrc bind stomp");
    }

    static void AssertCurveConstant(AnimationClip clip, string socketBone, string property, float expected, float tol)
    {
        float actual = SampleConstant(clip, socketBone, property);
        Assert.AreEqual(expected, actual, tol, $"{clip.name} {socketBone} {property}");
    }

    static float SampleConstant(AnimationClip clip, string socketBone, string property)
    {
        foreach (var b in AnimationUtility.GetCurveBindings(clip))
        {
            if (b.propertyName != property || b.path.IndexOf(socketBone, System.StringComparison.Ordinal) < 0)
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