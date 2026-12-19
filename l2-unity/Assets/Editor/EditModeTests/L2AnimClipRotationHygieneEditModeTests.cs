using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class L2AnimClipRotationHygieneEditModeTests
{
    const string BonePath = "rig/spine";

    [Test]
    public void StripRedundantEulerCurves_removes_euler_when_quaternion_float_curves_exist()
    {
        Assert.GreaterOrEqual(L2AnimClipPipeline.RedundantEulerPolicyEpoch, 3);
        AnimationClip clip = new AnimationClip { name = "redundant-euler-quat-float" };
        try
        {
            SetQuaternionCurves(clip, BonePath);
            SetEulerAxisCurves(clip, BonePath, "localEulerAngles.");
            Assert.IsTrue(L2AnimClipPipeline.HasRedundantEulerCurves(clip));

            int removed = L2AnimClipPipeline.StripRedundantEulerCurves(clip);
            Assert.GreaterOrEqual(removed, 3);
            Assert.IsFalse(L2AnimClipPipeline.HasRedundantEulerCurves(clip));
        }
        finally
        {
            Object.DestroyImmediate(clip);
        }
    }

    [Test]
    public void StripRedundantEulerCurves_removes_euler_when_quaternion_is_only_on_m_RotationCurves()
    {
        Assert.GreaterOrEqual(L2AnimClipPipeline.RedundantEulerPolicyEpoch, 3);
        const string fbxPath =
            "Assets/Resources/Data/Animations/LineageNPCs/e_trader_FOrc_m00/Model/e_trader_FOrc_m00.fbx";
        AnimationClip src = AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<AnimationClip>()
            .FirstOrDefault(c => c != null && c.name.IndexOf("Wait_Hand", System.StringComparison.OrdinalIgnoreCase) >= 0);
        Assert.IsNotNull(src, "e_trader_FOrc_m00 FBX should embed Wait_Hand clip");

        AnimationClip copy = Object.Instantiate(src);
        copy.name = "e_trader_wait_rotation_hygiene_test";
        try
        {
            var so = new SerializedObject(copy);
            SerializedProperty rotCurves = so.FindProperty("m_RotationCurves");
            Assert.IsNotNull(rotCurves);
            Assert.Greater(rotCurves.arraySize, 0, "FBX clip should carry native quaternion rotation curves");
            string bone = rotCurves.GetArrayElementAtIndex(0).FindPropertyRelative("path").stringValue;
            Assert.IsFalse(string.IsNullOrEmpty(bone));

            SetEulerAxisCurves(copy, bone, "localEulerAngles.");
            Assert.IsTrue(L2AnimClipPipeline.HasRedundantEulerCurves(copy));

            L2AnimClipPipeline.PostProcessCreatureExportClip(copy);
            Assert.IsFalse(L2AnimClipPipeline.HasRedundantEulerCurves(copy));
        }
        finally
        {
            Object.DestroyImmediate(copy);
        }
    }

    static void SetQuaternionCurves(AnimationClip clip, string path)
    {
        var type = typeof(Transform);
        AnimationUtility.SetEditorCurve(
            clip,
            EditorCurveBinding.FloatCurve(path, type, "m_LocalRotation.x"),
            AnimationCurve.Linear(0f, 0f, 1f, 0f));
        AnimationUtility.SetEditorCurve(
            clip,
            EditorCurveBinding.FloatCurve(path, type, "m_LocalRotation.y"),
            AnimationCurve.Linear(0f, 0f, 1f, 0f));
        AnimationUtility.SetEditorCurve(
            clip,
            EditorCurveBinding.FloatCurve(path, type, "m_LocalRotation.z"),
            AnimationCurve.Linear(0f, 0f, 1f, 0f));
        AnimationUtility.SetEditorCurve(
            clip,
            EditorCurveBinding.FloatCurve(path, type, "m_LocalRotation.w"),
            AnimationCurve.Linear(0f, 1f, 1f, 1f));
    }

    static void SetEulerAxisCurves(AnimationClip clip, string path, string propertyPrefix)
    {
        var type = typeof(Transform);
        AnimationUtility.SetEditorCurve(
            clip,
            EditorCurveBinding.FloatCurve(path, type, propertyPrefix + "x"),
            AnimationCurve.Linear(0f, 0f, 1f, 5f));
        AnimationUtility.SetEditorCurve(
            clip,
            EditorCurveBinding.FloatCurve(path, type, propertyPrefix + "y"),
            AnimationCurve.Linear(0f, 0f, 1f, 5f));
        AnimationUtility.SetEditorCurve(
            clip,
            EditorCurveBinding.FloatCurve(path, type, propertyPrefix + "z"),
            AnimationCurve.Linear(0f, 0f, 1f, 5f));
    }
}