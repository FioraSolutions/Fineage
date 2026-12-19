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
    const float MaxRootFootPlaneDriftMeters = 0.025f;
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
            Transform root = FindBone(go.transform, "bip01");
            Transform lFoot = FindBone(go.transform, "bip01_l_foot");
            Transform rFoot = FindBone(go.transform, "bip01_r_foot");
            Assert.IsNotNull(root, label + ": bip01");
            Assert.IsNotNull(lFoot, label + ": bip01_l_foot");
            Assert.IsNotNull(rFoot, label + ": bip01_r_foot");

            int samples = 24;
            float maxLxz = 0f;
            float maxRxz = 0f;
            Vector3? lAt0 = null;
            Vector3? rAt0 = null;
            Vector3 lAtEnd = default;
            Vector3 rAtEnd = default;

            for (int i = 0; i <= samples; i++)
            {
                float t = clip.length * i / samples;
                clip.SampleAnimation(go, t);
                Vector3 lRel = FootOffsetOnRootPlane(root, lFoot);
                Vector3 rRel = FootOffsetOnRootPlane(root, rFoot);
                maxLxz = Mathf.Max(maxLxz, new Vector2(lRel.x, lRel.z).magnitude);
                maxRxz = Mathf.Max(maxRxz, new Vector2(rRel.x, rRel.z).magnitude);
                if (i == 0)
                {
                    lAt0 = lFoot.position;
                    rAt0 = rFoot.position;
                }

                if (i == samples)
                {
                    lAtEnd = lFoot.position;
                    rAtEnd = rFoot.position;
                }
            }

            Assert.Less(maxLxz, MaxRootFootPlaneDriftMeters,
                label + ": left foot XZ drift vs bip01 (idle skating)");
            Assert.Less(maxRxz, MaxRootFootPlaneDriftMeters,
                label + ": right foot XZ drift vs bip01 (idle skating)");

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

    static Vector3 FootOffsetOnRootPlane(Transform root, Transform foot)
    {
        Vector3 rel = foot.position - root.position;
        return new Vector3(rel.x, 0f, rel.z);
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