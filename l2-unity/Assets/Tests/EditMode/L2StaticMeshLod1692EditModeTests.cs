using NUnit.Framework;
using UnityEngine;

/// <summary>Refs #1692: StaticMeshActor L2 LOD distance culling and GPU instancing compatibility.</summary>
public sealed class L2StaticMeshLod1692EditModeTests
{
    [Test]
    public void Clip_bands_scale_with_terrain_preset_like_l2_ini_ratios()
    {
        InterludeWorldViewDistance.Derived derived =
            InterludeWorldViewDistance.FromPresetIndices(3, 3);
        L2StaticMeshClipDistances.DrawBands bands = L2StaticMeshClipDistances.FromDerived(derived);

        float terrainDraw = derived.TerrainDrawMeters;
        float expectedStatic = terrainDraw * (L2StaticMeshClipDistances.DefaultStaticMeshClipUnits
            / InterludeVisibilityOptions.DefaultTerrainClip);
        float expectedLod = terrainDraw * (L2StaticMeshClipDistances.DefaultStaticMeshLodClipUnits
            / InterludeVisibilityOptions.DefaultTerrainClip);
        Assert.AreEqual(expectedStatic, bands.StaticMeshMeters, 1e-3f);
        Assert.AreEqual(expectedLod, bands.StaticMeshLodMeters, 1e-3f);
        Assert.Greater(bands.StaticMeshLodMeters, bands.StaticMeshMeters);
    }

    [Test]
    public void High_detail_L2CurrentLod_uses_shorter_static_mesh_band()
    {
        var bands = new L2StaticMeshClipDistances.DrawBands(72f, 90f);
        var flags = new L2InterludeStaticMeshActorRender
        {
            hasL2LodViewDuration = true,
            l2LodViewDuration = 1.8f,
            hasL2CurrentLod = true,
            l2CurrentLod = 2,
        };
        Assert.AreEqual(72f, L2StaticMeshLodDistancePolicy.MaxDrawDistanceMeters(flags, bands), 1e-3f);
        Assert.IsTrue(L2StaticMeshLodDistancePolicy.ShouldCull(80f, flags, bands));
        Assert.IsFalse(L2StaticMeshLodDistancePolicy.ShouldCull(40f, flags, bands));
    }

    [Test]
    public void L2Lod_metadata_without_current_lod_uses_static_mesh_lod_band()
    {
        var bands = new L2StaticMeshClipDistances.DrawBands(72f, 90f);
        var flags = new L2InterludeStaticMeshActorRender
        {
            hasL2LodViewDuration = true,
            l2LodViewDuration = 1.8f,
        };
        Assert.AreEqual(90f, L2StaticMeshLodDistancePolicy.MaxDrawDistanceMeters(flags, bands), 1e-3f);
    }

    [Test]
    public void bIgnoredRange_bypasses_distance_cull()
    {
        var bands = new L2StaticMeshClipDistances.DrawBands(72f, 90f);
        var flags = new L2InterludeStaticMeshActorRender { bIgnoredRange = true };
        Assert.IsFalse(L2StaticMeshLodDistancePolicy.ShouldCull(500f, flags, bands));
        Assert.IsTrue(float.IsPositiveInfinity(L2StaticMeshLodDistancePolicy.MaxDrawDistanceMeters(flags, bands)));
    }

    [Test]
    public void Runtime_cull_entry_toggles_force_rendering_off()
    {
        var root = new GameObject("lod-cull-test");
        try
        {
            var flags = root.AddComponent<L2InterludeStaticMeshActorRender>();
            var mesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mesh.transform.SetParent(root.transform, false);
            var renderer = mesh.GetComponent<MeshRenderer>();

            var entry = root.AddComponent<L2StaticMeshLodCullEntry>();
            entry.Bind(flags);

            entry.ApplyDistanceCull(true);
            Assert.IsTrue(renderer.forceRenderingOff);
            entry.ApplyDistanceCull(false);
            Assert.IsFalse(renderer.forceRenderingOff);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void Gpu_instancing_rejects_unlit_and_sway_actors()
    {
        var go = new GameObject("instancing-test");
        try
        {
            var renderer = go.AddComponent<MeshRenderer>();
            go.AddComponent<MeshFilter>().sharedMesh = new Mesh();
            var flags = go.AddComponent<L2InterludeStaticMeshActorRender>();

            flags.bUnlit = true;
            Assert.IsFalse(L2StaticMeshGpuInstancingPolicy.CanShareGpuInstancing(renderer, flags));

            flags.bUnlit = false;
            go.AddComponent<L2StaticMeshSway>();
            Assert.IsFalse(L2StaticMeshGpuInstancingPolicy.CanShareGpuInstancing(renderer, flags));
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }
}