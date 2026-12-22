using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2632 — MFighter 2HS idle/locomotion clips must match original Interlude <c>Fighter.ukx</c>
/// (two-handed low grip in front of the body), not the later-chronicle one-handed shoulder carry.
/// </summary>
public sealed class MFighter2HSStance2632EditModeTests
{
    const string PlayerPrefabPath =
        "Assets/Resources/Data/Animations/Fighter/MFighter/Models/anim/MFighter_anim.fbx";
    const string OverrideControllerPath =
        "Assets/Resources/Data/Animations/Animator/Player/MFighter.overrideController";
    const string ClipDir =
        "Assets/Resources/Data/Animations/Fighter/MFighter/Clips/";

    const string Wait2HSPath = ClipDir + "MFighter_m000_b.ao_wait_2HS_MFighter.anim";
    const string Walk2HSPath = ClipDir + "MFighter_m000_b.ao_walk_2HS_MFighter.anim";
    const string Run2HSPath = ClipDir + "MFighter_m000_b.ao_run_2HS_MFighter.anim";

    // Frame-0 local bone quaternions from original Interlude Fighter.ukx (MFighter_anim.psa, 2007-02-27).
    // Later-chronicle shoulder-carry clips diverged by >110° on Bip01_R_Hand / Bip01_L_Hand and >55° on upper arms.
    const float MaxInterludeArmAngleDeg = 10f;

    static readonly (string ClipPath, (string Bone, Quaternion Expected)[] Bones)[] InterludeF0Contract =
    {
        (Wait2HSPath, new[]
        {
            ("Bip01_R_UpperArm", new Quaternion(0.354428f, 0.555581f, -0.179041f, 0.730517f)),
            ("Bip01_L_UpperArm", new Quaternion(0.242325f, -0.471532f, 0.342346f, 0.775716f)),
            ("Bip01_R_Hand",     new Quaternion(0.975827f, -0.092070f, -0.075161f, -0.183403f)),
            ("Bip01_L_Hand",     new Quaternion(-0.089201f, 0.211603f, 0.027895f, 0.972877f)),
        }),
        (Walk2HSPath, new[]
        {
            ("Bip01_R_UpperArm", new Quaternion(0.236140f, 0.539178f, -0.103052f, 0.801814f)),
            ("Bip01_L_UpperArm", new Quaternion(-0.016533f, -0.487793f, 0.455009f, 0.744816f)),
            ("Bip01_R_Hand",     new Quaternion(0.896105f, -0.016211f, -0.077191f, -0.436777f)),
            ("Bip01_L_Hand",     new Quaternion(0.029085f, 0.076700f, -0.047292f, 0.995507f)),
        }),
        (Run2HSPath, new[]
        {
            ("Bip01_R_UpperArm", new Quaternion(0.380479f, 0.639322f, -0.079146f, 0.663505f)),
            ("Bip01_L_UpperArm", new Quaternion(-0.171368f, -0.569944f, 0.216327f, 0.773951f)),
            ("Bip01_R_Hand",     new Quaternion(0.947867f, -0.134089f, -0.099928f, -0.271259f)),
            ("Bip01_L_Hand",     new Quaternion(0.075974f, 0.100890f, -0.216942f, 0.967980f)),
        }),
    };

    [Test]
    public void MFighter_2HS_clips_are_bound_in_override_controller_and_clean()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(OverrideControllerPath);
        Assert.IsNotNull(controller, "Missing " + OverrideControllerPath);

        var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>();
        controller.GetOverrides(overrides);

        foreach (string path in new[] { Wait2HSPath, Walk2HSPath, Run2HSPath })
        {
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            Assert.IsNotNull(clip, "Missing " + path);
            Assert.IsTrue(clip.isLooping, path + " must loop");
            Assert.IsFalse(L2AnimClipPipeline.HasRedundantEulerCurves(clip), path + " must not have redundant Euler curves");
            Assert.IsFalse(L2AnimClipPipeline.NeedsLoopSeamClose(clip), path + " must be loop-seam closed");

            bool bound = false;
            for (int i = 0; i < overrides.Count; i++)
            {
                if (overrides[i].Value == clip)
                {
                    bound = true;
                    break;
                }
            }
            Assert.IsTrue(bound, path + " must be bound in MFighter.overrideController");
        }
    }

    [Test]
    public void MFighter_2HS_idle_walk_run_match_Interlude_arm_pose_contract()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        Assert.IsNotNull(prefab, "Missing " + PlayerPrefabPath);

        GameObject go = UnityEngine.Object.Instantiate(prefab);
        try
        {
            foreach (var entry in InterludeF0Contract)
            {
                AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(entry.ClipPath);
                Assert.IsNotNull(clip, "Missing " + entry.ClipPath);
                clip.SampleAnimation(go, 0f);

                foreach (var (boneName, expected) in entry.Bones)
                {
                    Transform bone = FindBone(go.transform, boneName);
                    Assert.IsNotNull(bone, entry.ClipPath + ": missing bone " + boneName);
                    float angle = Quaternion.Angle(bone.localRotation, expected);
                    Assert.LessOrEqual(angle, MaxInterludeArmAngleDeg,
                        $"{entry.ClipPath} {boneName} diverged {angle:F1}° from Interlude Fighter.ukx frame-0 pose " +
                        $"(got {bone.localRotation}, expected {expected})");
                }
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void MFighter_2HS_idle_uses_two_handed_low_grip_not_shoulder_carry()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        Assert.IsNotNull(prefab, "Missing " + PlayerPrefabPath);
        AnimationClip waitClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Wait2HSPath);
        Assert.IsNotNull(waitClip, "Missing " + Wait2HSPath);

        GameObject go = UnityEngine.Object.Instantiate(prefab);
        try
        {
            Transform rHand = FindBone(go.transform, "Bip01_R_Hand");
            Transform lHand = FindBone(go.transform, "Bip01_L_Hand");
            Transform rShoulder = FindBone(go.transform, "Bip01_R_UpperArm");
            Transform neck = FindBone(go.transform, "Bip01_Neck");
            Assert.IsNotNull(rHand);
            Assert.IsNotNull(lHand);
            Assert.IsNotNull(rShoulder);
            Assert.IsNotNull(neck);

            const int samples = 12;
            for (int i = 0; i <= samples; i++)
            {
                float t = waitClip.length * i / samples;
                waitClip.SampleAnimation(go, t);

                // In Interlude low two-handed grip, both hands sit well below shoulder/neck height
                // and stay close together on the sword hilt (unlike the later-chronicle right-shoulder carry).
                Assert.Less(rHand.position.y, rShoulder.position.y - 0.15f,
                    $"t={t:F3}s: right hand y={rHand.position.y:F3} too close to right shoulder y={rShoulder.position.y:F3} (shoulder carry?)");
                Assert.Less(lHand.position.y, neck.position.y - 0.12f,
                    $"t={t:F3}s: left hand y={lHand.position.y:F3} too high relative to neck y={neck.position.y:F3}");

                float handGap = Vector3.Distance(rHand.position, lHand.position);
                Assert.Less(handGap, 0.30f,
                    $"t={t:F3}s: hands too far apart ({handGap:F3}m) for Interlude two-handed 2HS grip");
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    static Transform FindBone(Transform root, string name)
    {
        if (root.name.Equals(name, StringComparison.OrdinalIgnoreCase))
            return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindBone(root.GetChild(i), name);
            if (found != null)
                return found;
        }
        return null;
    }
}
