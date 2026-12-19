using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2564 — MFighter idle feet must not skate from loop-wrap discontinuity on native quaternion curves.
/// </summary>
public sealed class MFighterIdleFootStability2564EditModeTests
{
    const string WaitHandClipPath =
        "Assets/Resources/Data/Animations/Fighter/MFighter/Clips/MFighter_m000_b.ao_wait_Hand_MFighter.anim";
    const string PlayerPrefabPath =
        "Assets/Resources/Data/Animations/Fighter/MFighter/MFighter_anim_player.prefab";
    /// <summary>World XZ wander of a planted foot over one idle loop (translation skating on the ground).</summary>
    const float MaxWorldFootPlaneDriftMeters = 0.025f;
    const float MaxLoopSeamFootJumpMeters = 0.015f;

    static readonly string[] IdleClipPaths =
    {
        WaitHandClipPath,
        "Assets/Resources/Data/Animations/Fighter/MFighter/Clips/MFighter_m000_b.ao_wait_1HS_MFighter.anim",
        "Assets/Resources/Data/Animations/Fighter/MFighter/Clips/MFighter_m000_b.ao_atkWait_Hand_MFighter.anim",
    };

    [Test]
    public void Wait_Hand_clip_has_no_animated_child_bone_translation_curves()
    {
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(WaitHandClipPath);
        Assert.IsNotNull(clip);
        var so = new SerializedObject(clip);
        SerializedProperty pos = so.FindProperty("m_PositionCurves");
        Assert.IsNotNull(pos);
        const float tol = 1e-6f;
        for (int i = 0; i < pos.arraySize; i++)
        {
            SerializedProperty entry = pos.GetArrayElementAtIndex(i);
            string path = entry.FindPropertyRelative("path").stringValue;
            bool child = path.IndexOf("/bip01/", System.StringComparison.OrdinalIgnoreCase) >= 0
                         && !path.EndsWith("/bip01", System.StringComparison.OrdinalIgnoreCase);
            if (!child)
                continue;
            SerializedProperty keys = entry.FindPropertyRelative("curve.m_Curve");
            if (keys == null || keys.arraySize <= 1)
                continue;
            Vector3 v0 = ReadVectorKey(keys, 0);
            for (int k = 1; k < keys.arraySize; k++)
            {
                Vector3 vk = ReadVectorKey(keys, k);
                if ((vk - v0).sqrMagnitude > tol * tol)
                {
                    Assert.Fail(
                        "Animated child bone translation must be stripped (bind-pose offsets stay): " + path);
                }
            }
        }
    }

    static Vector3 ReadVectorKey(SerializedProperty keys, int index)
    {
        SerializedProperty value = keys.GetArrayElementAtIndex(index).FindPropertyRelative("value");
        return new Vector3(value.FindPropertyRelative("x").floatValue,
            value.FindPropertyRelative("y").floatValue,
            value.FindPropertyRelative("z").floatValue);
    }

    [Test]
    public void Wait_Hand_clip_has_no_open_native_loop_seam()
    {
        Assert.GreaterOrEqual(L2AnimClipPipeline.LoopSeamPolicyEpoch, 1);
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(WaitHandClipPath);
        Assert.IsNotNull(clip);
        Assert.IsFalse(L2AnimClipPipeline.NeedsLoopSeamClose(clip),
            "MFighter wait_Hand should be loop-seam closed on m_RotationCurves/m_PositionCurves");
    }

    [Test]
    public void MFighter_idle_clips_keep_feet_stable_on_the_ground_plane()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        Assert.IsNotNull(prefab, "Missing " + PlayerPrefabPath);

        foreach (string clipPath in IdleClipPaths)
        {
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            Assert.IsNotNull(clip, clipPath);
            AssertFootPlaneStability(prefab, clip, Path.GetFileName(clipPath));
        }
    }

    static void AssertFootPlaneStability(GameObject prefab, AnimationClip clip, string label)
    {
        GameObject go = UnityEngine.Object.Instantiate(prefab);
        try
        {
            Transform lFoot = FindBone(go.transform, "bip01_l_foot");
            Transform rFoot = FindBone(go.transform, "bip01_r_foot");
            Assert.IsNotNull(lFoot, label + ": bip01_l_foot");
            Assert.IsNotNull(rFoot, label + ": bip01_r_foot");

            int samples = 24;
            float maxLGround = 0f;
            float maxRGround = 0f;
            Vector3? lAt0 = null;
            Vector3? rAt0 = null;
            Vector3 lGround0 = default;
            Vector3 rGround0 = default;
            Vector3 lAtEnd = default;
            Vector3 rAtEnd = default;

            for (int i = 0; i <= samples; i++)
            {
                float t = clip.length * i / samples;
                clip.SampleAnimation(go, t);
                if (i == 0)
                {
                    lAt0 = lFoot.position;
                    rAt0 = rFoot.position;
                    lGround0 = FootOnGroundPlane(lFoot);
                    rGround0 = FootOnGroundPlane(rFoot);
                }
                else
                {
                    maxLGround = Mathf.Max(maxLGround, GroundPlaneDrift(lGround0, lFoot));
                    maxRGround = Mathf.Max(maxRGround, GroundPlaneDrift(rGround0, rFoot));
                }

                if (i == samples)
                {
                    lAtEnd = lFoot.position;
                    rAtEnd = rFoot.position;
                }
            }

            Assert.Less(maxLGround, MaxWorldFootPlaneDriftMeters,
                label + ": left foot world XZ skating on ground plane");
            Assert.Less(maxRGround, MaxWorldFootPlaneDriftMeters,
                label + ": right foot world XZ skating on ground plane");

            float lJump = Vector3.Distance(lAtEnd, lAt0.Value);
            float rJump = Vector3.Distance(rAtEnd, rAt0.Value);
            Assert.Less(lJump, MaxLoopSeamFootJumpMeters,
                label + ": left foot world jump across loop wrap");
            Assert.Less(rJump, MaxLoopSeamFootJumpMeters,
                label + ": right foot world jump across loop wrap");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    static Vector3 FootOnGroundPlane(Transform foot) => new Vector3(foot.position.x, 0f, foot.position.z);

    static float GroundPlaneDrift(Vector3 footGroundAtStart, Transform foot)
    {
        Vector3 now = FootOnGroundPlane(foot);
        return new Vector2(now.x - footGroundAtStart.x, now.z - footGroundAtStart.z).magnitude;
    }

    static Transform FindBone(Transform root, string nameLower)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name.Equals(nameLower, StringComparison.OrdinalIgnoreCase))
                return t;
        }

        return null;
    }
}