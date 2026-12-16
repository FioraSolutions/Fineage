using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>#2354 red-proof: fails on origin/dev committed .mat still on SpeedTree8.</summary>
public sealed class L2StaticMeshMaterialShaderRoleEditModeTests
{
    const string InteriorMat =
        "Assets/Resources/Data/Textures/interior_B_ch_t/Materials/z_ch01-2.mat";
    const string TreeLeafMat =
        "Assets/Resources/Data/Textures/gludio_tree_t/Materials/gludio_tree6_leaf_1.mat";

    const string StaticMeshShaderName = "L2/World/StaticMeshModulate2X";
    const string TreeLeafShaderName = "L2/World/TreeLeafModulate2X";

    [Test]
    public void Interior_committed_mat_uses_static_mesh_shader_not_speedtree()
    {
        Assert.IsTrue(File.Exists(InteriorMat), InteriorMat + " missing");
        Material material = AssetDatabase.LoadAssetAtPath<Material>(InteriorMat);
        Assert.IsNotNull(material);
        Assert.IsNotNull(material.shader);
        string sn = material.shader.name;
        Assert.AreEqual(StaticMeshShaderName, sn);
        Assert.IsFalse(sn.IndexOf("SpeedTree", System.StringComparison.OrdinalIgnoreCase) >= 0);
        Assert.IsTrue(material.HasProperty("_Cull"));
    }

    [Test]
    public void Tree_leaf_committed_mat_uses_tree_leaf_shader_not_speedtree()
    {
        Assert.IsTrue(File.Exists(TreeLeafMat), TreeLeafMat + " missing");
        Material material = AssetDatabase.LoadAssetAtPath<Material>(TreeLeafMat);
        Assert.IsNotNull(material);
        Assert.IsNotNull(material.shader);
        Assert.AreEqual(TreeLeafShaderName, material.shader.name);
        Assert.IsFalse(material.shader.name.IndexOf("SpeedTree", System.StringComparison.OrdinalIgnoreCase) >= 0);
    }
}