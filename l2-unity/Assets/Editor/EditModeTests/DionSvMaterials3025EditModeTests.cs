using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Refs #3025: Dion_SV_S / dion_sv_t gate sign and sibling bare textures must bind committed
/// StaticMeshModulate2X materials, not blank URP Lit forks under StaticMeshes/.
/// </summary>
public sealed class DionSvMaterials3025EditModeTests
{
    const string SignCommitted =
        "Assets/Resources/Data/Textures/dion_sv_t/Materials/di_s_sign1.mat";
    const string SignFork =
        "Assets/Resources/Data/StaticMeshes/Dion_SV_S/Materials/di_s_sign1.mat";
    const string RoofShaderCommitted =
        "Assets/Resources/Data/Textures/dion_sv_t/Materials/di_s_roof_t.mat";
    const string RoofShaderFork =
        "Assets/Resources/Data/StaticMeshes/Dion_SV_S/Materials/di_s_roof_t.mat";
    const string StaticMeshShader = "L2/World/StaticMeshModulate2X";

    [Test]
    public void Di_s_sign1_committed_material_has_diffuse_and_L2_world_shader()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(SignCommitted);
        Assert.IsNotNull(m, "missing committed material " + SignCommitted);
        Assert.AreEqual(StaticMeshShader, m.shader.name, SignCommitted);
        Texture baseMap = m.GetTexture("_BaseMap");
        Assert.IsNotNull(baseMap, SignCommitted + " _BaseMap");
        Assert.AreEqual("di_s_sign1", baseMap.name);
    }

    [Test]
    public void Di_s_sign1_static_mesh_fork_is_not_blank_urp_lit()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(SignFork);
        Assert.IsNotNull(m, SignFork);
        if (m.shader.name == "Universal Render Pipeline/Lit")
        {
            Texture baseMap = m.GetTexture("_BaseMap");
            Assert.IsNotNull(baseMap, SignFork + " still blank URP Lit");
        }
    }

    [Test]
    public void Di_s_roof_t_shader_material_is_bound_in_texture_package()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(RoofShaderCommitted);
        Assert.IsNotNull(m, RoofShaderCommitted);
        Assert.IsNotNull(m.GetTexture("_BaseMap"), RoofShaderCommitted);
        Assert.AreNotEqual("Universal Render Pipeline/Lit", m.shader.name, RoofShaderCommitted);

        var fork = AssetDatabase.LoadAssetAtPath<Material>(RoofShaderFork);
        Assert.IsNotNull(fork, RoofShaderFork);
        if (fork.shader.name == "Universal Render Pipeline/Lit")
            Assert.IsNotNull(fork.GetTexture("_BaseMap"), RoofShaderFork + " blank URP Lit fork");
    }
}