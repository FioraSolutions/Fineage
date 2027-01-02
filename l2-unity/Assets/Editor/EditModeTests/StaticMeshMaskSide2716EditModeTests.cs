using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2716: World Shader *_mask / *_side materials (Execution Grounds) must resolve diffuse textures
/// referenced via inner UE2 packages (execution_tx) and bake with albedo, not blank URP Lit.
/// </summary>
public sealed class StaticMeshMaskSide2716EditModeTests
{
    static readonly string[] DionPunishMaskSideShaders =
    {
        "hope_gray01_mask",
        "hope_gray08_side",
        "hope_gray09_mask",
        "hope_gray10_mask",
        "hope_gray11_side",
        "hope_gray12_mask",
        "hope_gray13_mask",
        "hope_gray14_mask",
        "cut_gray01_mask",
        "coffin_gray10_mask",
        "tree_gray06_mask",
    };

    [Test]
    public void Dion_punish_mask_and_side_shader_props_evaluate_without_chain_errors()
    {
        foreach (string shaderName in DionPunishMaskSideShaders)
        {
            IReadOnlyDictionary<string, string> props =
                L2TwoSidedMaterials.RequirePackageChainProps("dion_punish_t", shaderName);
            L2Ue2MaterialChain.Eval eval =
                L2Ue2MaterialChain.Evaluate("dion_punish_t", shaderName, props);
            Assert.AreEqual(0, eval.Errors.Count,
                shaderName + ": " + string.Join("; ", eval.Errors));
            Assert.IsFalse(string.IsNullOrEmpty(eval.DiffuseTexture), shaderName + " DiffuseTexture");
            StringAssert.StartsWith("dion_punish_t.execution_tx.", eval.DiffuseTexture);
        }
    }

    [Test]
    public void Dion_punish_mask_and_side_materials_have_albedo_when_diffuse_png_committed()
    {
        string texRoot = Path.Combine(Application.dataPath, "Resources/Data/Textures/dion_punish_t");
        var failures = new List<string>();
        foreach (string shaderName in DionPunishMaskSideShaders)
        {
            string propsPath = Path.Combine(texRoot, "Shader", shaderName + ".props.txt");
            Assert.IsTrue(File.Exists(propsPath), propsPath);
            string body = File.ReadAllText(propsPath);
            string diffuseStem = L2Ue2MaterialChain.ShortName(
                L2Ue2MaterialChain.Evaluate("dion_punish_t", shaderName,
                    L2TwoSidedMaterials.RequirePackageChainProps("dion_punish_t", shaderName)).DiffuseTexture);
            string png = Path.Combine(texRoot, diffuseStem + ".png");
            if (!File.Exists(png))
                continue;

            string matRel = "Assets/Resources/Data/Textures/dion_punish_t/Materials/" + shaderName + ".mat";
            Material mat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(matRel);
            if (mat == null)
            {
                failures.Add(matRel + ": Material asset missing");
                continue;
            }

            Texture albedo = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : null;
            if (albedo == null && mat.HasProperty("_MainTex"))
                albedo = mat.GetTexture("_MainTex");
            if (albedo == null)
                failures.Add(matRel + ": no albedo after " + diffuseStem + ".png import — rebake shader material");
            else if (mat.shader != null && mat.shader.name == "Universal Render Pipeline/Lit")
                failures.Add(matRel + ": still URP Lit after rebake");
        }

        if (failures.Count > 0)
            Assert.Fail(string.Join("\n", failures));
    }
}