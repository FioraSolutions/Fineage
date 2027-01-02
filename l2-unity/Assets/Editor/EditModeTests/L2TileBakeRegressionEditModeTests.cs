using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class L2TileBakeRegressionEditModeTests
{
    readonly List<Object> _createdAssets = new List<Object>();
    string _tempBaselineDir;
    const string RegressionFolder = "Assets/Temp/TileBakeRegressionTests";

    [SetUp]
    public void SetUp()
    {
        _tempBaselineDir = Path.Combine(
            Path.GetDirectoryName(Application.dataPath),
            "Temp",
            "TileBakeBaselineTests",
            System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempBaselineDir);
        EnsureRegressionAssetFolder();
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
        if (AssetDatabase.IsValidFolder(RegressionFolder))
            AssetDatabase.DeleteAsset(RegressionFolder);
        if (Directory.Exists(_tempBaselineDir))
            Directory.Delete(_tempBaselineDir, recursive: true);
    }

    static void EnsureRegressionAssetFolder()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Temp"))
            AssetDatabase.CreateFolder("Assets", "Temp");
        if (!AssetDatabase.IsValidFolder(RegressionFolder))
            AssetDatabase.CreateFolder("Assets/Temp", "TileBakeRegressionTests");
    }

    TerrainLayer CreateTerrainLayerAsset(string name, Texture2D diffuse)
    {
        EnsureRegressionAssetFolder();
        string path = RegressionFolder + "/" + name + ".asset";
        var layer = new TerrainLayer { diffuseTexture = diffuse };
        AssetDatabase.CreateAsset(layer, path);
        _createdAssets.Add(layer);
        return layer;
    }

    [Test]
    public void IsTerrainLayerDiffuseUnspecified_accepts_explicit_none_only()
    {
        Assert.IsTrue(TextureUtils.IsTerrainLayerDiffuseUnspecified("Texture=None"));
        Assert.IsFalse(TextureUtils.IsTerrainLayerDiffuseUnspecified(""));
        Assert.IsFalse(TextureUtils.IsTerrainLayerDiffuseUnspecified(null));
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
    public void ResolveTerrainLayerDiffuseAsset_returns_project_asset_for_themepark_19_17()
    {
        const string refText = "Texture=T_themepark.17_16BG";
        string path = TextureUtils.GetTexturePath(refText);
        Assert.IsFalse(string.IsNullOrEmpty(path));
        Texture2D asset = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        Assert.IsNotNull(asset, path);

        Texture2D resolved = TextureUtils.ResolveTerrainLayerDiffuseAsset(refText, loaded: null, "19_17 layer 1");
        Assert.AreSame(asset, resolved);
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
                "Texture=T_missing.does_not_exist", ephemeral, "test layer"));
        Object.DestroyImmediate(ephemeral);
    }

    [Test]
    public void CountBrokenDiffuse_counts_null_and_non_persistent_textures()
    {
        TerrainLayer persistent = CreateTerrainLayerAsset(
            "persistent_layer",
            AssetDatabase.LoadAssetAtPath<Texture2D>(TextureUtils.GetTexturePath("Texture=T_sland.SL_S6")));
        TerrainLayer broken = CreateTerrainLayerAsset("broken_layer", new Texture2D(2, 2));
        var layers = new[] { persistent, broken, null };
        Assert.AreEqual(2, L2TileBakeStructuralSnapshot.CountBrokenDiffuse(layers));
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

    [Test]
    public void TryWriteBaseline_refuses_broken_snapshots_without_allow_flag()
    {
        var snap = new L2TileBakeStructuralSnapshot
        {
            tileId = "broken",
            missingMaterialSlots = 1,
        };
        string path = Path.Combine(_tempBaselineDir, "broken.json");
        Assert.IsFalse(L2TileBakeRegressionValidator.TryWriteCapturedBaseline(
            snap, path, allowBrokenBaseline: false, out string report));
        Assert.That(report, Does.Contain("refusing"));
        Assert.IsFalse(File.Exists(path));
    }

    static void ExpectDeco(params string[] tiles)
    {
        foreach (string t in tiles)
            TerrainDecoGapExpectations.ExpectMissingDecoMeshes(t);
    }

    [Test]
    public void TryWriteBaseline_allows_null_terrain_layer_diffuse_without_allow_flag()
    {
        // On committed data null TerrainLayer diffuse is a warning, so it must not block a baseline.
        var snap = new L2TileBakeStructuralSnapshot
        {
            tileId = "nulldiffuse",
            terrainLayersWithNullDiffuse = 8,
        };
        string path = Path.Combine(_tempBaselineDir, "nulldiffuse.json");
        Assert.IsTrue(L2TileBakeRegressionValidator.TryWriteCapturedBaseline(
            snap, path, allowBrokenBaseline: false, out string report), report);
        Assert.IsTrue(File.Exists(path));
    }

    [Test]
    public void Committed_tiles_with_null_terrain_layer_diffuse_validate_ok_with_warning()
    {
        ExpectDeco("l2_lobby", "l2_lobby", "22_22", "22_22", "16_26", "16_26");
        foreach (string tile in new[] { "l2_lobby", "22_22", "16_26" })
        {
            L2TileBakeStructuralSnapshot snap = L2TileBakeStructuralSnapshot.Capture(tile);
            Assert.Greater(snap.terrainLayersWithNullDiffuse, 0, tile + " committed TerrainData has null diffuse (precondition)");
            Assert.IsTrue(L2TileBakeRegressionValidator.TryValidateTile(tile, out string report), tile + ": " + report);
        }
    }

    [Test]
    public void Null_terrain_layer_diffuse_right_after_GenerateTerrain_is_an_error()
    {
        ExpectDeco("22_22");
        Assert.IsFalse(L2TileBakeRegressionValidator.TryValidateTile(
            "22_22", out string report, terrainGeneratedInThisRun: true));
        Assert.That(report, Does.Contain("right after GenerateTerrain"));
    }

    [Test]
    public void Converted_terrain_of_committed_tiles_passes_structural_checks()
    {
        ExpectDeco("l2_lobby", "l2_lobby", "22_22", "22_22", "16_26", "16_26");
        foreach (string tile in new[] { "l2_lobby", "22_22", "16_26" })
        {
            L2ConvertedTerrainValidator.Result r = L2ConvertedTerrainValidator.Validate(tile);
            Assert.IsEmpty(r.errors, tile + ": " + string.Join(" | ", r.errors));
            Assert.AreEqual(r.sourceOverlayCount, r.enabledOverlayCount, tile + " overlay count");
        }
        Assert.AreEqual(0, L2ConvertedTerrainValidator.Validate("16_26").sourceOverlayCount, "16_26 is overlay-free");
        Assert.AreEqual(7, L2ConvertedTerrainValidator.Validate("22_22").sourceOverlayCount);
        Assert.AreEqual(21, L2ConvertedTerrainValidator.Validate("l2_lobby").sourceOverlayCount);
    }

    [Test]
    public void Mask_slice_averages_match_source_alphamaps_within_tolerance()
    {
        ExpectDeco("l2_lobby", "22_22");
        foreach (string tile in new[] { "l2_lobby", "22_22" })
        {
            L2ConvertedTerrainValidator.Result r = L2ConvertedTerrainValidator.Validate(tile);
            Assert.LessOrEqual(r.maxMaskAverageDiff, L2ConvertedTerrainValidator.MaskAverageTolerance, tile);
        }
    }

    [Test]
    public void Empty_or_gray_mask_slice_is_detected_by_average_difference()
    {
        // 22_22 slot 1 source mask average is ~0.31; an empty (0) or flat gray (0.5) slice is far outside 0.01.
        ExpectDeco("22_22");
        L2TerrainInfo info = L2T3DInfoParser.LoadMetadata("22_22");
        L2TerrainLayer[] slots = L2TerrainSourceSlotRule.PlaceBySourceSlot("22_22", info.uvLayers);
        float src = L2ConvertedTerrainValidator.AverageRed(slots[1].alphaMap);
        Assert.Greater(Mathf.Abs(0f - src), L2ConvertedTerrainValidator.MaskAverageTolerance, "empty slice");
        Assert.Greater(Mathf.Abs(0.5f - src), L2ConvertedTerrainValidator.MaskAverageTolerance, "gray slice");
        Assert.LessOrEqual(Mathf.Abs(src + 0.01f - src), L2ConvertedTerrainValidator.MaskAverageTolerance, "near-identical slice");
    }

    [Test]
    public void Overlay_count_mismatch_against_baseline_is_reported()
    {
        ExpectDeco("22_22", "22_22", "16_26", "16_26");
        L2TileBakeStructuralSnapshot snap = L2TileBakeStructuralSnapshot.Capture("22_22");
        L2TileBakeStructuralSnapshot baseline = L2TileBakeStructuralSnapshot.Capture("22_22");
        baseline.convertedEnabledOverlayCount = snap.convertedEnabledOverlayCount - 1;
        Assert.IsFalse(snap.MatchesBaseline(baseline, out string diff));
        Assert.That(diff, Does.Contain("convertedEnabledOverlayCount"));

        baseline = L2TileBakeStructuralSnapshot.Capture("16_26");
        L2TileBakeStructuralSnapshot broken = L2TileBakeStructuralSnapshot.Capture("16_26");
        broken.convertedEnabledOverlayCount = 1;
        Assert.IsFalse(broken.MatchesBaseline(baseline, out diff));
        Assert.That(diff, Does.Contain("convertedEnabledOverlayCount 1"));
    }
}