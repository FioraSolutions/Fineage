using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Single owner of boot → front-end → world transitions (#2762 deferred Game load).
/// Front-end (Menu/l2_lobby/login) and world (Game.unity) must never be active together.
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

    static Phase _phase = Phase.Boot;
    static int _frontEndSceneReady;
    static int _frontEndVistaFrameReady;
    static int _frontEndLoginUiReady;
    static int _frontEndRevealed;
    static int _gameSceneLoadRequested;

    public static Phase CurrentPhase => _phase;

    public static bool IsFrontEndRevealed => _frontEndRevealed != 0;

    public static bool IsFrontEndSceneActive =>
        _phase >= Phase.FrontEndLoading && _phase <= Phase.CharCreation;

    public static bool IsWorldSceneActive => _phase >= Phase.WorldLoading;

    public static bool FrontEndAndWorldCoexist =>
        IsFrontEndSceneActive && IsWorldSceneActive;

    public static bool IsGameSceneLoadAllowed =>
        _phase == Phase.WorldLoading && _gameSceneLoadRequested != 0;

    public static bool IsGameSceneLoadRequestedDuringFrontEnd =>
        _gameSceneLoadRequested != 0 && _phase < Phase.WorldLoading;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnSubsystemRegistration() => Reset();

    public static void Reset()
    {
        _phase = Phase.Boot;
        _frontEndSceneReady = 0;
        _frontEndVistaFrameReady = 0;
        _frontEndLoginUiReady = 0;
        _frontEndRevealed = 0;
        _gameSceneLoadRequested = 0;
    }

    public static void EnterFrontEndLoading()
    {
        _phase = Phase.FrontEndLoading;
        _frontEndSceneReady = 0;
        _frontEndVistaFrameReady = 0;
        _frontEndLoginUiReady = 0;
        _frontEndRevealed = 0;
        _gameSceneLoadRequested = 0;
    }

    public static void MarkFrontEndSceneReady() => _frontEndSceneReady = 1;

    public static void MarkFrontEndVistaFrameReady() => _frontEndVistaFrameReady = 1;

    public static void MarkFrontEndLoginUiReady() => _frontEndLoginUiReady = 1;

    /// <summary>
    /// All front-end presentation prerequisites met; login may be revealed once per gate check.
    /// </summary>
    public static bool TryRevealFrontEnd()
    {
        if (_frontEndRevealed != 0)
            return true;

        if (_phase != Phase.FrontEndLoading)
            return false;

        if (_frontEndSceneReady == 0 || _frontEndVistaFrameReady == 0 || _frontEndLoginUiReady == 0)
            return false;

        if (!LoginPresentationGate.IsPresentationAudioAllowed && !LoginPresentationGate.HasStartupFailed)
            return false;

        _frontEndRevealed = 1;
        _phase = Phase.FrontEnd;
        return true;
    }

    public static IEnumerator WaitUntilFrontEndRevealed()
    {
        while (!IsFrontEndRevealed && !LoginPresentationGate.HasStartupFailed)
            yield return null;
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
        _gameSceneLoadRequested = 0;
    }

    /// <summary>Called immediately before loading Game.unity on world entry.</summary>
    public static void BeginWorldSceneLoad()
    {
        if (_gameSceneLoadRequested != 0)
        {
            Debug.LogError(
                "[AppFlow] BeginWorldSceneLoad called while a world scene load is already tracked.");
            return;
        }

        if (IsFrontEndSceneActive && _phase != Phase.CharSelect && _phase != Phase.CharCreation)
        {
            Debug.LogError(
                "[AppFlow] BeginWorldSceneLoad from phase " + _phase + " — expected char-select handoff.");
        }

        _phase = Phase.WorldLoading;
        _gameSceneLoadRequested = 1;
    }

    public static void OnWorldSceneReady()
    {
        _phase = Phase.World;
    }

    public static void CancelWorldSceneLoadRequest()
    {
        if (_phase == Phase.WorldLoading)
            _phase = Phase.CharSelect;
        _gameSceneLoadRequested = 0;
    }

    public static void AssertInvariantsForTests()
    {
        if (FrontEndAndWorldCoexist)
            throw new InvalidOperationException(
                "AppFlow invariant violated: front-end and world are both active (phase="
                + _phase
                + ").");
    }
}