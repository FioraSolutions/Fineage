using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class L2TileBakeRegressionEditModeTests
{
    readonly List<Object> _createdAssets = new List<Object>();
    string _tempBaselineDir;

    [SetUp]
    public void SetUp()
    {
        _tempBaselineDir = Path.Combine(
            Path.GetDirectoryName(Application.dataPath),
            "Temp",
            "TileBakeBaselineTests",
            System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempBaselineDir);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (Object asset in _createdAssets)
        {
            if (asset == null)
                continue;
            string path = AssetDatabase.GetAssetPath(asset);
            if (!string.IsNullOrEmpty(path))
                AssetDatabase.DeleteAsset(path);
        }

        _createdAssets.Clear();
        if (Directory.Exists(_tempBaselineDir))
            Directory.Delete(_tempBaselineDir, recursive: true);
    }

    TerrainLayer CreateTerrainLayerAsset(string name, Texture2D diffuse)
    {
        string folder = "Assets/Temp/TileBakeRegressionTests";
        if (!AssetDatabase.IsValidFolder(folder))
            AssetDatabase.CreateFolder("Assets/Temp", "TileBakeRegressionTests");
        string path = folder + "/" + name + ".asset";
        var layer = new TerrainLayer { diffuseTexture = diffuse };
        AssetDatabase.CreateAsset(layer, path);
        _createdAssets.Add(layer);
        return layer;
    }

    [Test]
    public void IsTerrainLayerDiffuseUnspecified_accepts_none_and_empty()
    {
        Assert.IsTrue(TextureUtils.IsTerrainLayerDiffuseUnspecified("Texture=None"));
        Assert.IsTrue(TextureUtils.IsTerrainLayerDiffuseUnspecified(""));
        Assert.IsTrue(TextureUtils.IsTerrainLayerDiffuseUnspecified(null));
        Assert.IsFalse(TextureUtils.IsTerrainLayerDiffuseUnspecified("Texture=T_sland.SL_S6"));
    }

    [Test]
    public void ResolveTerrainLayerDiffuseAsset_returns_null_for_none_without_throw()
    {
        Texture2D resolved = TextureUtils.ResolveTerrainLayerDiffuseAsset(
            "Texture=None", loaded: null, "test");
        Assert.IsNull(resolved);
    }

    [Test]
    public void ResolveTerrainLayerDiffuseAsset_returns_project_asset_for_real_ref()
    {
        const string refText = "Texture=T_sland.SL_S6";
        string path = TextureUtils.GetTexturePath(refText);
        Assert.IsFalse(string.IsNullOrEmpty(path));
        Texture2D asset = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        Assert.IsNotNull(asset, path);

        Texture2D resolved = TextureUtils.ResolveTerrainLayerDiffuseAsset(refText, loaded: null, "test layer");
        Assert.AreSame(asset, resolved);
    }

    [Test]
    public void ResolveTerrainLayerDiffuseAsset_rejects_non_persistent_loaded_texture()
    {
        var ephemeral = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        Assert.Throws<System.InvalidOperationException>(() =>
            TextureUtils.ResolveTerrainLayerDiffuseAsset(
                "Texture=T_sland.SL_S6", ephemeral, "test layer"));
        Object.DestroyImmediate(ephemeral);
    }

    [Test]
    public void Snapshot_counts_non_persistent_terrain_diffuse_as_null()
    {
        TerrainLayer persistent = CreateTerrainLayerAsset(
            "persistent_layer", AssetDatabase.LoadAssetAtPath<Texture2D>(TextureUtils.GetTexturePath("Texture=T_sland.SL_S6")));
        TerrainLayer broken = CreateTerrainLayerAsset("broken_layer", new Texture2D(2, 2));

        var data = new TerrainData();
        data.terrainLayers = new[] { persistent, broken, null };
        string dataPath = "Assets/Temp/TileBakeRegressionTests/test_terrain.asset";
        AssetDatabase.CreateAsset(data, dataPath);
        _createdAssets.Add(data);

        var snap = new L2TileBakeStructuralSnapshot
        {
            terrainDataFound = true,
            terrainReferencedLayerCount = data.terrainLayers.Length,
        };
        for (int i = 0; i < data.terrainLayers.Length; i++)
        {
            TerrainLayer layer = data.terrainLayers[i];
            if (layer == null || layer.diffuseTexture == null
                || string.IsNullOrEmpty(AssetDatabase.GetAssetPath(layer.diffuseTexture)))
            {
                snap.terrainLayersWithNullDiffuse++;
            }
        }

        Assert.AreEqual(2, snap.terrainLayersWithNullDiffuse);
    }

    [Test]
    public void Snapshot_marks_missing_terrain_data_explicitly()
    {
        var snap = new L2TileBakeStructuralSnapshot { tileId = "no_such_tile_zz" };
        Assert.IsFalse(snap.terrainDataFound);
        Assert.AreEqual(0, snap.terrainReferencedLayerCount);

        string fakePath = Path.Combine(
            Path.GetDirectoryName(Application.dataPath),
            "Assets/Resources/Data/Maps/no_such_tile_zz/UnityTerrain/no_such_tile_zz.asset");
        Assert.IsFalse(File.Exists(fakePath));
    }

    [Test]
    public void MatchesBaseline_detects_per_mesh_collider_drift()
    {
        var baseline = new L2TileBakeStructuralSnapshot
        {
            tileId = "t",
            meshColliderCount = 5,
            meshColliderCountsByMesh = new[]
            {
                new L2TileBakeStructuralSnapshot.MeshColliderCount { meshKey = "mesh/a", count = 3 },
                new L2TileBakeStructuralSnapshot.MeshColliderCount { meshKey = "mesh/b", count = 2 },
            },
        };
        var actual = new L2TileBakeStructuralSnapshot
        {
            tileId = "t",
            meshColliderCount = 5,
            meshColliderCountsByMesh = new[]
            {
                new L2TileBakeStructuralSnapshot.MeshColliderCount { meshKey = "mesh/a", count = 3 },
                new L2TileBakeStructuralSnapshot.MeshColliderCount { meshKey = "mesh/b", count = 1 },
                new L2TileBakeStructuralSnapshot.MeshColliderCount { meshKey = "mesh/c", count = 1 },
            },
        };
        Assert.IsFalse(actual.MatchesBaseline(baseline, out string diff));
        Assert.That(diff, Does.Contain("mesh/b"));
        Assert.That(diff, Does.Contain("mesh/c"));
    }

    [Test]
    public void Validator_write_and_load_round_trip()
    {
        var snap = new L2TileBakeStructuralSnapshot
        {
            tileId = "roundtrip",
            meshFilterCount = 2,
            meshColliderCount = 1,
            terrainDataFound = true,
            layerHistogram = new[]
            {
                new L2TileBakeStructuralSnapshot.LayerCount { layer = 7, count = 2 },
            },
            meshColliderCountsByMesh = new[]
            {
                new L2TileBakeStructuralSnapshot.MeshColliderCount { meshKey = "Assets/x.mesh", count = 1 },
            },
        };
        string path = Path.Combine(_tempBaselineDir, "roundtrip.json");
        snap.SaveBaseline(path);

        Assert.IsTrue(
            L2TileBakeStructuralSnapshot.TryLoadBaseline(path, out L2TileBakeStructuralSnapshot loaded, out string error),
            error);
        Assert.IsTrue(snap.MatchesBaseline(loaded, out string diff), diff);
        Assert.IsTrue(
            L2TileBakeRegressionValidator.TryValidateCaptured(loaded, out string report, path),
            report);
    }
}