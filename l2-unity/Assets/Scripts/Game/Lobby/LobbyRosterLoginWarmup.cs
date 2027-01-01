using System.Collections;
using UnityEngine;

/// <summary>
/// Preloads shared character-select pawn assets on the login screen while account lobby tables are ready.
/// </summary>
public static class LobbyRosterLoginWarmup
{
    static readonly VersionedWorkSession s_session = new VersionedWorkSession();
    static bool s_runningActive;
    static LobbyRosterWorkHost.Handle s_handle;

    public static int Generation => s_session.Version;

    public static bool IsRunning => s_runningActive;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnSubsystemRegistration()
    {
        s_runningActive = false;
        s_handle = default;
        s_session.Cancel();
    }

    /// <summary>Begins (or continues) login-time preload; no-op when tables are not ready.</summary>
    public static void TryStartOnAccountLobbyReady(MonoBehaviour coroutineHost)
    {
        if (coroutineHost == null)
            return;
        if (!LoginPresentationGate.IsAccountLobbyReady)
            return;
        if (s_runningActive)
            return;

        LobbyRosterWorkHost.EnsureHost(coroutineHost);
        int generation = s_session.BeginNext();
        s_runningActive = true;
        if (!LobbyRosterWorkHost.TryStartOnBoundHost(RunWarmupCoroutine(generation), out LobbyRosterWorkHost.Handle started)
            || !s_runningActive)
        {
            s_runningActive = false;
            s_handle = default;
            return;
        }

        if (s_runningActive)
            s_handle = started;
        else
            s_handle = default;
    }

    /// <summary>Stops login preload so the first roster build owns IO and the main thread.</summary>
    public static void YieldToRosterBuild() => Cancel();

    public static void Cancel()
    {
        if (s_handle.IsValid)
            LobbyRosterWorkHost.Stop(s_handle);
        s_session.Cancel();
        s_runningActive = false;
        s_handle = default;
    }

    static IEnumerator RunWarmupCoroutine(int generation)
    {
        try
        {
            ModelTable models = TablePacketServices.Models;
            if (models == null)
                yield break;

            LobbyRosterAssetPlan plan = LobbyRosterEquipmentCollector.BuildLoginScreenWarmupPlan();
            yield return models.PreloadLobbyRosterAssetsAsync(
                plan,
                s_session.Token,
                () => s_session.IsCurrent(generation));
        }
        finally
        {
            if (s_session.IsCurrent(generation))
            {
                s_runningActive = false;
                s_handle = default;
            }
        }
    }
}