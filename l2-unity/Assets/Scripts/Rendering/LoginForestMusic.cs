using UnityEngine;

/// <summary>
/// Front-end BGM by screen, from retail Interlude <c>system/ALAudio.int</c> [LobbySound]:
/// LogInSound=LS01_F (Login), CharacterSelect=NT_Oren (char select), CharacterCreate=NS04_F (char create).
/// The startup splash keeps <see cref="AudioSoundCatalog.IdLoginIntro"/> (music/intro.ogg).
/// </summary>
public static class LoginForestMusic
{
    public const string FmodEventPath = AudioMusicIds.LobbyLogInFmodPath;
    public const string CatalogId = AudioSoundCatalog.IdLoginIntro;

    public static void Play() => PlayEvent(ResolveScreenEventPath());

    /// <summary>Login screen (forest vista), including relogin from the lobby.</summary>
    public static void PlayLogin() => PlayEvent(AudioMusicIds.LobbyLogInFmodPath);

    /// <summary>Account lobby: char select, or char create while <see cref="GameState.CHAR_CREATION"/>.</summary>
    public static void PlayAccountLobby()
    {
        GameManager gm = GameManager.Instance;
        bool creating = gm != null && gm.GameState == GameState.CHAR_CREATION;
        PlayEvent(creating ? AudioMusicIds.LobbyCharCreateFmodPath : AudioMusicIds.LobbyCharSelectFmodPath);
    }

    public static void PlayCharCreate() => PlayEvent(AudioMusicIds.LobbyCharCreateFmodPath);

    public static void PlaySplashOnce() => AudioPacketServices.Service?.PlayLoginIntro(loop: false);

    public static void Stop() => AudioPacketServices.Service?.StopLoginIntro();

    public static void TickVolume() { }

    static string ResolveScreenEventPath()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null)
            return AudioMusicIds.LobbyLogInFmodPath;

        switch (gm.GameState)
        {
            case GameState.CHAR_CREATION:
                return AudioMusicIds.LobbyCharCreateFmodPath;
            case GameState.CHAR_SELECT:
                return AudioMusicIds.LobbyCharSelectFmodPath;
            default:
                return AudioMusicIds.LobbyLogInFmodPath;
        }
    }

    static void PlayEvent(string eventPath)
    {
        AudioService svc = AudioPacketServices.Service;
        if (svc == null)
        {
            Debug.LogError(
                "LoginForestMusic: AudioService not ready; cannot play FMOD event \""
                + eventPath
                + "\"");
            return;
        }
        svc.PlayLobbyMusic(eventPath);
    }
}
