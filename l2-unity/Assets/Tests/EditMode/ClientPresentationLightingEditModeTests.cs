using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Login / castle / world lighting handoff via <see cref="ClientPresentationLighting"/>.</summary>
public sealed class ClientPresentationLightingEditModeTests
{
    [TearDown]
    public void TearDown()
    {
        L2EnvWorldLut.ClearDistanceFogOverride();
        L2ActorPointLights.PushEmptyGlobals();
        LobbyAccountRenderSettings.Release();
        ClientPresentationLighting.Apply(ClientPresentationLighting.Phase.None);
    }

    [Test]
    public void ColdStart_Login_pushes_non_zero_env_actor_globals_and_login_fog()
    {
        ClientPresentationLighting.Apply(ClientPresentationLighting.Phase.Login);

        Assert.AreEqual(ClientPresentationLighting.Phase.Login, ClientPresentationLighting.ActivePhase);
        Assert.Greater(Shader.GetGlobalFloat("_L2FogEnable"), 0.5f);
        Assert.Greater(MaxRgb(Shader.GetGlobalColor("_L2TerrainAmbient")), 0.01f);
        Assert.Greater(MaxRgb(Shader.GetGlobalColor("_L2ActorAmbientHalf")), 0.01f);

        Vector4[] pointPos = Shader.GetGlobalVectorArray("_L2ActorPointPos");
        Assert.IsNotNull(pointPos);
        Assert.AreEqual(0f, pointPos[0].x + pointPos[0].y + pointPos[0].z, 1e-4f);
    }

    [Test]
    public void Login_then_Castle_then_Login_clears_login_fog_and_uses_flat_ambient_in_castle()
    {
        Assert.IsTrue(L2LoginVista.TryLoadVista(out L2LoginVistaFile vista));
        float loginFogEnd = L2LoginVistaPose.FogEndMeters(vista);

        ClientPresentationLighting.Apply(ClientPresentationLighting.Phase.Login);
        Assert.Greater(Shader.GetGlobalFloat("_L2FogEnable"), 0.5f);
        Assert.AreEqual(loginFogEnd, Shader.GetGlobalFloat("_L2FogEnd"), 0.05f);

        ClientPresentationLighting.Apply(ClientPresentationLighting.Phase.Castle);
        Assert.AreEqual(ClientPresentationLighting.Phase.Castle, ClientPresentationLighting.ActivePhase);
        Assert.AreNotEqual(loginFogEnd, Shader.GetGlobalFloat("_L2FogEnd"), 0.05f);
        Assert.AreEqual(AmbientMode.Flat, RenderSettings.ambientMode);
        Assert.AreEqual(AmbientMode.Flat, ClientPresentationLighting.LastCastleAmbientModeForTests);
        Assert.IsNull(RenderSettings.skybox);

        ClientPresentationLighting.Apply(ClientPresentationLighting.Phase.Login);
        Assert.Greater(Shader.GetGlobalFloat("_L2FogEnable"), 0.5f);
    }

    [Test]
    public void Login_then_Castle_then_World_clears_login_fog_override()
    {
        Assert.IsTrue(L2LoginVista.TryLoadVista(out L2LoginVistaFile vista));
        float loginFogEnd = L2LoginVistaPose.FogEndMeters(vista);

        ClientPresentationLighting.Apply(ClientPresentationLighting.Phase.Login);
        ClientPresentationLighting.Apply(ClientPresentationLighting.Phase.Castle);
        Assert.AreNotEqual(loginFogEnd, Shader.GetGlobalFloat("_L2FogEnd"), 0.05f);

        ClientPresentationLighting.EnterWorld();
        Assert.AreEqual(ClientPresentationLighting.Phase.World, ClientPresentationLighting.ActivePhase);
        Assert.IsTrue(ClientPresentationLighting.IsWorldPhaseActive);
    }

    [Test]
    public void World_logout_suspend_then_Login_restores_login_fog()
    {
        ClientPresentationLighting.EnterWorld();
        ClientPresentationLighting.SuspendWorldLightingDrivers();
        ClientPresentationLighting.Apply(ClientPresentationLighting.Phase.Login);
        Assert.AreEqual(ClientPresentationLighting.Phase.Login, ClientPresentationLighting.ActivePhase);
        Assert.Greater(Shader.GetGlobalFloat("_L2FogEnable"), 0.5f);
    }

    [Test]
    public void MapTileLoadPolicy_does_not_skip_first_world_push_when_cache_invalid()
    {
        Assert.IsFalse(MapTileLoadPolicy.LightingIsCurrent(false, 12f, 12f, "17_25", "17_25"));
        Assert.IsFalse(MapTileLoadPolicy.LightingIsCurrent(true, 12f, 12f, "19_21", "17_25"));
    }

    static float MaxRgb(Color c) => Mathf.Max(Mathf.Max(c.r, c.g), c.b);
}