using System.Collections.Generic;
using NUnit.Framework;

/// <summary>Refs #3065: grouped / nested UE2 object refs must resolve through the props index.</summary>
public sealed class Issue3065Ue2ChainRefQualifyEditModeTests
{
    static Dictionary<string, string> ChainProps(string package, string shaderName)
    {
        IReadOnlyDictionary<string, string> chain =
            L2TwoSidedMaterials.RequirePackageChainProps(package, shaderName);
        return new Dictionary<string, string>(chain, System.StringComparer.OrdinalIgnoreCase);
    }

    [Test]
    public void Field_Deco_developer_floor2_Cube_resolves_developer_env_TexEnvMap()
    {
        L2TwoSidedMaterials.EnsureLoaded();
        var props = ChainProps("Field_Deco_Artifact_t", "developer_floor2_Cube");
        L2Ue2MaterialChain.Eval eval =
            L2Ue2MaterialChain.Evaluate("Field_Deco_Artifact_t", "developer_floor2_Cube", props);
        Assert.AreEqual(0, eval.Errors.Count, string.Join("\n", eval.Errors));
        StringAssert.Contains("developer_tower_floor2", eval.DiffuseTexture);
    }

    [Test]
    public void Interior_B_z_water01_resolves_Cubes_HighlightEnv01_specular()
    {
        L2TwoSidedMaterials.EnsureLoaded();
        var props = ChainProps("interior_B_t", "z_water01");
        L2Ue2MaterialChain.Eval eval =
            L2Ue2MaterialChain.Evaluate("interior_B_t", "z_water01", props);
        Assert.AreEqual(0, eval.Errors.Count, string.Join("\n", eval.Errors));
        Assert.IsFalse(string.IsNullOrEmpty(eval.SpecularTexture), "envmap specular chain must resolve");
    }

    [Test]
    public void FX_E_T_WaterShaderPan01_resolves_WaterSurfaceShaderSet_TexPanner1()
    {
        L2TwoSidedMaterials.EnsureLoaded();
        var props = ChainProps("FX_E_T", "WaterShaderPan01");
        L2Ue2MaterialChain.Eval eval =
            L2Ue2MaterialChain.Evaluate("FX_E_T", "WaterShaderPan01", props);
        Assert.AreEqual(0, eval.Errors.Count, string.Join("\n", eval.Errors));
        Assert.IsFalse(string.IsNullOrEmpty(eval.DiffuseTexture), "TexPanner1 chain must yield a diffuse texture");
    }

    [Test]
    public void FX_E_T_WaterShader01_resolves_grouped_reflection_combiner()
    {
        L2TwoSidedMaterials.EnsureLoaded();
        var props = ChainProps("FX_E_T", "WaterShader01");
        L2Ue2MaterialChain.Eval eval =
            L2Ue2MaterialChain.Evaluate("FX_E_T", "WaterShader01", props);
        Assert.AreEqual(0, eval.Errors.Count, string.Join("\n", eval.Errors));
        Assert.IsFalse(string.IsNullOrEmpty(eval.DiffuseTexture));
    }
}