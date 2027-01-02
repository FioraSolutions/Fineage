using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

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
    public void bIgnoredRange_without_authored_cap_bypasses_distance_cull()
    {
        var bands = new L2StaticMeshClipDistances.DrawBands(72f, 90f);
        var flags = new L2InterludeStaticMeshActorRender { bIgnoredRange = true };
        Assert.IsFalse(L2StaticMeshLodDistancePolicy.ShouldCull(500f, flags, bands));
        Assert.IsTrue(float.IsPositiveInfinity(L2StaticMeshLodDistancePolicy.MaxDrawDistanceMeters(flags, bands)));
    }

    [Test]
    public void RangeForIgnoredRange_caps_bIgnoredRange_actors_in_meters_scaled_with_terrain_clip()
    {
        var bands = new L2StaticMeshClipDistances.DrawBands(72f, 90f);
        const float rangeUu = 20000f;
        const float terrainScale = 1.5f;
        float expectedMeters = rangeUu * L2WorldUnits.UuToUnity * terrainScale;
        var flags = new L2InterludeStaticMeshActorRender
        {
            bIgnoredRange = true,
            hasRangeForIgnoredRange = true,
            rangeForIgnoredRangeUu = rangeUu,
        };

        Assert.AreEqual(expectedMeters, L2StaticMeshLodDistancePolicy.MaxDrawDistanceMeters(flags, bands, terrainScale, default), 1e-3f);
        Assert.IsFalse(L2StaticMeshLodDistancePolicy.ShouldCull(expectedMeters - 1f, flags, bands, terrainScale, default));
        Assert.IsTrue(L2StaticMeshLodDistancePolicy.ShouldCull(expectedMeters + 1f, flags, bands, terrainScale, default));
    }

    [Test]
    public void RangeForIgnoredRange_without_bIgnoredRange_logs_and_uses_clip_bands()
    {
        var bands = new L2StaticMeshClipDistances.DrawBands(72f, 90f);
        var flags = new L2InterludeStaticMeshActorRender
        {
            hasRangeForIgnoredRange = true,
            rangeForIgnoredRangeUu = 20000f,
        };
        LogAssert.Expect(LogType.Error, new Regex("RangeForIgnoredRange without bIgnoredRange"));
        Assert.AreEqual(72f, L2StaticMeshLodDistancePolicy.MaxDrawDistanceMeters(flags, bands, 1f, default), 1e-3f);
    }

    [Test]
    public void Mesh_LodRange01_caps_high_detail_actor_below_static_mesh_band()
    {
        var bands = new L2StaticMeshClipDistances.DrawBands(400f, 500f);
        const float lod01Uu = 2625f;
        const float terrainScale = 1f;
        float capMeters = lod01Uu * L2WorldUnits.UuToUnity;
        var flags = new L2InterludeStaticMeshActorRender
        {
            hasL2LodViewDuration = true,
            l2LodViewDuration = 1.8f,
            hasL2CurrentLod = true,
            l2CurrentLod = 0,
        };
        var meshLod = new L2StaticMeshLodRangeData.MeshLod(true, lod01Uu, false, 0f);

        Assert.AreEqual(capMeters, L2StaticMeshLodDistancePolicy.MaxDrawDistanceMeters(flags, bands, terrainScale, meshLod), 1e-3f);
        Assert.Less(capMeters, bands.StaticMeshMeters);
    }

    [Test]
    public void Mesh_LodRange02_applies_when_actor_lod_is_one()
    {
        var bands = new L2StaticMeshClipDistances.DrawBands(72f, 400f);
        const float lod02Uu = 5250f;
        float capMeters = lod02Uu * L2WorldUnits.UuToUnity;
        var flags = new L2InterludeStaticMeshActorRender
        {
            hasL2LodViewDuration = true,
            l2LodViewDuration = 1.8f,
            hasL2CurrentLod = true,
            l2CurrentLod = 1,
        };
        var meshLod = new L2StaticMeshLodRangeData.MeshLod(false, 0f, true, lod02Uu);

        Assert.AreEqual(capMeters, L2StaticMeshLodDistancePolicy.MaxDrawDistanceMeters(flags, bands, 1f, meshLod), 1e-3f);
    }

    [Test]
    public void Clip_bands_and_RangeForIgnoredRange_both_scale_when_terrain_preset_changes()
    {
        InterludeWorldViewDistance.Derived near = InterludeWorldViewDistance.FromPresetIndices(0, 0);
        InterludeWorldViewDistance.Derived far = InterludeWorldViewDistance.FromPresetIndices(5, 5);
        L2StaticMeshClipDistances.DrawBands nearBands = L2StaticMeshClipDistances.FromDerived(near);
        L2StaticMeshClipDistances.DrawBands farBands = L2StaticMeshClipDistances.FromDerived(far);

        var flags = new L2InterludeStaticMeshActorRender
        {
            bIgnoredRange = true,
            hasRangeForIgnoredRange = true,
            rangeForIgnoredRangeUu = 10000f,
        };

        float nearCap = L2StaticMeshLodDistancePolicy.MaxDrawDistanceMeters(flags, nearBands, near.TerrainClipScale, default);
        float farCap = L2StaticMeshLodDistancePolicy.MaxDrawDistanceMeters(flags, farBands, far.TerrainClipScale, default);
        Assert.Greater(farCap, nearCap);
        Assert.Greater(farBands.StaticMeshMeters, nearBands.StaticMeshMeters);
    }

    [Test]
    public void LodRange_TSV_parser_rejects_malformed_rows()
    {
        string[] lines =
        {
            "mesh\tlodRange01\tlodRange02",
            "pkg.mesh\t1000\t",
            "pkg.mesh2\t\t2000",
        };
        L2StaticMeshLodRangeData.Parse(string.Join("\n", lines), "test.tsv", out Dictionary<string, L2StaticMeshLodRangeData.MeshLod> byMesh);
        Assert.AreEqual(2, byMesh.Count);
        Assert.IsTrue(byMesh.TryGetValue("pkg.mesh", out L2StaticMeshLodRangeData.MeshLod a));
        Assert.IsTrue(a.HasLodRange01);
        Assert.AreEqual(1000f, a.LodRange01Uu, 1e-3f);
    }

    [Test]
    public void T3d_parser_reads_RangeForIgnoredRange_on_ignored_range_actors()
    {
        string t3d = UnityEngine.Application.temporaryCachePath + "/sma-lod-range.t3d";
        System.IO.File.WriteAllText(
            t3d,
            "Begin Map\n"
            + "Begin Actor Class=StaticMeshActor Name=FightHall\n"
            + "    StaticMesh=StaticMesh'speakingfighter_s.SI_Fighter_Hall'\n"
            + "    Location=(X=0,Y=0,Z=0)\n"
            + "    RangeForIgnoredRange=20000.000000\n"
            + "    bIgnoredRange=True\n"
            + "End Actor\n"
            + "End Map\n");

        L2TerrainInfo info = L2T3DInfoParser.LoadStaticMeshInfo(t3d);
        Assert.AreEqual(1, info.staticMeshes.Count);
        var mesh = info.staticMeshes[0];
        Assert.IsTrue(mesh.render.bIgnoredRange);
        Assert.IsTrue(mesh.render.hasRangeForIgnoredRange);
        Assert.AreEqual(20000f, mesh.render.rangeForIgnoredRangeUu, 1e-3f);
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