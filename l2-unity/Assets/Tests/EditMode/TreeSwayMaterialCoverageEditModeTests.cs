using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2004: sway slot materials expose retail Frequency as serialized _SwaySpeed (actor motion is separate).
/// </summary>
public sealed class TreeSwayMaterialCoverageEditModeTests
{
    [Test]
    public void Metadata_matches_retail_table_for_speaking_tree_leaf()
    {
        L2StaticMeshSwayMaterialMetadata.ReloadForEditor();
        Assert.IsTrue(
            L2StaticMeshSwayMaterialMetadata.TryGetExpectedSwaySpeed("speaking_tree_t", "msleaf1_1", out float speed));
        Assert.AreEqual(15f, speed, 1e-4f);
    }

    [Test]
    public void EnsureTreeLeafShader_assigns_tree_leaf_shader_and_sway_speed()
    {
        L2StaticMeshMaterialRole.ReloadForEditor();
        L2StaticMeshSwayMaterialMetadata.ReloadForEditor();
        if (!L2TwoSidedMaterials.TryGetPackageChainProps(
                "gludio_tree_t", "gludio_tree6_leaf_1", out _, out var props))
        {
            Assert.Ignore("gludio_tree6_leaf_1 props missing in this checkout");
        }

        var eval = L2Ue2MaterialChain.Evaluate("gludio_tree_t", "gludio_tree6_leaf_1", props);
        Assert.AreEqual(0, eval.Errors.Count, string.Join("; ", eval.Errors));
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        try
        {
            L2StaticMeshSwayMaterialMetadata.EnsureTreeLeafShader(mat, eval, "gludio_tree_t");
            Assert.AreEqual(L2Ue2MaterialApply.TreeLeafShaderName, mat.shader.name);
            if (mat.HasProperty(L2StaticMeshSwayMaterialMetadata.SwaySpeedProperty))
            {
                Assert.IsTrue(
                    L2StaticMeshSwayMaterialMetadata.TryGetExpectedSwaySpeed(
                        "gludio_tree_t", "gludio_tree6_leaf_1", out float want));
                Assert.AreEqual(want, mat.GetFloat(L2StaticMeshSwayMaterialMetadata.SwaySpeedProperty), 1e-4f);
            }
        }
        finally
        {
            Object.DestroyImmediate(mat);
        }
    }
}