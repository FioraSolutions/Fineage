using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tree sway is a mechanism shared by every L2/World/Tree* material: the shader family
/// declares one wind path, and the D3D9 colour match stays on the modulate path.
/// Guards here fail if a future shader/bake migration silently drops the motion again
/// (regression 997480fe24).
/// </summary>
public sealed class TreeWindSwayEditModeTests
{
    const string WorldShaders = "Assets/Resources/Data/Shaders/World";
    const string LeafShaderPath = WorldShaders + "/L2TreeLeafModulate2X.shader";
    const string BarkShaderPath = WorldShaders + "/L2TreeModulate2X.shader";
    const string CommonPath = WorldShaders + "/L2TreeCommon.hlsl";
    const string SpeakingTreeMaterials =
        "Assets/Resources/Data/Textures/speaking_tree_t/Materials";

    static string RepoRoot =>
        Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));

    [Test]
    public void Shared_tree_header_declares_the_world_wind()
    {
        string source = File.ReadAllText(Path.Combine(RepoRoot, CommonPath));
        StringAssert.Contains(L2WorldWind.DirectionGlobal, source, "one global wind for the family");
        StringAssert.Contains("L2_TreeSwayWorld", source, "shared displacement entry point");
        StringAssert.Contains("_SwayAmplitude", source, "per-material amplitude from bSwayObject");
        StringAssert.Contains("_SwaySpeed", source, "per-material Frequency");
    }

    [Test]
    public void Both_tree_passes_use_the_shared_displacement()
    {
        foreach (string path in new[] { LeafShaderPath, BarkShaderPath })
        {
            string source = File.ReadAllText(Path.Combine(RepoRoot, path));
            StringAssert.Contains("L2_TreeSwayWorld(", source, path + " must displace through the shared function");
            StringAssert.Contains("#include \"L2TreeCommon.hlsl\"", source, path + " must include the header");
            StringAssert.DoesNotContain("GetVertexPositionInputs(IN.positionOS.xyz)", source,
                path + " must transform the swayed world position, not the raw object position");
        }
    }

    [Test]
    public void Leaf_keeps_the_original_d3d9_render_state()
    {
        string source = File.ReadAllText(Path.Combine(RepoRoot, LeafShaderPath));
        StringAssert.Contains("ZWrite Off", source,
            "leaves shipped ZWrite Off; the sway must not change the crown's look");
        StringAssert.Contains("SrcAlpha OneMinusSrcAlpha", source, "original leaf blend");
    }

    [Test]
    public void Every_shipped_tree_material_carries_a_wind_amplitude()
    {
        Material[] mats = Resources.LoadAll<Material>(
            "Data/Textures/speaking_tree_t/Materials");
        Assert.IsNotEmpty(mats, "expected the original speaking_tree_t materials");

        int moving = 0;
        int planted = 0;
        for (int i = 0; i < mats.Length; i++)
        {
            Material mat = mats[i];
            if (mat == null || mat.shader == null)
                continue;
            if (!mat.shader.name.StartsWith("L2/World/Tree", System.StringComparison.Ordinal))
            {
                Assert.Fail(mat.name + " left the L2/World/Tree* family (regression 997480fe24).");
            }

            Assert.IsTrue(mat.HasProperty(L2TreeSway.AmplitudeProperty), mat.name + " lost _SwayAmplitude");
            float amplitude = mat.GetFloat(L2TreeSway.AmplitudeProperty);
            if (mat.shader.name.EndsWith("TreeLeafModulate2X", System.StringComparison.Ordinal))
            {
                Assert.Greater(amplitude, 0f, "leaf crown " + mat.name + " has no wind amplitude");
                moving++;
            }
            else
            {
                Assert.AreEqual(0f, amplitude, 0.0001f, "bark " + mat.name + " must stay planted");
                planted++;
            }
        }

        Assert.Greater(moving, 0, "expected swaying leaf materials");
        Assert.Greater(planted, 0, "expected planted bark materials");
    }

    [Test]
    public void Shipped_leaf_materials_use_the_original_frequency()
    {
        Material[] mats = Resources.LoadAll<Material>(
            "Data/Textures/speaking_tree_t/Materials");
        int checkedCount = 0;
        for (int i = 0; i < mats.Length; i++)
        {
            Material mat = mats[i];
            if (mat == null || mat.shader == null)
                continue;
            if (!mat.shader.name.EndsWith("TreeLeafModulate2X", System.StringComparison.Ordinal))
                continue;
            Assert.AreEqual(15f, mat.GetFloat(L2TreeSway.SpeedProperty), 0.001f,
                "leaf " + mat.name + " must keep UStaticMesh.Frequency");
            checkedCount++;
        }

        Assert.Greater(checkedCount, 0);
    }

    [Test]
    public void Tree_wind_guard_script_exists()
    {
        string script = Path.Combine(RepoRoot, "scripts", "check-tree-wind-sway.py");
        Assert.IsTrue(File.Exists(script), "missing CI guard " + script);
    }
}
