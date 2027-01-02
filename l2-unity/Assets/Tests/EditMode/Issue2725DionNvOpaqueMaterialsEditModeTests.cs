using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2725: Dion North Village house meshes (H02/H03) drew see-through when self-illum wall
/// shaders used diffuse textures with A=0 texels or when baked map slots stayed on URP Lit forks.
/// </summary>
public sealed class Issue2725DionNvOpaqueMaterialsEditModeTests
{
    const string Pkg = "dion_northvillage_t";
    const string StaticMeshShader = "L2/World/StaticMeshModulate2X";
    const string ChainShader = "L2/World/Ue2Chain";
    const string DoorMat =
        "Assets/Resources/Data/Textures/dion_northvillage_t/Materials/di_door03.mat";

    static readonly string[] DionNvBuildingMaterialStems =
    {
        "di_wood",
        "di_wood02",
        "di_wood01c",
        "di_door03",
        "di_wall12",
        "di_wall11",
        "di_wall07",
        "di_wall11_win_light",
        "di_wall11a_light",
        "di_wall11_door_light",
        "di_wall02_win_light",
        "di_w_wall04a_light",
        "di_door06",
        "di_floor",
    };

    [Test]
    public void Committed_di_door03_is_opaque_static_mesh_modulate2x_with_zwrite()
    {
        Material committed = AssetDatabase.LoadAssetAtPath<Material>(DoorMat);
        Assert.IsNotNull(committed, DoorMat);
        Assert.AreEqual(StaticMeshShader, committed.shader.name);
        Assert.AreEqual(1f, committed.GetFloat("_ZWrite"), 1e-5f);
        Assert.AreEqual(1f, committed.GetFloat("_SrcBlend"), 1e-5f);
        Assert.AreEqual(0f, committed.GetFloat("_DstBlend"), 1e-5f);
        Assert.AreEqual(0f, committed.GetFloat("_AlphaClip"), 1e-5f);
        Assert.AreEqual("Opaque", committed.GetTag("RenderType", false));
    }

    [Test]
    public void Dion_nv_light_wall_shaders_evaluate_opaque_unblended_with_zwrite()
    {
        foreach (string stem in new[]
                 {
                     "di_wall11_win_light",
                     "di_wall11a_light",
                     "di_wall11_door_light",
                     "di_wall02_win_light",
                     "di_w_wall04a_light",
                 })
        {
            IReadOnlyDictionary<string, string> props =
                L2TwoSidedMaterials.RequirePackageChainProps(Pkg, stem);
            L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(Pkg, stem, props);
            Assert.AreEqual(0, eval.Errors.Count, stem + ": " + string.Join("; ", eval.Errors));
            Assert.IsFalse(eval.AlphaTest, stem);
            Assert.IsFalse(L2Ue2MaterialApply.IsBlended(eval), stem);
            Assert.IsTrue(eval.ZWrite, stem + " must write depth when Opacity=None");
            Assert.AreEqual(
                (int)UnityEngine.Rendering.RenderQueue.Geometry,
                L2Ue2MaterialApply.RenderQueueFor(eval),
                stem);
        }
    }

    [Test]
    public void Apply_on_light_wall_chain_sets_opaque_zwrite_on_ue2_chain()
    {
        const string stem = "di_wall11_win_light";
        IReadOnlyDictionary<string, string> props =
            L2TwoSidedMaterials.RequirePackageChainProps(Pkg, stem);
        L2Ue2MaterialChain.Eval eval = L2Ue2MaterialChain.Evaluate(Pkg, stem, props);
        Shader chain = Shader.Find(ChainShader);
        Assert.IsNotNull(chain, ChainShader);
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        try
        {
            L2Ue2MaterialApply.Apply(material, eval, 0f, _ => null, Pkg);
            Assert.AreEqual(ChainShader, material.shader.name);
            Assert.AreEqual(1f, material.GetFloat("_ZWrite"), 1e-5f);
            Assert.AreEqual(1f, material.GetFloat("_SrcBlend"), 1e-5f);
            Assert.AreEqual(0f, material.GetFloat("_DstBlend"), 1e-5f);
            Assert.AreEqual(0f, material.GetFloat("_AlphaClip"), 1e-5f);
            Assert.AreEqual("Opaque", material.GetTag("RenderType", false));
        }
        finally
        {
            Object.DestroyImmediate(material);
        }
    }

    [Test]
    public void Every_dion_nv_house_committed_material_is_opaque_with_zwrite()
    {
        string matRoot = "Assets/Resources/Data/Textures/dion_northvillage_t/Materials/";
        foreach (string stem in DionNvBuildingMaterialStems)
        {
            string path = matRoot + stem + ".mat";
            Assert.IsTrue(File.Exists(path), "missing " + path);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Assert.IsNotNull(mat, path);
            Assert.AreEqual(1f, mat.GetFloat("_ZWrite"), 1e-5f, stem);
            Assert.AreEqual(1f, mat.GetFloat("_SrcBlend"), 1e-5f, stem);
            Assert.AreEqual(0f, mat.GetFloat("_DstBlend"), 1e-5f, stem);
            Assert.AreEqual(0f, mat.GetFloat("_AlphaClip"), 1e-5f, stem);
            Assert.AreEqual("Opaque", mat.GetTag("RenderType", false), stem);
        }
    }

    [Test]
    public void Ue2_chain_shader_forces_opaque_output_alpha_when_not_blended()
    {
        string shaderPath = Path.Combine(
            Application.dataPath,
            "Resources/Data/Shaders/World/L2Ue2Chain.shader");
        string text = File.ReadAllText(shaderPath);
        Assert.That(
            text,
            Does.Contain("_HasOpacity < 0.5 && _SrcBlend == 1 && _DstBlend == 0")
                .And.Contain("alpha = 1.0"),
            "opaque chain forward pass must not pass diffuse A=0 through to the framebuffer (#2725)");
    }

    [Test]
    public void Static_mesh_modulate2x_ignores_texture_alpha_without_alpha_clip()
    {
        string shaderPath = Path.Combine(
            Application.dataPath,
            "Resources/Data/Shaders/World/L2StaticMeshModulate2X.shader");
        string text = File.ReadAllText(shaderPath);
        Assert.That(
            text,
            Does.Contain("Opaque UTexture: alpha channel is ignored unless AlphaTest is on"),
            "bare Dion_NV door/wall textures must not blend on stray alpha channel (#2725)");
    }
}