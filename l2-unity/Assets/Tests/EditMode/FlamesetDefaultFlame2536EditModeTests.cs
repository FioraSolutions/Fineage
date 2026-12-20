using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2536: <c>FX_E_S.Flameset.Default_Flame01</c> brazier flames must use <c>L2/World/FlameAdd</c> and
/// <c>de_fire_glow_shader</c> must evaluate through Ue2Chain (Combiner + translucent), not baked FlameAdd.
/// </summary>
public sealed class FlamesetDefaultFlame2536EditModeTests
{
    const string DefaultFlameFinalMat =
        "Assets/Resources/Data/Textures/FX_E_T/Materials/Default_Flame_Final.mat";
    const string DeFireGlowShaderMat =
        "Assets/Resources/Data/Textures/FX_E_T/Materials/de_fire_glow_shader.mat";
    const string DeFireGlowShaderProps =
        "Assets/Resources/Data/Textures/FX_E_T/Shader/Flameset/de_fire_glow_shader.props.txt";

    [Test]
    public void Default_Flame_Final_committed_mat_uses_FlameAdd_shader()
    {
        L2StaticMeshMaterialRole.ReloadForEditor();
        Assert.IsTrue(
            L2StaticMeshMaterialRole.TryGetRole("FX_E_T", "Default_Flame_Final", out string role));
        Assert.AreEqual(L2StaticMeshMaterialRole.RoleFlameAdd, role);

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(DefaultFlameFinalMat);
        Assert.IsNotNull(mat, DefaultFlameFinalMat);
        Assert.IsNotNull(mat.shader, DefaultFlameFinalMat + " shader");
        Assert.AreEqual(L2StaticMeshMaterialRole.FlameAddShaderName, mat.shader.name);
        Assert.AreEqual((int)UnityEngine.Rendering.RenderQueue.Transparent, mat.renderQueue);
        Assert.IsNotNull(mat.GetTexture("_BaseMap"), "_BaseMap");
    }

    [Test]
    public void De_fire_glow_shader_committed_mat_uses_Ue2Chain_with_combiner()
    {
        L2TwoSidedMaterials.EnsureLoaded();
        Assert.IsTrue(L2TwoSidedMaterials.TryGetPackageChainProps(
            "FX_E_T", "de_fire_glow_shader", out IReadOnlyDictionary<string, string> props));
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("FX_E_T", "de_fire_glow_shader", props);
        Assert.AreEqual(0, eval.Errors.Count, string.Join("\n", eval.Errors));
        Assert.IsTrue(L2Ue2MaterialChain.NeedsChainShader(eval));
        Assert.AreEqual(L2Ue2MaterialChain.CombineMaterial2Kind.FadeColor, eval.CombineMaterial2);
        Assert.AreEqual(5, eval.SrcBlend);
        Assert.AreEqual(10, eval.DstBlend);

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(DeFireGlowShaderMat);
        Assert.IsNotNull(mat, DeFireGlowShaderMat);
        Assert.IsNotNull(mat.shader, DeFireGlowShaderMat + " shader");
        Assert.AreEqual(L2Ue2MaterialChain.ChainShaderName, mat.shader.name);
        Assert.AreNotEqual(L2StaticMeshMaterialRole.FlameAddShaderName, mat.shader.name);
        Assert.Greater(mat.GetFloat("_HasCombine"), 0.5f);
    }

    [Test]
    public void Apply_eval_Default_Flame_Final_routes_to_FlameAdd_in_memory()
    {
        L2TwoSidedMaterials.EnsureLoaded();
        Assert.IsTrue(L2TwoSidedMaterials.TryGetPackageChainProps(
            "FX_E_T", "Default_Flame_Final", out IReadOnlyDictionary<string, string> props));
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("FX_E_T", "Default_Flame_Final", props);
        Assert.AreEqual(0, eval.Errors.Count, string.Join("\n", eval.Errors));

        Shader boot = Shader.Find("Universal Render Pipeline/Lit");
        Assert.IsNotNull(boot);
        var mat = new Material(boot);
        try
        {
            L2Ue2MaterialApply.Apply(mat, eval, 0f, _ => null, "FX_E_T");
            Assert.AreEqual(L2StaticMeshMaterialRole.FlameAddShaderName, mat.shader.name);
        }
        finally
        {
            Object.DestroyImmediate(mat);
        }
    }
}