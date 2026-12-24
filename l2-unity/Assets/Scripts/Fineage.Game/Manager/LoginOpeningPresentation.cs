using System.Collections;
using UnityEngine;

/// <summary>
/// Sequences splash one-shot audio vs looping forest/login intro (#2762 / PR #2771).
/// Heavy deferred work waits until this reports the opening beat is finished.
/// </summary>
public static class LoginOpeningPresentation
{
    public const float SafetyCompleteTimeoutSeconds = 15f;

    enum SplashPhase
    {
        None = 0,
        Scheduled = 1,
        Playing = 2,
        Finished = 3,
    }

    static SplashPhase _splash;
    static int _openingComplete;

    public static bool IsOpeningPresentationComplete => _openingComplete != 0;

    public static bool IsSplashBlockingForestMusic =>
        _splash == SplashPhase.Scheduled || _splash == SplashPhase.Playing;

    public static void Reset()
    {
        _splash = SplashPhase.None;
        _openingComplete = 0;
    }

    public static void NotifySplashScheduled()
    {
        _splash = SplashPhase.Scheduled;
        _openingComplete = 0;
    }

    public static void NotifySplashAudioStarted()
    {
        if (_splash == SplashPhase.None)
            _splash = SplashPhase.Playing;
        else if (_splash == SplashPhase.Scheduled)
            _splash = SplashPhase.Playing;
    }

    public static void NotifySplashFinished()
    {
        _splash = SplashPhase.Finished;
        TryMarkOpeningComplete();
    }

    public static void NotifyNoSplashThisSession()
    {
        _splash = SplashPhase.Finished;
        TryMarkOpeningComplete();
    }

    public static void NotifyForestIntroStarted()
    {
        if (_splash == SplashPhase.None)
            _splash = SplashPhase.Finished;
        TryMarkOpeningComplete();
    }

    /// <summary>Unblocks deferred work when startup aborted (e.g. fatal table chunk).</summary>
    public static void ForceComplete()
    {
        _splash = SplashPhase.Finished;
        _openingComplete = 1;
    }

    static void TryMarkOpeningComplete()
    {
        if (_openingComplete != 0)
            return;

        if (_splash != SplashPhase.Finished)
            return;

        _openingComplete = 1;
    }

    public static IEnumerator WaitUntilSplashFinishedForForestMusic()
    {
        while (_splash == SplashPhase.Scheduled || _splash == SplashPhase.Playing)
            yield return null;
    }

    public static IEnumerator WaitUntilOpeningPresentationComplete()
    {
        if (IsOpeningPresentationComplete)
            yield break;

        float deadline = Time.realtimeSinceStartup + SafetyCompleteTimeoutSeconds;
        while (!IsOpeningPresentationComplete)
        {
            if (Time.realtimeSinceStartup >= deadline)
            {
                Debug.LogError(
                    "[LoginOpening] WaitUntilOpeningPresentationComplete timed out after "
                    + SafetyCompleteTimeoutSeconds
                    + "s (splash phase="
                    + _splash
                    + "); forcing complete so deferred login work cannot hang.");
                ForceComplete();
                yield break;
            }

            yield return null;
        }

        yield return null;
        yield return null;
        yield return null;
    }
}