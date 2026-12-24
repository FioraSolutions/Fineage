using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Preloads shared character-select pawn assets on the login screen while account lobby tables are ready.
/// </summary>
public static class LobbyRosterLoginWarmup
{
    static readonly VersionedWorkSession s_session = new VersionedWorkSession();
    static Coroutine s_running;

    public static int Generation => s_session.Version;

    public static bool IsRunning => s_running != null;

    public static void BindCoroutineHost(MonoBehaviour host) => LobbyRosterWorkHost.Bind(host);

    public static void Cancel()
    {
        s_session.Cancel();
        s_running = null;
    }

    /// <summary>Begins (or continues) login-time preload; no-op when tables are not ready.</summary>
    public static void TryStartOnAccountLobbyReady(MonoBehaviour coroutineHost)
    {
        if (coroutineHost == null)
            return;
        if (!LoginPresentationGate.IsAccountLobbyReady)
            return;
        if (s_running != null)
            return;

        LobbyRosterWorkHost.Bind(coroutineHost);
        int generation = s_session.BeginNext();
        s_running = coroutineHost.StartCoroutine(RunWarmupCoroutine(generation));
    }

    /// <summary>Stops login preload so the first roster build owns IO and the main thread.</summary>
    public static void YieldToRosterBuild()
    {
        if (s_running == null)
            return;
        Cancel();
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
                s_running = null;
        }
    }
}