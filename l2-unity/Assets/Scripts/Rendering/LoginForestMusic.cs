using UnityEngine;

/// <summary>
/// Front-end BGM by screen, from retail Interlude <c>system/ALAudio.int</c> [LobbySound]:
/// LogInSound=LS01_F (Login), CharacterSelect=NT_Oren (char select), CharacterCreate=NS04_F (char create
/// before a race is picked), CharacterHuman/Elf/DarkElf/Orc/Dwarf=CT_* (char create once a race is picked).
/// The startup splash keeps <see cref="AudioSoundCatalog.IdLoginIntro"/> (music/intro.ogg).
/// </summary>
public static class LoginForestMusic
{
    /// <summary>Race picked on the char-create screen; null while no race is picked (NS04_F).</summary>
    static string _charCreateRace;

    /// <summary>Login-screen music requested while the startup splash still owns the intro track.</summary>
    static string _deferredForSplash;

    /// <summary>Initial login screen reveal (<see cref="L2LoginUI"/> ShowLoginWhenReady).</summary>
    public static void Play()
    {
        GameManager gm = GameManager.Instance;
        GameState state = gm != null ? gm.GameState : GameState.LOGIN_SCREEN;
        PlayLoginScreenEvent(ResolveScreenEventPath(state, _charCreateRace));
    }

    /// <summary>Login screen (forest vista), including relogin from the lobby.</summary>
    public static void PlayLogin()
    {
        _charCreateRace = null;
        PlayLoginScreenEvent(AudioMusicIds.LobbyLogInFmodPath);
    }

    /// <summary>Character select screen.</summary>
    public static void PlayCharSelect()
    {
        _charCreateRace = null;
        _deferredForSplash = null;
        PlayEvent(AudioMusicIds.LobbyCharSelectFmodPath);
    }

    /// <summary>Character creation entered: Interlude step 0 has no race picked, so NS04_F.</summary>
    public static void PlayCharCreate()
    {
        _charCreateRace = null;
        _deferredForSplash = null;
        PlayEvent(AudioMusicIds.LobbyCharCreateFmodPath);
    }

    /// <summary>Race picked or switched on character creation: that race's CT_* theme.</summary>
    public static void PlayCharCreateRace(string race)
    {
        string path = CharCreateRaceEventPath(race);
        if (path == null)
        {
            Debug.LogError("LoginForestMusic: no character-creation music for race \"" + race + "\" (ALAudio.int [LobbySound])");
            return;
        }

        _charCreateRace = race;
        _deferredForSplash = null;
        PlayEvent(path);
    }

    /// <summary>
    /// Account-lobby camera switch (char select, or race/class/sex cameras on char create).
    /// Screen windows set the track explicitly; this only follows the current <see cref="GameState"/>
    /// and, on char create, keeps the picked race theme.
    /// </summary>
    public static void PlayAccountLobby()
    {
        GameManager gm = GameManager.Instance;
        bool creating = gm != null && gm.GameState == GameState.CHAR_CREATION;
        if (!creating)
        {
            PlayCharSelect();
            return;
        }

        string racePath = CharCreateRaceEventPath(_charCreateRace);
        PlayEvent(racePath ?? AudioMusicIds.LobbyCharCreateFmodPath);
    }

    public static void PlaySplashOnce() => AudioPacketServices.Service?.PlayLoginIntro(loop: false);

    public static void Stop()
    {
        _deferredForSplash = null;
        AudioPacketServices.Service?.StopLoginIntro();
    }

    /// <summary>Splash dismissed: its intro is stopped, so start the login music that waited for it.</summary>
    public static void OnSplashDismissed()
    {
        string pending = _deferredForSplash;
        _deferredForSplash = null;
        if (pending != null)
            PlayEvent(pending);
    }

    public static void TickVolume() { }

    /// <summary>Pure mapping of a front-end <see cref="GameState"/> to its lobby music event.</summary>
    public static string ResolveScreenEventPath(GameState state, string charCreateRace)
    {
        switch (state)
        {
            case GameState.CHAR_CREATION:
                return CharCreateRaceEventPath(charCreateRace) ?? AudioMusicIds.LobbyCharCreateFmodPath;
            case GameState.CHAR_SELECT:
                return AudioMusicIds.LobbyCharSelectFmodPath;
            default:
                return AudioMusicIds.LobbyLogInFmodPath;
        }
    }

    /// <summary>Pure mapping of a char-create race label (<see cref="LobbyRaceCatalog.RaceNames"/>) to CT_*; null if none/unknown.</summary>
    public static string CharCreateRaceEventPath(string race)
    {
        if (string.IsNullOrEmpty(race))
            return null;

        switch (race)
        {
            case "Human":
                return AudioMusicIds.LobbyCharCreateHumanFmodPath;
            case "Elf":
                return AudioMusicIds.LobbyCharCreateElfFmodPath;
            case "Dark Elf":
                return AudioMusicIds.LobbyCharCreateDarkElfFmodPath;
            case "Orc":
                return AudioMusicIds.LobbyCharCreateOrcFmodPath;
            case "Dwarf":
                return AudioMusicIds.LobbyCharCreateDwarfFmodPath;
            default:
                return null;
        }
    }

    static void PlayLoginScreenEvent(string eventPath)
    {
        // The login window can be revealed under the splash overlay; LS01_F must not cut the splash intro.
        if (LoginOpeningPresentation.IsSplashBlockingForestMusic)
        {
            _deferredForSplash = eventPath;
            return;
        }

        _deferredForSplash = null;
        PlayEvent(eventPath);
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
