using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// TerrainInfo deco grass (<see cref="L2Ue2MaterialApply.GrassShaderName"/>) wind timing is driven only by
/// <see cref="L2DecoGrassWindGlobals"/> + <see cref="L2WorldWind"/>, not per-scene knobs or StaticMesh sway.
/// </summary>
public sealed class GrassWindSwayEditModeTests
{
    const string DarkelfGrassMaterialResource =
        "Data/Textures/field_deco_T/Materials/Darkelf_grass002";

    [Test]
    public void Shared_movement_window_matches_pre_2007_l2_world_wind_speed()
    {
        Assert.AreEqual(0.22f, L2DecoGrassWindGlobals.MovementWindowScale, 1e-6f);
    }

    [Test]
    public void Dark_elf_reference_material_movement_scales_to_calm_retail_rate()
    {
        var mat = Resources.Load<Material>(DarkelfGrassMaterialResource);
        Assert.IsNotNull(mat, DarkelfGrassMaterialResource);
        Assert.IsTrue(L2Ue2MaterialApply.IsGrassShader(mat.shader), mat.shader.name);

        Vector4 baked = mat.GetVector(L2DecoGrassWindGlobals.GrassMovementProperty);
        Assert.AreEqual(L2DecoGrassWindGlobals.ReferenceMaterialMovement, baked.x, 1e-3f);
        Assert.AreEqual(L2DecoGrassWindGlobals.ReferenceMaterialMovement, baked.y, 1e-3f);

        Vector4 scaled = L2DecoGrassWindGlobals.ScaledMovement(baked);
        float expected = L2DecoGrassWindGlobals.ReferenceMaterialMovement
            * L2DecoGrassWindGlobals.MovementWindowScale;
        Assert.AreEqual(expected, scaled.x, 1e-4f);
        Assert.AreEqual(expected, scaled.y, 1e-4f);
        Assert.AreEqual(0.33f, scaled.x, 1e-3f, "1.5 * 0.22 calm window");
    }

    [Test]
    public void Env_wind_ini_direction_and_speed_match_retail_deco_grass_inputs()
    {
        string path = Path.Combine(Application.streamingAssetsPath, L2StaticMeshSwayData.WindRelative);
        Assert.IsTrue(File.Exists(path), path);
        Assert.AreEqual(48f, L2DecoGrassWindGlobals.EnvWindSpeed, 1e-3f);
        Assert.AreEqual(new Vector2(0f, 1f), L2DecoGrassWindGlobals.Direction);
    }

    [Test]
    public void L2WorldWind_delegates_to_shared_grass_globals_only()
    {
        string path = Path.Combine(Application.dataPath, "Scripts/Fineage.Game/Rendering/L2WorldWind.cs");
        string source = File.ReadAllText(path);
        StringAssert.Contains("L2DecoGrassWindGlobals.PushShaderGlobals", source);
        StringAssert.DoesNotContain("grassSwayIntensity", source);
        StringAssert.DoesNotContain("public float speed", source);
        StringAssert.DoesNotContain("Shader.SetGlobalFloat", source);
    }

    [Test]
    public void Deco_instanced_renderer_applies_grass_wind_through_material_property_block()
    {
        string path = Path.Combine(Application.dataPath,
            "Scripts/Fineage.Game/Rendering/Map/L2DecoInstancedRenderer.cs");
        string source = File.ReadAllText(path);
        StringAssert.Contains("L2DecoGrassWindGlobals.ApplyTo(material, block)", source);
    }

    [Test]
    public void L2Grass_shader_has_no_tree_crown_sway_path()
    {
        string shaderGraph = Path.Combine(Application.dataPath, "Resources/Data/Shaders/L2Grass.shadergraph");
        string source = File.ReadAllText(shaderGraph);
        StringAssert.DoesNotContain("L2_TreeSwayWorld", source);
        StringAssert.DoesNotContain("_L2WindDirection", source);
        StringAssert.Contains("_WindMovement", source);
    }

    [Test]
    public void StaticMesh_sway_clock_unchanged_for_bushes_not_deco_grass()
    {
        Assert.AreEqual(3f, L2StaticMeshSwayStep.UnitsPerSecond);
        Assert.AreEqual(StaticMeshSwayFWindDeltaSecondsInterpretation.PhaseUnitsPerSecond,
            L2StaticMeshSwayStep.UnitsPerSecond);
    }

    [Test]
    public void Material_property_block_apply_scales_movement_not_unscaled_bake()
    {
        var mat = Resources.Load<Material>(DarkelfGrassMaterialResource);
        var block = new MaterialPropertyBlock();
        L2DecoGrassWindGlobals.ApplyTo(mat, block);
        Vector4 applied = block.GetVector(L2DecoGrassWindGlobals.GrassMovementProperty);
        Vector4 scaled = L2DecoGrassWindGlobals.ScaledMovement(mat.GetVector(L2DecoGrassWindGlobals.GrassMovementProperty));
        Assert.AreEqual(scaled.x, applied.x, 1e-5f);
        Assert.AreEqual(scaled.y, applied.y, 1e-5f);
    }
}