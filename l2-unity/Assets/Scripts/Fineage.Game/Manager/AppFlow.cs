using System.Collections;
using UnityEngine;

/// <summary>
/// Single owner of boot → front-end → world transitions (#2762 deferred Game load).
/// Front-end and world may both be loaded briefly during handoff; they must not both be active.
/// </summary>
public static class AppFlow
{
    public enum Phase
    {
        Boot = 0,
        FrontEndLoading = 1,
        FrontEnd = 2,
        CharSelect = 3,
        CharCreation = 4,
        WorldLoading = 5,
        World = 6,
    }

    public const float FrontEndRevealSafetyTimeoutSeconds = 45f;
    public const float WorldScenePrepareTimeoutSeconds = 120f;
    public const float WorldTileLoadTimeoutSeconds = 120f;

    static Phase _phase = Phase.Boot;
    static int _frontEndSceneReady;
    static int _frontEndVistaFrameReady;
    static int _frontEndLoginUiReady;
    static int _frontEndRevealed;
    static int _frontEndPresentationActive = 1;
    static int _worldPresentationActive;
    static int _worldEntryAttemptId;
    static int _activeWorldEntryAttemptId;

    public static Phase CurrentPhase => _phase;
    public static int CurrentWorldEntryAttemptId => _activeWorldEntryAttemptId;

    public static bool IsFrontEndRevealed => _frontEndRevealed != 0;

    public static bool IsFrontEndEnvironmentReady =>
        _frontEndSceneReady != 0 && _frontEndVistaFrameReady != 0;

    public static bool IsFrontEndPresentationActive => _frontEndPresentationActive != 0;

    public static bool IsWorldPresentationActive => _worldPresentationActive != 0;

    public static bool FrontEndAndWorldActiveTogether =>
        IsFrontEndPresentationActive && IsWorldPresentationActive;

    public static bool IsWorldEntryInProgress => _activeWorldEntryAttemptId != 0;

    public static bool IsGameSceneLoadAllowed =>
        _phase == Phase.WorldLoading && _activeWorldEntryAttemptId != 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnSubsystemRegistration() => Reset();

    public static void Reset()
    {
        _phase = Phase.Boot;
        _frontEndSceneReady = 0;
        _frontEndVistaFrameReady = 0;
        _frontEndLoginUiReady = 0;
        _frontEndRevealed = 0;
        _frontEndPresentationActive = 1;
        _worldPresentationActive = 0;
        _worldEntryAttemptId = 0;
        _activeWorldEntryAttemptId = 0;
    }

    public static void EnterFrontEndLoading()
    {
        _phase = Phase.FrontEndLoading;
        _frontEndSceneReady = 0;
        _frontEndVistaFrameReady = 0;
        _frontEndLoginUiReady = 0;
        _frontEndRevealed = 0;
        _frontEndPresentationActive = 1;
        _worldPresentationActive = 0;
        _activeWorldEntryAttemptId = 0;
    }

    public static void MarkFrontEndSceneReady() => _frontEndSceneReady = 1;

    public static void MarkFrontEndVistaFrameReady() => _frontEndVistaFrameReady = 1;

    public static void MarkFrontEndLoginUiReady() => _frontEndLoginUiReady = 1;

    public static bool TryRevealFrontEnd(bool force = false)
    {
        if (_frontEndRevealed != 0)
            return true;

        if (!force)
        {
            if (_phase != Phase.FrontEndLoading && _phase != Phase.CharSelect && _phase != Phase.CharCreation)
                return false;

            if (_frontEndSceneReady == 0 || _frontEndVistaFrameReady == 0 || _frontEndLoginUiReady == 0)
                return false;

            if (!LoginPresentationGate.IsPresentationAudioAllowed
                && !LoginPresentationGate.HasStartupFailed)
                return false;
        }

        _frontEndRevealed = 1;
        if (_phase == Phase.FrontEndLoading)
            _phase = Phase.FrontEnd;
        return true;
    }

    public static IEnumerator WaitUntilFrontEndRevealed()
    {
        float deadline = Time.realtimeSinceStartup + FrontEndRevealSafetyTimeoutSeconds;
        while (!IsFrontEndRevealed)
        {
            if (LoginPresentationGate.HasStartupFailed)
            {
                TryRevealFrontEnd(force: true);
                yield break;
            }

            if (Time.realtimeSinceStartup >= deadline)
            {
                Debug.LogError(
                    "[AppFlow] WaitUntilFrontEndRevealed timed out after "
                    + FrontEndRevealSafetyTimeoutSeconds
                    + "s (scene="
                    + _frontEndSceneReady
                    + " vista="
                    + _frontEndVistaFrameReady
                    + " loginUi="
                    + _frontEndLoginUiReady
                    + ")");
                TryRevealFrontEnd(force: true);
                yield break;
            }

            yield return null;
        }
    }

    public static void EnsureFrontEndRevealedForAuth()
    {
        MarkFrontEndLoginUiReady();
        MarkFrontEndVistaFrameReady();
        MarkFrontEndSceneReady();
        bool fromFrontEndLoading = _phase == Phase.FrontEndLoading;
        TryRevealFrontEnd(force: true);
        if (fromFrontEndLoading)
            _phase = Phase.CharSelect;
    }

    public static void SyncCharSelectPhase()
    {
        if (_phase == Phase.FrontEnd || _phase == Phase.FrontEndLoading)
            _phase = Phase.CharSelect;
    }

    public static void SyncCharCreationPhase()
    {
        if (_phase <= Phase.CharSelect)
            _phase = Phase.CharCreation;
    }

    public static void SyncFrontEndFromRelogin()
    {
        _phase = Phase.FrontEnd;
        _frontEndRevealed = 1;
        _frontEndPresentationActive = 1;
        _worldPresentationActive = 0;
        _activeWorldEntryAttemptId = 0;
    }

    public static int BeginWorldEntryAttempt()
    {
        _worldEntryAttemptId++;
        _activeWorldEntryAttemptId = _worldEntryAttemptId;
        _phase = Phase.WorldLoading;
        _worldPresentationActive = 1;
        return _activeWorldEntryAttemptId;
    }

    public static bool IsWorldEntryAttemptCurrent(int attemptId) =>
        attemptId != 0 && attemptId == _activeWorldEntryAttemptId;

    public static void MarkFrontEndPresentationInactive() => _frontEndPresentationActive = 0;

    public static void MarkWorldClientReadyForNetwork()
    {
        MarkFrontEndPresentationInactive();
    }

    public static bool BeginWorldSceneLoad()
    {
        if (_activeWorldEntryAttemptId == 0)
        {
            Debug.LogError("[AppFlow] BeginWorldSceneLoad without an active world entry attempt.");
            return false;
        }

        if (_phase != Phase.WorldLoading && _phase != Phase.CharSelect && _phase != Phase.CharCreation)
        {
            Debug.LogError("[AppFlow] BeginWorldSceneLoad from invalid phase " + _phase);
            return false;
        }

        _phase = Phase.WorldLoading;
        _worldPresentationActive = 1;
        return true;
    }

    public static void OnWorldSceneReady()
    {
        _phase = Phase.World;
        _worldPresentationActive = 1;
        _frontEndPresentationActive = 0;
        _activeWorldEntryAttemptId = 0;
    }

    public static void CancelWorldEntryAttempt(int attemptId)
    {
        if (!IsWorldEntryAttemptCurrent(attemptId))
            return;

        _activeWorldEntryAttemptId = 0;
        _worldPresentationActive = 0;
        _frontEndPresentationActive = 1;
        if (_phase == Phase.WorldLoading)
            _phase = Phase.CharSelect;
    }

    public static void CancelActiveWorldEntry()
    {
        _worldEntryAttemptId++;
        _activeWorldEntryAttemptId = 0;
        _worldPresentationActive = 0;
        _frontEndPresentationActive = 1;
        if (_phase == Phase.WorldLoading)
            _phase = Phase.CharSelect;
    }
}