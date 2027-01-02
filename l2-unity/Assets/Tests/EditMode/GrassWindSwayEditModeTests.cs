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
    public void Dark_elf_reference_material_movement_scales_with_env_gust_ratio_only()
    {
        var mat = Resources.Load<Material>(DarkelfGrassMaterialResource);
        Assert.IsNotNull(mat, DarkelfGrassMaterialResource);
        Assert.IsTrue(L2Ue2MaterialApply.IsGrassShader(mat.shader), mat.shader.name);

        Vector4 baked = mat.GetVector(L2DecoGrassWindGlobals.GrassMovementProperty);
        Assert.AreEqual(L2DecoGrassWindGlobals.ReferenceMaterialMovementMagnitude, baked.x, 1e-3f);
        Assert.AreEqual(L2DecoGrassWindGlobals.ReferenceMaterialMovementMagnitude, baked.y, 1e-3f);

        float halfScale = 0.5f;
        Vector4 scaled = L2DecoGrassWindGlobals.ScaledMovement(baked, halfScale);
        Assert.AreEqual(0.75f, scaled.x, 1e-4f);
        Assert.AreEqual(0.75f, scaled.y, 1e-4f);
    }

    [Test]
    public void Env_wind_ini_direction_speed_and_accel_match_retail_deco_grass_inputs()
    {
        string path = Path.Combine(Application.streamingAssetsPath, L2StaticMeshSwayData.WindRelative);
        Assert.IsTrue(File.Exists(path), path);
        string text = File.ReadAllText(path);
        Assert.IsTrue(L2DecoGrassWindEnv.TryParse(text, path, out L2DecoGrassWindEnv.Snapshot env));
        Assert.AreEqual(48f, env.Speed, 1e-3f);
        Assert.AreEqual(4f, env.Accel, 1e-3f);
        Assert.AreEqual(new Vector2(0f, 1f), env.Direction);
    }

    [Test]
    public void L2WorldWind_delegates_to_shared_grass_globals_only()
    {
        string path = Path.Combine(Application.dataPath, "Scripts/Fineage.Game/Rendering/L2WorldWind.cs");
        string source = File.ReadAllText(path);
        StringAssert.Contains("L2DecoGrassWindGlobals.PushShaderGlobals", source);
        StringAssert.Contains("L2DecoGrassWindSystem.Tick", source);
        StringAssert.DoesNotContain("grassSwayIntensity", source);
        StringAssert.DoesNotContain("public float speed", source);
        StringAssert.DoesNotContain("MovementWindowScale", source);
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
        Vector4 baked = mat.GetVector(L2DecoGrassWindGlobals.GrassMovementProperty);
        float mag = new Vector2(baked.x, baked.y).magnitude;
        Assert.AreEqual(0f, applied.x, 1e-5f);
        Assert.AreEqual(mag, applied.y, 1e-5f);
    }
}