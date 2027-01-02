using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>#2264: terrain/pawn Video presets drive one shared view-distance profile (camera, fog, streaming, basemap).</summary>
public sealed class InterludeWorldViewDistanceEditModeTests
{
    const float Uu = L2WorldUnits.UuToUnity;
    const string OrcStone5Mat =
        "Assets/Resources/Data/Textures/field_deco_T/Materials/orcstone5.mat";

    [TearDown]
    public void TearDown() => VisibilityTerrainRegistry.Clear();

    [Test]
    public void Preset_indices_match_interlude_clipping_tables()
    {
        for (int i = 0; i < InterludeVisibilityOptions.RangePresetLabels.Length; i++)
        {
            InterludeWorldViewDistance.Derived derived = InterludeWorldViewDistance.FromPresetIndices(i, i);
            float expectedTerrainMeters = InterludeVisibilityOptions.TerrainClipPresetToUnits[i]
                * InterludeVisibilityOptions.TerrainClipMetersPerUnit;
            float expectedPawnMeters = InterludeVisibilityOptions.PawnClipPresetToUnits[i]
                * InterludeVisibilityOptions.PawnClipMetersPerUnit;
            Assert.AreEqual(expectedTerrainMeters, derived.TerrainDrawMeters, 1e-3f, "terrain preset " + i);
            Assert.AreEqual(expectedPawnMeters, derived.PawnDrawMeters, 1e-3f, "pawn preset " + i);
        }
    }

    [TestCase(0, 4f, 72f, 0.5f)]
    [TestCase(2, 8f, 144f, 1f)]
    [TestCase(5, 12f, 216f, 1.5f)]
    public void Terrain_tier_scales_camera_fog_streaming_and_basemap(
        int terrainPreset,
        float terrainUnits,
        float terrainDrawMeters,
        float clipScale)
    {
        InterludeWorldViewDistance.Derived derived =
            InterludeWorldViewDistance.FromPresetIndices(terrainPreset, terrainPreset);
        Assert.AreEqual(terrainUnits, derived.TerrainClipUnits, 1e-3f);
        Assert.AreEqual(terrainDrawMeters, derived.TerrainDrawMeters, 1e-3f);
        Assert.AreEqual(clipScale, derived.TerrainClipScale, 1e-3f);
        Assert.AreEqual(clipScale, derived.FogDistanceScale, 1e-3f);

        float pawnMeters = InterludeVisibilityOptions.PawnClipPresetToUnits[terrainPreset]
            * InterludeVisibilityOptions.PawnClipMetersPerUnit;
        Assert.AreEqual(
            Mathf.Max(terrainDrawMeters, pawnMeters) + InterludeWorldViewDistance.CameraFarClipMarginMeters,
            derived.CameraFarClipMeters,
            1e-3f);

        Assert.AreEqual(
            InterludeWorldViewDistance.ReferenceTilePreloadDistanceUu * clipScale,
            derived.TilePreloadDistanceUu,
            1e-3f);
        Assert.AreEqual(
            InterludeWorldViewDistance.ReferenceTerrainBasemapDistanceMeters * clipScale,
            derived.TerrainBasemapDistanceMeters,
            1e-3f);
        Assert.AreEqual(
            InterludeWorldViewDistance.ReferenceTerrainDetailObjectDistanceMeters * clipScale,
            derived.TerrainDetailObjectDistanceMeters,
            1e-3f);
    }

    [Test]
    public void Zone_fog_scales_with_terrain_clip_like_interlude()
    {
        L2ZoneRenderTable table = LoadZoneTable();
        var errors = new System.Collections.Generic.List<string>();
        Assert.IsTrue(table.TryDistanceFog("20_22", out L2ZoneRenderTable.DistanceFog fog, errors));
        Assert.AreEqual(0, errors.Count);

        L2ZoneRenderTable.DistanceFogGlobals(fog, Uu, out float baseEnd, out float baseScale, out bool baseEnable);
        Assert.IsTrue(baseEnable);

        const float scale = 1.5f;
        InterludeWorldViewDistance.ScaleZoneFogGlobals(fog, Uu, scale, out float endMeters, out float fogScale, out bool enable);
        Assert.IsTrue(enable);
        Assert.AreEqual(baseEnd * scale, endMeters, 1e-3f);
        Assert.AreEqual(baseScale / scale, fogScale, 1e-5f);
    }

    [Test]
    public void Scaled_giran_fog_end_covers_max_terrain_draw_preset()
    {
        InterludeWorldViewDistance.Derived maxDerived =
            InterludeWorldViewDistance.FromPresetIndices(5, 5);
        L2ZoneRenderTable table = LoadZoneTable();
        var errors = new System.Collections.Generic.List<string>();
        Assert.IsTrue(table.TryDistanceFog("22_22", out L2ZoneRenderTable.DistanceFog fog, errors));
        InterludeWorldViewDistance.ScaleZoneFogGlobals(
            fog, Uu, maxDerived.FogDistanceScale, out float endMeters, out _, out bool enable);
        Assert.IsTrue(enable);
        Assert.GreaterOrEqual(endMeters, maxDerived.TerrainDrawMeters,
            "fog must not fully grey-out terrain inside the Max terrain range");
    }

    [Test]
    public void Bare_world_texture_material_keeps_albedo_inside_draw_range_policy()
    {
        Assert.IsTrue(File.Exists(OrcStone5Mat), OrcStone5Mat + " missing");
        Material material = AssetDatabase.LoadAssetAtPath<Material>(OrcStone5Mat);
        Assert.IsNotNull(material);
        Assert.AreEqual("L2/World/StaticMeshModulate2X", material.shader.name);
        Texture baseMap = material.GetTexture("_BaseMap");
        Assert.IsNotNull(baseMap, "grey fallback: committed bare-texture mat has null _BaseMap");
        Assert.IsFalse(string.IsNullOrEmpty(baseMap.name));
    }

    [Test]
    public void Registry_publish_round_trips_derived_tile_preload()
    {
        InterludeWorldViewDistance.Derived derived = InterludeWorldViewDistance.FromPresetIndices(3, 2);
        VisibilityTerrainRegistry.Publish(derived);
        Assert.AreEqual(derived.TerrainDrawMeters, VisibilityTerrainRegistry.TerrainDecoDrawMeters, 1e-3f);
        Assert.AreEqual(derived.TilePreloadDistanceUu, VisibilityTerrainRegistry.TilePreloadDistanceUu, 1e-3f);
        Assert.AreEqual(derived.FogDistanceScale, VisibilityTerrainRegistry.FogDistanceScale, 1e-3f);
    }

    static L2ZoneRenderTable LoadZoneTable()
    {
        string runtime = File.ReadAllText(
            Path.Combine(Application.streamingAssetsPath, L2ZoneRender.RelativePath));
        var errors = new System.Collections.Generic.List<string>();
        L2ZoneRenderTable table = L2ZoneRenderTable.Parse(runtime, errors);
        Assert.AreEqual(0, errors.Count);
        return table;
    }
}