using UnityEngine;

/// <summary>
/// Cross-assembly gate for login presentation (#2762). Keeps opening splash/forest
/// audio and login window reveal off the main thread until login-entry work finishes.
/// </summary>
public static class LoginPresentationGate
{
    static int _presentationAudioAllowed;
    static int _accountLobbyReady;
    static int _worldReady;
    static int _startupFailed;
    static string _startupFailureReason;

    public static bool IsPresentationAudioAllowed => _presentationAudioAllowed != 0;

    public static bool IsAccountLobbyReady => _accountLobbyReady != 0;

    public static bool IsWorldReady => _worldReady != 0;

    public static bool HasStartupFailed => _startupFailed != 0;

    public static string StartupFailureReason => _startupFailureReason;

    public static bool IsWorldPhaseSettled => IsWorldReady || HasStartupFailed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnSubsystemRegistration() => Reset();

    public static void Reset()
    {
        _presentationAudioAllowed = 0;
        _accountLobbyReady = 0;
        _worldReady = 0;
        _startupFailed = 0;
        _startupFailureReason = null;
        LoginOpeningPresentation.Reset();
    }

    public static void AllowPresentationAudio() => _presentationAudioAllowed = 1;

    public static void MarkAccountLobbyReady() => _accountLobbyReady = 1;

    public static void MarkWorldReady() => _worldReady = 1;

    public static void MarkStartupFailed(string reason)
    {
        _startupFailed = 1;
        _startupFailureReason = reason ?? string.Empty;
        LoginOpeningPresentation.ForceComplete();
    }
}