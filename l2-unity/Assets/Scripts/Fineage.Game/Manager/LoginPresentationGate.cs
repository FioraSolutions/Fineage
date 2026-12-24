/// <summary>
/// Cross-assembly gate for login presentation (#2762). Keeps opening splash/forest
/// audio and login window reveal off the main thread until login-entry work finishes.
/// </summary>
public static class LoginPresentationGate
{
    static int _presentationAudioAllowed;
    static int _accountLobbyReady;
    static int _worldReady;

    public static bool IsPresentationAudioAllowed => _presentationAudioAllowed != 0;

    public static bool IsAccountLobbyReady => _accountLobbyReady != 0;

    public static bool IsWorldReady => _worldReady != 0;

    public static void Reset()
    {
        _presentationAudioAllowed = 0;
        _accountLobbyReady = 0;
        _worldReady = 0;
    }

    public static void AllowPresentationAudio() => _presentationAudioAllowed = 1;

    public static void MarkAccountLobbyReady() => _accountLobbyReady = 1;

    public static void MarkWorldReady() => _worldReady = 1;
}