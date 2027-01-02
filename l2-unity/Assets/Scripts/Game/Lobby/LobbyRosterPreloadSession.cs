using System;
using System.Collections;
using System.Threading;
using UnityEngine;

/// <summary>
/// Shared lobby roster asset preload lifecycle: login-screen warmup hands off to char-select roster build
/// without cancelling in-flight loads.
/// </summary>
public static class LobbyRosterPreloadSession
{
    static readonly VersionedWorkSession s_session = new VersionedWorkSession();
    static LobbyRosterWorkHost.Handle s_handle;
    static bool s_preloadCoroutineActive;
    static bool s_loginWarmupClaimed;
    static int s_activePreloadGeneration;

    public static int Generation => s_session.Version;

    public static bool IsLoginWarmupRunning => s_loginWarmupClaimed && s_preloadCoroutineActive;

    public static bool IsPreloadCoroutineActive => s_preloadCoroutineActive;

    public static CancellationToken PreloadCancellation => s_session.Token;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnSubsystemRegistration()
    {
        s_preloadCoroutineActive = false;
        s_loginWarmupClaimed = false;
        s_activePreloadGeneration = 0;
        s_handle = default;
        s_session.Cancel();
    }

    public static void Cancel()
    {
        if (s_handle.IsValid)
            LobbyRosterWorkHost.Stop(s_handle);
        s_session.Cancel();
        s_preloadCoroutineActive = false;
        s_loginWarmupClaimed = false;
        s_activePreloadGeneration = 0;
        s_handle = default;
    }

    /// <summary>
    /// Transfers ownership of an in-flight login warmup to the upcoming roster build without aborting preload IO.
    /// </summary>
    public static void YieldToRosterBuild()
    {
        s_loginWarmupClaimed = false;
    }

    public static void TryStartLoginWarmup(MonoBehaviour coroutineHost)
    {
        if (coroutineHost == null)
            return;
        if (!LoginPresentationGate.IsAccountLobbyReady)
            return;
        if (s_loginWarmupClaimed || s_preloadCoroutineActive)
            return;

        ModelTable models = TablePacketServices.Models;
        if (models == null)
        {
            Debug.LogError(
                "[LobbyRosterPreload] login warmup skipped — ModelTable binding is missing.");
            return;
        }

        LobbyRosterWorkHost.EnsureHost(coroutineHost);
        int generation = s_session.BeginNext();
        s_preloadCoroutineActive = true;
        s_loginWarmupClaimed = true;
        s_activePreloadGeneration = generation;

        if (!LobbyRosterWorkHost.TryStartOnBoundHost(RunLoginWarmupCoroutine(generation), out LobbyRosterWorkHost.Handle started)
            || !s_preloadCoroutineActive)
        {
            s_preloadCoroutineActive = false;
            s_loginWarmupClaimed = false;
            s_activePreloadGeneration = 0;
            s_handle = default;
            return;
        }

        s_handle = started;
    }

    /// <summary>
    /// Waits for any login warmup preload started on this session, then preloads roster-specific assets.
    /// </summary>
    public static IEnumerator PreloadForRosterBuildAsync(
        ModelTable models,
        LobbyRosterAssetPlan rosterPlan,
        CancellationToken rosterCancelToken,
        Func<bool> rosterBuildStillCurrent)
    {
        if (models == null)
        {
            Debug.LogError(
                "[LobbyRosterPreload] roster preload skipped — ModelTable binding is missing.");
            yield break;
        }

        if (rosterPlan == null)
        {
            Debug.LogError("[LobbyRosterPreload] roster preload skipped — asset plan is null.");
            yield break;
        }

        while (s_preloadCoroutineActive)
        {
            if (ShouldAbortRosterPreload(rosterCancelToken, rosterBuildStillCurrent))
                yield break;
            yield return null;
        }

        if (ShouldAbortRosterPreload(rosterCancelToken, rosterBuildStillCurrent))
            yield break;

        yield return PreloadPlanAsync(
            models,
            rosterPlan,
            () => !ShouldAbortRosterPreload(rosterCancelToken, rosterBuildStillCurrent));
    }

    static bool ShouldAbortRosterPreload(CancellationToken rosterCancelToken, Func<bool> rosterBuildStillCurrent) =>
        rosterCancelToken.IsCancellationRequested
        || s_session.Token.IsCancellationRequested
        || (rosterBuildStillCurrent != null && !rosterBuildStillCurrent());

    static IEnumerator RunLoginWarmupCoroutine(int generation)
    {
        try
        {
            if (!s_session.IsCurrent(generation))
                yield break;

            ModelTable models = TablePacketServices.Models;
            if (models == null)
            {
                Debug.LogError(
                    "[LobbyRosterPreload] login warmup aborted — ModelTable binding disappeared.");
                yield break;
            }

            LobbyRosterAssetPlan plan = LobbyRosterEquipmentCollector.BuildLoginScreenWarmupPlan();
            yield return PreloadPlanAsync(
                models,
                plan,
                () => s_session.IsCurrent(generation));
        }
        finally
        {
            if (s_session.IsCurrent(generation))
            {
                s_preloadCoroutineActive = false;
                s_loginWarmupClaimed = false;
                s_handle = default;
            }
        }
    }

    static IEnumerator PreloadPlanAsync(
        ModelTable models,
        LobbyRosterAssetPlan plan,
        Func<bool> stillCurrent)
    {
        yield return models.PreloadLobbyRosterAssetsAsync(
            plan,
            s_session.Token,
            stillCurrent);
    }
}