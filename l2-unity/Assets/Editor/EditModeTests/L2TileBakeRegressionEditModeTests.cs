using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class L2TileBakeRegressionEditModeTests
{
    [Test]
    public void Placement_layer_resolves_StaticMesh_when_blocking_zero_extent_traces()
    {
        var flags = new L2InterludeStaticMeshActorCollision { bBlockZeroExtentTraces = true };
        int layer = L2InterludeStaticMeshPlacementLayer.ResolveLayerIndex(flags);
        Assert.AreEqual(LayerMask.NameToLayer("StaticMesh"), layer);
    }

    [Test]
    public void Placement_layer_resolves_ignore_raycast_when_not_blocking_zero_extent_traces()
    {
        var flags = new L2InterludeStaticMeshActorCollision { bBlockZeroExtentTraces = false };
        int layer = L2InterludeStaticMeshPlacementLayer.ResolveLayerIndex(flags);
        Assert.AreEqual(LayerMask.NameToLayer("Ignore Raycast"), layer);
    }

    [Test]
    public void Foliage_only_flame_with_block_zero_extent_keeps_full_render_mesh_collider()
    {
        const string meshPath = "Assets/Resources/Data/StaticMeshes/FX_E_S/Default_Flame01.fbx";
        GameObject meshPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(meshPath);
        Assert.IsNotNull(meshPrefab, meshPath);
        MeshFilter mf = meshPrefab.GetComponentInChildren<MeshFilter>();
        MeshRenderer mr = meshPrefab.GetComponentInChildren<MeshRenderer>();
        Assert.IsNotNull(mf);
        Assert.IsNotNull(mr);

        L2StaticMeshColliderBake.L2StaticMeshColliderMeshResult withoutFlag =
            L2StaticMeshColliderBake.ResolveColliderMesh(mf.sharedMesh, mr.sharedMaterials, "test_flame");
        Assert.AreEqual(L2StaticMeshColliderBake.ColliderMeshKind.FoliageOnly, withoutFlag.Kind);

        L2StaticMeshColliderBake.L2StaticMeshColliderMeshResult withFlag =
            L2StaticMeshColliderBake.ResolveColliderMesh(
                mf.sharedMesh, mr.sharedMaterials, "test_flame", blockZeroExtentTraces: true);
        Assert.AreEqual(L2StaticMeshColliderBake.ColliderMeshKind.FullRenderMesh, withFlag.Kind);
        Assert.AreSame(mf.sharedMesh, withFlag.Mesh);
    }

    [Test]
    public void Terrain_layer_diffuse_resolver_uses_project_texture_asset()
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
    public void Committed_l2_lobby_structural_snapshot_matches_baseline()
    {
        L2TileBakeStructuralSnapshot captured = L2TileBakeStructuralSnapshot.Capture("l2_lobby");
        Assert.IsTrue(
            L2TileBakeRegressionValidator.TryValidateCaptured(captured, out string report),
            report);
    }

    [Test]
    public void Committed_22_22_structural_snapshot_matches_baseline()
    {
        L2TileBakeStructuralSnapshot captured = L2TileBakeStructuralSnapshot.Capture("22_22");
        Assert.IsTrue(
            L2TileBakeRegressionValidator.TryValidateCaptured(captured, out string report),
            report);
    }

    [Test]
    public void Referenced_l2_lobby_terrain_layers_keep_diffuse_bindings()
    {
        L2TileBakeStructuralSnapshot captured = L2TileBakeStructuralSnapshot.Capture("l2_lobby");
        Assert.Greater(captured.terrainReferencedLayerCount, 0, "l2_lobby should reference terrain layers");
        Assert.AreEqual(
            0,
            captured.terrainLayersWithNullDiffuse,
            "rebake must not clear TerrainLayer.diffuseTexture on referenced layers");
    }

    [Test]
    public void Validator_reports_layer_histogram_deltas()
    {
        var baseline = new L2TileBakeStructuralSnapshot
        {
            tileId = "test_tile",
            meshFilterCount = 10,
            meshColliderCount = 5,
            layerHistogram = new[]
            {
                new L2TileBakeStructuralSnapshot.LayerCount { layer = 7, count = 10 },
            },
        };
        var actual = new L2TileBakeStructuralSnapshot
        {
            tileId = "test_tile",
            meshFilterCount = 10,
            meshColliderCount = 4,
            layerHistogram = new[]
            {
                new L2TileBakeStructuralSnapshot.LayerCount { layer = 0, count = 3 },
                new L2TileBakeStructuralSnapshot.LayerCount { layer = 7, count = 7 },
            },
        };
        Assert.IsFalse(actual.MatchesBaseline(baseline, out string diff));
        Assert.That(diff, Does.Contain("meshColliderCount"));
        Assert.That(diff, Does.Contain("layer L7"));
    }
}