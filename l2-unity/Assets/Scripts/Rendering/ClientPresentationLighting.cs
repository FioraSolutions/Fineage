using UnityEngine;
using UnityEngine.Rendering;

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

    /// <summary>Login and castle own front-end lighting; world driver ticks otherwise.</summary>
    public static bool BlocksWorldLightingDriver =>
        ActivePhase == Phase.Login || ActivePhase == Phase.Castle;

    /// <summary>Skip lobby vista restore/teardown after world scene owns lighting.</summary>
    public static bool SuppressFrontEndLightingCleanup => ActivePhase == Phase.World;

#if UNITY_EDITOR
    public static AmbientMode LastCastleAmbientModeForTests { get; private set; }
    public static float LastLoginFogEnableForTests { get; private set; }
    public static float LastLoginEnvWorldHoursForTests { get; private set; }

    /// <summary>EditMode tests: <see cref="LeaveLoginAndCastle"/> no-ops in <see cref="Phase.World"/>.</summary>
    public static void ResetForTests() => ActivePhase = Phase.None;
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetPhaseOnDomainReload()
    {
        ActivePhase = Phase.None;
    }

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
        ActivePhase = Phase.Login;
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
    }

    public static void ApplyCastle()
    {
        L2EnvWorldLut.ClearDistanceFogOverride();
        L2LoginVista.SetLobbyDirectionalSunEnabled(false);
        LobbyAccountRenderSettings.Apply();

#if UNITY_EDITOR
        LastCastleAmbientModeForTests = RenderSettings.ambientMode;
#endif

        ActivePhase = Phase.Castle;
    }

    public static void LeaveLoginAndCastle()
    {
        if (ActivePhase == Phase.World)
            return;

        LobbyAccountRenderSettings.Release();
        L2EnvWorldLut.ClearDistanceFogOverride();
        L2LoginVista.SetLobbyDirectionalSunEnabled(false);
        if (ActivePhase is Phase.Login or Phase.Castle)
            ActivePhase = Phase.None;
    }

    public static void EnterWorld()
    {
        ActivePhase = Phase.World;

        DayNightCycle[] cycles = UnityEngine.Object.FindObjectsByType<DayNightCycle>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < cycles.Length; i++)
        {
            DayNightCycle cycle = cycles[i];
            if (cycle == null)
                continue;

            try
            {
                cycle.InvalidateLightingCache();
                cycle.ApplyLightingImmediate();
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
            }
        }
    }

    /// <summary>World entry failed after <see cref="EnterWorld"/>; char select still live.</summary>
    public static void ReturnToCastleAfterFailedWorldEntry()
    {
        ActivePhase = Phase.None;
        ApplyCastle();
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
}