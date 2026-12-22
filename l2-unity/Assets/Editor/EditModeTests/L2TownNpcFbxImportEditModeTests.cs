using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>#2417: Unified NPC/monster FBX import contract must default to KeyframeReduction.</summary>
public sealed class L2TownNpcFbxImportEditModeTests
{
    private const string SampleCompressedNpcFbx =
        "Assets/Resources/Data/Animations/LineageNPCs/a_teleporter_FElf_m00/Model/a_teleporter_FElf_m00.fbx";
    private const string SampleCompressedAnim =
        "Assets/Resources/Data/Animations/LineageNPCs/a_teleporter_FElf_m00/Model/a_teleporter_FElf_m00.ao_a_teleporter_FElf_m00.ao_Death_Hand.anim";

    [Test]
    public void Default_animation_compression_uses_keyframe_reduction_with_tight_tolerances()
    {
        Assert.AreEqual(
            ModelImporterAnimationCompression.KeyframeReduction,
            L2TownNpcFbxImport.DefaultAnimationCompression);
        Assert.IsTrue(L2TownNpcFbxImport.DefaultResampleCurves);
        Assert.Greater(L2TownNpcFbxImport.DefaultAnimationRotationError, 0f);
        Assert.LessOrEqual(L2TownNpcFbxImport.DefaultAnimationRotationError, 0.5f);
        Assert.Greater(L2TownNpcFbxImport.DefaultAnimationPositionError, 0f);
        Assert.LessOrEqual(L2TownNpcFbxImport.DefaultAnimationPositionError, 0.5f);
        Assert.Greater(L2TownNpcFbxImport.DefaultAnimationScaleError, 0f);
        Assert.LessOrEqual(L2TownNpcFbxImport.DefaultAnimationScaleError, 0.5f);
    }

    [Test]
    public void Sample_npc_fbx_satisfies_meter_and_keyframe_reduction_contract()
    {
        var imp = AssetImporter.GetAtPath(SampleCompressedNpcFbx) as ModelImporter;
        Assert.IsNotNull(imp, "Missing ModelImporter at " + SampleCompressedNpcFbx);

        Assert.DoesNotThrow(() => L2TownNpcFbxImport.AssertMeterImporter(SampleCompressedNpcFbx));
        Assert.AreEqual(ModelImporterAnimationCompression.KeyframeReduction, imp.animationCompression);
        Assert.IsTrue(imp.resampleCurves);
        Assert.AreEqual(L2TownNpcFbxImport.DefaultAnimationRotationError, imp.animationRotationError, 1e-4f);
        Assert.AreEqual(L2TownNpcFbxImport.DefaultAnimationPositionError, imp.animationPositionError, 1e-4f);
        Assert.AreEqual(L2TownNpcFbxImport.DefaultAnimationScaleError, imp.animationScaleError, 1e-4f);
    }

    [Test]
    public void Sample_recompressed_anim_preserves_runtime_curves_without_editor_bloat()
    {
        Assert.GreaterOrEqual(L2AnimClipPipeline.RedundantEulerPolicyEpoch, 4);
        string yaml = File.ReadAllText(Path.GetFullPath(SampleCompressedAnim));
        StringAssert.Contains("\n  m_EditorCurves: []\n", yaml);
        StringAssert.Contains("\n  m_EulerEditorCurves: []\n", yaml);
        Assert.IsFalse(
            L2AnimClipPipeline.HasRedundantEulerFloatCurvesInAnimYaml(yaml),
            "Committed .anim must not duplicate euler float curves with quaternion floats");

        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(SampleCompressedAnim);
        Assert.IsNotNull(clip, "Missing AnimationClip at " + SampleCompressedAnim);
        Assert.Greater(clip.length, 0.5f);
        Assert.Greater(AnimationUtility.GetCurveBindings(clip).Length, 20);
    }
}
