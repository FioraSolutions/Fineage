using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Single owner for login / character-select / world lighting globals and
/// <see cref="RenderSettings"/> during front-end and world-entry handoff.
/// </summary>
public static class ClientPresentationLighting
{
    public enum Phase
    {
        None,
        Login,
        Castle,
        World,
    }

    public static Phase ActivePhase { get; private set; }

    public static bool IsWorldPhaseActive => ActivePhase == Phase.World;

#if UNITY_EDITOR
    public static AmbientMode LastCastleAmbientModeForTests { get; private set; }
    public static float LastLoginFogEnableForTests { get; private set; }
    public static float LastLoginEnvWorldHoursForTests { get; private set; }
#endif

    public static void Apply(Phase phase, Camera contextCamera = null)
    {
        switch (phase)
        {
            case Phase.Login:
                ApplyLogin(contextCamera);
                break;
            case Phase.Castle:
                ApplyCastle();
                break;
            case Phase.World:
                EnterWorld();
                break;
            case Phase.None:
                LeaveLoginAndCastle();
                break;
        }
    }

    public static void ApplyLogin(Camera loginCamera)
    {
        SuspendWorldLightingDrivers();
        LobbyAccountRenderSettings.Release();
        L2EnvWorldLut.ClearDistanceFogOverride();

        if (!L2LoginVista.TryLoadVista(out L2LoginVistaFile vista))
            return;

        L2LoginVista.ApplyLoginRenderSettings(vista);
        if (loginCamera != null)
            L2LoginVista.ApplyCameraPresentation(loginCamera);

        PushLoginForestShaderGlobals();
        L2ActorPointLights.PushEmptyGlobals();
        L2LoginVista.PushLoginDistanceFog(vista);

#if UNITY_EDITOR
        LastLoginFogEnableForTests = Shader.GetGlobalFloat("_L2FogEnable");
        LastLoginEnvWorldHoursForTests = LoadLoginForestLightingProfile().envWorldHours;
#endif

        L2LoginVista.SetLobbyDirectionalSunEnabled(true);
        ActivePhase = Phase.Login;
    }

    public static void ApplyCastle()
    {
        SuspendWorldLightingDrivers();
        LobbyAccountRenderSettings.Release();
        L2EnvWorldLut.ClearDistanceFogOverride();
        L2LoginVista.SetLobbyDirectionalSunEnabled(false);

        LobbyAccountEnvironmentProfile profile = LobbyAccountRenderSettings.LoadProfile();
        if (profile == null)
            return;

        ApplyCastleRenderSettings(profile);
        PushCastleShaderGlobals(profile);

#if UNITY_EDITOR
        LastCastleAmbientModeForTests = RenderSettings.ambientMode;
#endif

        ActivePhase = Phase.Castle;
    }

    public static void LeaveLoginAndCastle()
    {
        LobbyAccountRenderSettings.Release();
        L2EnvWorldLut.ClearDistanceFogOverride();
        L2LoginVista.SetLobbyDirectionalSunEnabled(false);
        if (ActivePhase is Phase.Login or Phase.Castle)
            ActivePhase = Phase.None;
    }

    public static void EnterWorld()
    {
        LeaveLoginAndCastle();
        ActivePhase = Phase.World;
        L2EnvWorldLut.ClearDistanceFogOverride();

        DayNightCycle[] cycles = Object.FindObjectsByType<DayNightCycle>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < cycles.Length; i++)
        {
            DayNightCycle cycle = cycles[i];
            if (cycle == null)
                continue;
            cycle.enabled = true;
            cycle.InvalidateLightingCache();
            cycle.ApplyLightingImmediate();
        }
    }

    public static void SuspendWorldLightingDrivers()
    {
        if (ActivePhase == Phase.World)
            ActivePhase = Phase.None;

        DayNightCycle[] cycles = Object.FindObjectsByType<DayNightCycle>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < cycles.Length; i++)
        {
            if (cycles[i] != null)
                cycles[i].enabled = false;
        }
    }

    static void PushLoginForestShaderGlobals()
    {
        LoginForestLightingProfile forest = LoadLoginForestLightingProfile();
        float hours = forest.envWorldHours;
        L2DayNightLut.EnsureLoaded();
        L2EnvWorldLut.EnsureLoaded();
        L2ActorLightLut.EnsureLoaded();
        if (!L2DayNightLut.IsReady)
        {
            Debug.LogError(
                "[ClientPresentationLighting] L2DayNightLut is not ready; login forest env/actor globals were not pushed.");
            return;
        }

        L2DayNightLut.Sample day = L2DayNightLut.SampleAt(hours);
        L2EnvWorldLut.PushGlobals(hours, day.actorAmbient, day.sun);
        L2ActorLightLut.PushGlobals(hours);
    }

    static void PushCastleShaderGlobals(LobbyAccountEnvironmentProfile profile)
    {
        L2EnvWorldLut.EnsureLoaded();
        L2ActorLightLut.EnsureLoaded();
        L2DayNightLut.EnsureLoaded();
        L2DayNightLut.Sample day = L2DayNightLut.SampleAt(profile.actorWorldHours);
        L2EnvWorldLut.PushGlobals(profile.actorWorldHours, day.actorAmbient, day.sun);
        L2ActorLightLut.PushGlobals(profile.actorWorldHours);
        L2ActorPointLights.Push();
    }

    static void ApplyCastleRenderSettings(LobbyAccountEnvironmentProfile profile)
    {
        RenderSettings.fog = profile.fogEnabled;
        RenderSettings.fogColor = profile.fogColor;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = profile.fogStartDistance;
        RenderSettings.fogEndDistance = profile.fogEndDistance;

        RenderSettings.skybox = null;
        RenderSettings.reflectionIntensity = profile.reflectionIntensity;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientIntensity = profile.ambientIntensity;
        RenderSettings.ambientLight = profile.ambientSky;
        RenderSettings.ambientSkyColor = profile.ambientSky;
        RenderSettings.ambientEquatorColor = profile.ambientEquator;
        RenderSettings.ambientGroundColor = profile.ambientGround;
    }

    static LoginForestLightingProfile LoadLoginForestLightingProfile()
    {
        var profile = Resources.Load<LoginForestLightingProfile>(LoginForestLightingProfile.DefaultResourcePath);
        if (profile == null)
        {
            Debug.LogError(
                "[ClientPresentationLighting] missing Resources/"
                + LoginForestLightingProfile.DefaultResourcePath);
        }

        return profile != null ? profile : ScriptableObject.CreateInstance<LoginForestLightingProfile>();
    }

    /// <summary>Only mutate <see cref="RenderSettings"/> on the intended active scene.</summary>
    public static void EnsureRenderSettingsScene(Scene expected)
    {
        if (!expected.IsValid() || !expected.isLoaded)
            return;
        Scene active = SceneManager.GetActiveScene();
        if (active != expected)
        {
            Debug.LogError(
                "[ClientPresentationLighting] active scene is "
                + active.name
                + " but lighting was meant for "
                + expected.name);
        }
    }
}