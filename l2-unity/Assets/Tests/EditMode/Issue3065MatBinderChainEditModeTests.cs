using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Refs #3065: tile rebake MatBinder must evaluate grouped Fallwater / Flameset chains via
/// <see cref="L2TwoSidedMaterials.RequirePackageChainProps"/>, not basename-only props paths.
/// </summary>
public sealed class Issue3065MatBinderChainEditModeTests
{
    const string DeFireGlowMat =
        "Assets/Resources/Data/Textures/FX_E_T/Materials/de_fire_glow_shader.mat";
    const string EvilFallwaterShMat =
        "Assets/Resources/Data/StaticMeshes/FX_E_S/Materials/evil_fallwater_sh.mat";
    const string OrenBareMat =
        "Assets/Resources/Data/StaticMeshes/Oren_HDT_PART2_S/Materials/oren_hdt_t005.mat";

    static Dictionary<string, string> ChainProps(string package, string shaderName)
    {
        IReadOnlyDictionary<string, string> chain =
            L2TwoSidedMaterials.RequirePackageChainProps(package, shaderName);
        return new Dictionary<string, string>(chain, System.StringComparer.OrdinalIgnoreCase);
    }

    [Test]
    public void De_fire_glow_shader_placeholder_name_resolves_from_asset_path()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(DeFireGlowMat);
        Assert.IsNotNull(mat, DeFireGlowMat);
        Assert.AreEqual("de_fire_glow_shader", mat.name,
            "committed mat internal name must match UE2 shader basename");
        Assert.IsTrue(
            L2StaticMeshCommittedMatBinding.TryGetShaderMaterialName(mat, DeFireGlowMat, out string shaderName));
        Assert.AreEqual("de_fire_glow_shader", shaderName);
    }

    [Test]
    public void Grouped_FX_E_T_evil_fallwater_sh_chain_has_fallwater_TexPanners()
    {
        L2TwoSidedMaterials.EnsureLoaded();
        var props = ChainProps("FX_E_T", "evil_fallwater_sh");
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("FX_E_T", "evil_fallwater_sh", props);
        Assert.AreEqual(0, eval.Errors.Count, string.Join("\n", eval.Errors));
        StringAssert.Contains("evil_fallwater01_pan", eval.DiffuseTexture);
    }

    [Test]
    public void Grouped_FX_E_T_elf_water_01sh_chain_has_fallwater_TexPanner()
    {
        L2TwoSidedMaterials.EnsureLoaded();
        var props = ChainProps("FX_E_T", "elf_water_01sh");
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate("FX_E_T", "elf_water_01sh", props);
        Assert.AreEqual(0, eval.Errors.Count, string.Join("\n", eval.Errors));
        Assert.IsTrue(
            props.ContainsKey("FX_E_T.fallwater.elf_water_01"),
            "group-qualified TexPanner key must be in package chain props");
    }

    [Test]
    public void Oren_HDT_bare_texture_slot_is_not_a_missing_shader_props_error()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(OrenBareMat);
        Assert.IsNotNull(mat, OrenBareMat);
        Assert.IsTrue(
            L2StaticMeshCommittedMatBinding.TryGetShaderMaterialName(mat, OrenBareMat, out string shaderName));
        Assert.AreEqual("oren_hdt_t005", shaderName);
        Assert.IsTrue(L2StaticMeshCommittedMatBinding.IsBareCommittedWorldTextureSlot(shaderName));
        string texPath = Path.Combine(
            Application.dataPath,
            "Resources/Data/Textures/oren_hdt_t/oren_hdt_t005.png");
        Assert.IsTrue(File.Exists(texPath), texPath);
    }

    [Test]
    public void Evil_fallwater_sh_committed_mat_resolves_chain_from_asset()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(EvilFallwaterShMat);
        Assert.IsNotNull(mat, EvilFallwaterShMat);
        Assert.IsTrue(L2TwoSidedMaterials.TryGetChainProps(mat, out string shaderName, out string package,
            out IReadOnlyDictionary<string, string> props));
        Assert.AreEqual("FX_E_T", package);
        Assert.AreEqual("evil_fallwater_sh", shaderName);
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(package, shaderName, props);
        Assert.AreEqual(0, eval.Errors.Count, string.Join("\n", eval.Errors));
    }
}