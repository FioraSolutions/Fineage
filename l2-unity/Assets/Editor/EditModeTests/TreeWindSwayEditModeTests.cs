using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Tree sway is a mechanism shared by every L2/World/Tree* material: the shader family
/// declares one wind path, and the D3D9 colour match stays on the modulate path.
/// Guards here fail if a future shader/bake migration silently drops the motion again
/// (regression 997480fe24).
///
/// Shader sources are read from <c>Assets</c> (text assets, not compiled objects), so the
/// paths go through <see cref="Application.dataPath"/> rather than the repository root:
/// the CI workspace layout is not <c>&lt;project&gt;/../..</c>.
/// </summary>
public sealed class TreeWindSwayEditModeTests
{
    const string WorldShaders = "Resources/Data/Shaders/World";
    const string LeafShader = "L2TreeLeafModulate2X.shader";
    const string BarkShader = "L2TreeModulate2X.shader";
    const string Common = "L2TreeCommon.hlsl";

    static string ShaderPath(string file) => Path.Combine(Application.dataPath, WorldShaders, file);

    [Test]
    public void Shared_tree_header_declares_the_world_wind()
    {
        string source = File.ReadAllText(ShaderPath(Common));
        StringAssert.Contains(L2WorldWind.DirectionGlobal, source, "one global wind for the family");
        StringAssert.Contains("L2_TreeSwayWorld", source, "shared displacement entry point");
        StringAssert.Contains("_SwayAmplitude", source, "per-material amplitude from bSwayObject");
        StringAssert.Contains("_SwaySpeed", source, "per-material Frequency");
    }

    [Test]
    public void Tree_sway_frequency_is_not_read_as_hertz()
    {
        string source = File.ReadAllText(ShaderPath(Common));
        StringAssert.Contains("/ 60.0", source,
            "UStaticMesh.Frequency is a per-minute sway count; treating it as hertz runs the crown at 15 Hz");
        StringAssert.DoesNotContain("float t = _Time.y * hertz", source,
            "the raw Frequency must never multiply time directly");
    }

    [Test]
    public void Both_tree_passes_use_the_shared_displacement()
    {
        foreach (string file in new[] { LeafShader, BarkShader })
        {
            string source = File.ReadAllText(ShaderPath(file));
            StringAssert.Contains("L2_TreeSwayWorld(", source, file + " must displace through the shared function");
            StringAssert.Contains("#include \"L2TreeCommon.hlsl\"", source, file + " must include the header");
            StringAssert.DoesNotContain("GetVertexPositionInputs(IN.positionOS.xyz)", source,
                file + " must transform the swayed world position, not the raw object position");
        }
    }

    [Test]
    public void Leaf_keeps_the_original_d3d9_render_state()
    {
        string source = File.ReadAllText(ShaderPath(LeafShader));
        StringAssert.Contains("SrcAlpha OneMinusSrcAlpha", source, "original leaf blend");
        // Every speaking_tree_t leaf material dumps ZWrite=false and renders in the
        // Transparent queue. #2010 read that as ZWrite=true, moved the crown to AlphaTest
        // and wrote depth; the alpha-0 half of each quad then punched opaque rectangles
        // into the depth buffer and the crown rendered as square plates (#2010 follow-up).
        StringAssert.Contains("ZWrite Off", source,
            "leaf depth write must stay off; a depth-writing crown renders as square plates");
        StringAssert.Contains("\"Queue\" = \"Transparent\"", source,
            "leaves belong in the Transparent queue, not AlphaTest");
        StringAssert.Contains("_L2TreatAsTwoSided", source,
            "TreatAsTwoSided must flip the backface normal, or both sides of a leaf bake flat");
        StringAssert.Contains("FRONT_FACE_SEMANTIC", source,
            "the side of the quad is only known in the fragment shader");
        StringAssert.Contains("1e-5", source,
            "D3D9 AlphaTest GREATER is strict; clip(a - 0) keeps fully transparent texels");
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
            // The original flag lives on the mesh (UStaticMesh.bSwayObject) and rotates the
            // whole actor, so bark and leaves of one tree swing together. A planted trunk
            // under a moving crown is the "extra static trunk" artefact.
            Assert.Greater(amplitude, 0f, "tree material " + mat.name + " lost its wind amplitude");
            if (mat.shader.name.EndsWith("TreeLeafModulate2X", System.StringComparison.Ordinal))
                moving++;
            else
                planted++;
        }

        Assert.Greater(moving, 0, "expected swaying leaf materials");
        Assert.Greater(planted, 0, "expected bark materials on the sway family");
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
        string script = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "scripts", "check-tree-wind-sway.py"));
        if (!File.Exists(script))
        {
            // The CI workspace is not <project>/../..; fall back to the repository-relative copy.
            script = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "scripts", "check-tree-wind-sway.py"));
        }

        Assert.IsTrue(File.Exists(script), "missing CI guard scripts/check-tree-wind-sway.py");
    }
}
