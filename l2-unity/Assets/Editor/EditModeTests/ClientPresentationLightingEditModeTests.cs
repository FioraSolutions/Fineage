using AtmosphericHeightFog;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Login / castle / world lighting handoff via <see cref="ClientPresentationLighting"/>.</summary>
public sealed class ClientPresentationLightingEditModeTests
{
    [TearDown]
    public void TearDown()
    {
        ClientPresentationLightingEditModeTestState.ResetActivePhase();
        L2LoginVista.RestoreSuppressedHeightFog();
        L2EnvWorldLut.ClearDistanceFogOverride();
        L2ActorPointLights.PushEmptyGlobals();
        LobbyAccountRenderSettings.Release();
        ClientPresentationLighting.Apply(ClientPresentationLighting.Phase.None);
        ClientPresentationLightingEditModeTestState.ReleaseLobbyTerrainSheetForVistaProbe();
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
        Assert.That(
            Mathf.Abs(loginFogEnd - Shader.GetGlobalFloat("_L2FogEnd")),
            Is.GreaterThan(0.05f));
        Assert.AreEqual(AmbientMode.Flat, RenderSettings.ambientMode);
        Assert.IsNull(RenderSettings.skybox);
        Assert.IsTrue(LobbyAccountRenderSettings.IsApplied);

        ClientPresentationLighting.Apply(ClientPresentationLighting.Phase.Login);
        Assert.Greater(Shader.GetGlobalFloat("_L2FogEnable"), 0.5f);
    }

    [Test]
    public void Login_vista_suppresses_height_fog_EnterWorld_restores_intensity()
    {
        const float originalIntensity = 0.42f;
        var fogGo = new GameObject("HeightFog_EditModeHarness");
        HeightFogGlobal heightFog = fogGo.AddComponent<HeightFogGlobal>();
        heightFog.fogIntensity = originalIntensity;
        RenderingPacketServices.Bind(heightFog: heightFog);

        var loginGo = new GameObject("Login");
        Camera loginCam = loginGo.AddComponent<Camera>();
        try
        {
            ClientPresentationLightingEditModeTestState.EnsureLobbyTerrainSheetForVistaProbe();
            ClientPresentationLighting.Apply(ClientPresentationLighting.Phase.Login, loginCam);
            Assert.AreEqual(0f, heightFog.fogIntensity, 1e-5f);

            ClientPresentationLighting.EnterWorld();
            Assert.AreEqual(originalIntensity, heightFog.fogIntensity, 1e-5f);
        }
        finally
        {
            Object.DestroyImmediate(loginGo);
            Object.DestroyImmediate(fogGo);
        }
    }

    [Test]
    public void Login_then_Castle_then_World_clears_login_fog_override()
    {
        Assert.IsTrue(L2LoginVista.TryLoadVista(out L2LoginVistaFile vista));
        float loginFogEnd = L2LoginVistaPose.FogEndMeters(vista);

        ClientPresentationLighting.Apply(ClientPresentationLighting.Phase.Login);
        ClientPresentationLighting.Apply(ClientPresentationLighting.Phase.Castle);
        Assert.That(
            Mathf.Abs(loginFogEnd - Shader.GetGlobalFloat("_L2FogEnd")),
            Is.GreaterThan(0.05f));

        ClientPresentationLighting.EnterWorld();
        Assert.AreEqual(ClientPresentationLighting.Phase.World, ClientPresentationLighting.ActivePhase);
        Assert.IsTrue(ClientPresentationLighting.IsWorldPhaseActive);
        Assert.IsTrue(ClientPresentationLighting.SuppressFrontEndLightingCleanup);
    }

    [Test]
    public void World_then_Login_restores_login_phase_and_fog()
    {
        ClientPresentationLighting.EnterWorld();
        ClientPresentationLighting.Apply(ClientPresentationLighting.Phase.Login);
        Assert.AreEqual(ClientPresentationLighting.Phase.Login, ClientPresentationLighting.ActivePhase);
        Assert.Greater(Shader.GetGlobalFloat("_L2FogEnable"), 0.5f);
    }

    [Test]
    public void World_phase_skips_L2LoginVista_restore_stomp()
    {
        ClientPresentationLighting.Apply(ClientPresentationLighting.Phase.Login);
        ClientPresentationLighting.EnterWorld();
        RenderSettings.ambientMode = AmbientMode.Trilight;
        L2LoginVista.Restore();
        Assert.AreEqual(AmbientMode.Trilight, RenderSettings.ambientMode);
    }

    [Test]
    public void Failed_world_entry_return_reapplies_castle_phase()
    {
        ClientPresentationLighting.EnterWorld();
        ClientPresentationLighting.ReturnToCastleAfterFailedWorldEntry();
        Assert.AreEqual(ClientPresentationLighting.Phase.Castle, ClientPresentationLighting.ActivePhase);
        Assert.IsTrue(LobbyAccountRenderSettings.IsApplied);
        Assert.IsNull(RenderSettings.skybox);
    }

    [Test]
    public void LoginLobbyPresentation_round_trip_restores_login_render_settings()
    {
        var loginGo = new GameObject("Login");
        var loginCam = loginGo.AddComponent<Camera>();

        ClientPresentationLightingEditModeTestState.EnsureLobbyTerrainSheetForVistaProbe();
        LoginLobbyPresentation.EnterForestLogin(loginCam);
        Assert.IsTrue(ClientPresentationLightingEditModeTestState.IsLobbyOutdoorSunEnabled());

        CaptureRenderSettings firstLogin = Capture();

        LoginLobbyPresentation.EnterAccountLobby(loginCam);
        Assert.IsFalse(ClientPresentationLightingEditModeTestState.IsLobbyOutdoorSunEnabled());
        Assert.IsTrue(LobbyAccountRenderSettings.IsApplied);

        LoginLobbyPresentation.EnterForestLogin(loginCam);
        CaptureRenderSettings secondLogin = Capture();
        Assert.IsTrue(ClientPresentationLightingEditModeTestState.IsLobbyOutdoorSunEnabled());

        Assert.AreEqual(firstLogin.fog, secondLogin.fog);
        Assert.AreEqual(firstLogin.ambientMode, secondLogin.ambientMode);
        Assert.AreEqual(firstLogin.skybox, secondLogin.skybox);
        Assert.That(
            Mathf.Abs(firstLogin.ambientIntensity - secondLogin.ambientIntensity),
            Is.LessThan(0.001f));

        Object.DestroyImmediate(loginGo);
    }

    [Test]
    public void MapTileLoadPolicy_does_not_skip_first_world_push_when_cache_invalid()
    {
        Assert.IsFalse(MapTileLoadPolicy.LightingIsCurrent(false, 12f, 12f, "17_25", "17_25"));
        Assert.IsFalse(MapTileLoadPolicy.LightingIsCurrent(true, 12f, 12f, "19_21", "17_25"));
    }

    static float MaxRgb(Color c) => Mathf.Max(Mathf.Max(c.r, c.g), c.b);

    struct CaptureRenderSettings
    {
        public bool fog;
        public AmbientMode ambientMode;
        public float ambientIntensity;
        public Material skybox;
    }

    static CaptureRenderSettings Capture() => new CaptureRenderSettings
    {
        fog = RenderSettings.fog,
        ambientMode = RenderSettings.ambientMode,
        ambientIntensity = RenderSettings.ambientIntensity,
        skybox = RenderSettings.skybox,
    };
}