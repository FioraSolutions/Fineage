using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// TerrainInfo deco grass wind: <see cref="L2DecoGrassWindStep"/> + <c>env-wind.ini</c> [WIND] Speed/Accel.
/// </summary>
public sealed class L2DecoGrassWindEditModeTests
{
    const string DarkelfGrassMaterialResource =
        "Data/Textures/field_deco_T/Materials/Darkelf_grass002";

    const string RetailEnvIni = @"[WIND]
DefaultWind=true
Direction=(X=0,Y=1)
Speed=48
Accel=4";

    [Test]
    public void Env_ini_parses_direction_speed_accel_and_default_wind()
    {
        Assert.IsTrue(L2DecoGrassWindEnv.TryParse(RetailEnvIni, "test.ini", out L2DecoGrassWindEnv.Snapshot env));
        Assert.AreEqual(48f, env.Speed, 1e-3f);
        Assert.AreEqual(4f, env.Accel, 1e-3f);
        Assert.IsTrue(env.DefaultWind);
        Assert.AreEqual(new Vector2(0f, 1f), env.Direction);
    }

    [Test]
    public void Missing_speed_in_wind_section_fails_parse()
    {
        const string bad = @"[WIND]
Direction=(X=0,Y=1)
Accel=4
DefaultWind=true";
        Assert.IsFalse(L2DecoGrassWindEnv.TryParse(bad, "bad.ini", out _));
    }

    [Test]
    public void Global_wind_at_rest_matches_retail_speed_when_default_wind()
    {
        var global = L2DecoGrassWindStep.CreateGlobalAtRest(48f, defaultWind: true);
        Assert.AreEqual(48f, global.CurrentSpeed, 1e-3f);
        Assert.AreEqual(1f, L2DecoGrassWindStep.MovementScale(global.CurrentSpeed, 48f), 1e-5f);
    }

    [Test]
    public void Global_wind_ramps_with_env_accel_from_calm_start()
    {
        var global = L2DecoGrassWindStep.CreateGlobalAtRest(48f, defaultWind: false);
        L2DecoGrassWindStep.StepGlobal(ref global, 48f, 4f, 1f);
        Assert.AreEqual(4f, global.CurrentSpeed, 1e-3f);
        L2DecoGrassWindStep.StepGlobal(ref global, 48f, 4f, 11f);
        Assert.AreEqual(48f, global.CurrentSpeed, 1e-3f);
    }

    [Test]
    public void Deco_info_spawn_sets_orig_rotation_and_vertex_pos()
    {
        var deco = L2DecoGrassWindStep.CreateDecoInfo(90f, 3, 7, 1, 4f);
        Assert.AreEqual((int)(90f * L2DecoGrassWindStep.RotatorUnitsPerDegree), deco.OrigYawRotator);
        Assert.AreNotEqual(0, deco.VertexPos);
        Assert.AreEqual(4f, deco.Accel, 1e-3f);
        Assert.AreEqual(0f, deco.Speed, 1e-3f);
    }

    [Test]
    public void At_retail_gust_speed_material_movement_is_full_bake_not_authored_window()
    {
        var mat = Resources.Load<Material>(DarkelfGrassMaterialResource);
        Assert.IsNotNull(mat);
        Assert.IsTrue(L2DecoGrassWindEnv.TryParse(RetailEnvIni, "test.ini", out L2DecoGrassWindEnv.Snapshot env));

        var global = L2DecoGrassWindStep.CreateGlobalAtRest(48f, true);
        var block = new MaterialPropertyBlock();
        L2DecoGrassWindGlobals.ApplyTo(mat, block, global, env);

        Vector4 baked = mat.GetVector(L2DecoGrassWindGlobals.GrassMovementProperty);
        float mag = new Vector2(baked.x, baked.y).magnitude;
        Vector4 applied = block.GetVector(L2DecoGrassWindGlobals.GrassMovementProperty);
        Assert.AreEqual(0f, applied.x, 1e-3f);
        Assert.AreEqual(mag, applied.y, 1e-3f, "env Direction (0,1) maps retail movement magnitude onto Y");
    }

    [Test]
    public void Committed_streaming_env_wind_matches_retail_constants()
    {
        string path = Path.Combine(Application.streamingAssetsPath, L2StaticMeshSwayData.WindRelative);
        Assert.IsTrue(File.Exists(path), path);
        string text = File.ReadAllText(path);
        Assert.IsTrue(L2DecoGrassWindEnv.TryParse(text, path, out L2DecoGrassWindEnv.Snapshot env));
        Assert.AreEqual(L2DecoGrassWindStep.RetailEnvWindSpeed, env.Speed, 1e-3f);
        Assert.AreEqual(L2DecoGrassWindStep.RetailEnvWindAccel, env.Accel, 1e-3f);
    }

    [Test]
    public void L2WorldWind_ticks_shared_deco_grass_system()
    {
        string path = Path.Combine(Application.dataPath, "Scripts/Fineage.Game/Rendering/L2WorldWind.cs");
        string source = File.ReadAllText(path);
        StringAssert.Contains("L2DecoGrassWindSystem.Tick", source);
        StringAssert.Contains("L2DecoGrassWindGlobals.PushShaderGlobals", source);
    }
}