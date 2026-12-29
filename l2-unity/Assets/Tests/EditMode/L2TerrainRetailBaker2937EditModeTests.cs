using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>#2937 retail vertex grid laws (257 verts, UV i/256, UInt32 indices).</summary>
public sealed class L2TerrainRetailBaker2937EditModeTests
{
    [Test]
    public void Playtest_tiles_keep_Layers_and_Splatmap_on_committed_material()
    {
        foreach (string tile in new[] { "19_18", "20_18" })
        {
            string path = "Assets/Resources/Data/Maps/" + tile + "/" + tile + "_Mat.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Assert.IsNotNull(mat, path);
            Assert.IsNotNull(mat.GetTexture("_Layers"), tile + " _Layers");
            Assert.IsNotNull(mat.GetTexture("_Splatmaps"), tile + " _Splatmaps");
            Assert.IsNotNull(mat.GetTexture("_Layer_0"), tile + " _Layer_0");
        }
    }

    [Test]
    public void Retail_grid_uv_span_is_one_on_last_vertex()
    {
        var grid = TerrainRetailVertexGrid.FromHeightmap(new TerrainGridSpec(256, 256));
        Assert.AreEqual(257, grid.VertexWidth);
        Assert.AreEqual(256, grid.QuadsX);
        Vector2 uv = grid.MeshUv(256, 256);
        Assert.AreEqual(1f, uv.x, 1e-6f);
        Assert.AreEqual(1f, uv.y, 1e-6f);
        Assert.AreEqual(1f / 256f, grid.MeshUv(1, 0).x, 1e-6f);
    }

    [Test]
    public void Retail_grid_uses_uint32_indices()
    {
        var grid = TerrainRetailVertexGrid.FromHeightmap(new TerrainGridSpec(256, 256));
        Assert.AreEqual(66049, grid.VertexCount);
        Assert.AreEqual(UnityEngine.Rendering.IndexFormat.UInt32, grid.IndexFormat);
    }
}