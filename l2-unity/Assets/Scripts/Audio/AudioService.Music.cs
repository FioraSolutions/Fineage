using System;
using System.Collections.Generic;
using FMOD.Studio;
using FMODUnity;
using UnityEngine;

public partial class AudioService
{
    int _areaMusicPriority = -1;
    EventReference _areaMusicEvent;
    readonly Dictionary<EventReference, EventInstance> _areaMusicInstances = new Dictionary<EventReference, EventInstance>();

    EventInstance _townInstance;
    string _townEventPath;

    FMOD.Sound _townOggSound;
    FMOD.Channel _townOggChannel;
    string _townOggPath;

    EventInstance _loginFmodInstance;
    bool _loginFmodActive;
    string _loginFmodPath;

    public int CurrentMusicPriority => _areaMusicPriority;
    public EventReference CurrentMusicEvent => _areaMusicEvent;

    void TickMusicLayers()
    {
        float vol = CategoryVolume(AudioCategory.Music);
        if (_loginFmodActive && _loginFmodInstance.isValid())
        {
            _loginFmodInstance.setVolume(vol);
            RestartStoppedLobbyMusic();
        }

        if (_townInstance.isValid())
        {
            _townInstance.setVolume(vol);
            _townInstance.getPlaybackState(out PLAYBACK_STATE state);
            if (state == PLAYBACK_STATE.STOPPED && !string.IsNullOrEmpty(_townEventPath))
                _townInstance.start();
        }

        if (_townOggChannel.hasHandle())
            _townOggChannel.setVolume(vol);

        foreach (KeyValuePair<EventReference, EventInstance> pair in _areaMusicInstances)
        {
            if (pair.Value.isValid())
                pair.Value.setVolume(vol);
        }
    }

    public void PlayAreaMusic(EventReference musicEvent, int priority)
    {
        if (_disabled || IsUnresolvedEventReference(musicEvent))
        {
            if (IsUnresolvedEventReference(musicEvent))
                LogAudioErrorOnce("area-missing:" + musicEvent, "AudioService: missing FMOD music event (null or empty GUID EventReference) id=\"" + musicEvent + "\"");
            return;
        }

        if (priority < _areaMusicPriority)
            return;

        if (_areaMusicPriority >= 0
            && !_currentMusicAreaEventEquals(musicEvent)
            && _areaMusicInstances.TryGetValue(_areaMusicEvent, out EventInstance prev)
            && prev.isValid())
        {
            prev.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
        }

        _areaMusicPriority = priority;
        _areaMusicEvent = musicEvent;

        if (_areaMusicInstances.TryGetValue(musicEvent, out EventInstance existing) && existing.isValid())
        {
            existing.start();
            AudioPlayTrace.Write("play", Time.unscaledTime, musicEvent.ToString(), "Music", null, 0, 0f, 0f, 1f, 0, "music", AudioCategory.Music);
            return;
        }

        EventInstance created = CreateMusicInstance(musicEvent);
        if (!created.isValid())
            return;

        _areaMusicInstances[musicEvent] = created;
        created.start();
        AudioPlayTrace.Write("play", Time.unscaledTime, musicEvent.ToString(), "Music", null, 0, 0f, 0f, 1f, 0, "music", AudioCategory.Music);
    }

    bool _currentMusicAreaEventEquals(EventReference other) =>
        _areaMusicEvent.Guid.Equals(other.Guid);

    public void StopAreaMusic(EventReference musicEvent)
    {
        if (musicEvent.IsNull)
            return;

        if (_areaMusicInstances.TryGetValue(musicEvent, out EventInstance inst) && inst.isValid())
            inst.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
    }

    public void ResetMusicPriority() => _areaMusicPriority = -1;

    public void ClearAllMusic()
    {
        ResetMusicPriority();
        StopAreaMusic(_areaMusicEvent);

        foreach (KeyValuePair<EventReference, EventInstance> pair in _areaMusicInstances)
        {
            if (pair.Value.isValid())
            {
                pair.Value.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                pair.Value.release();
            }
        }

        _areaMusicInstances.Clear();
        StopTownTheme();
        StopLoginIntro();
    }

    EventInstance CreateMusicInstance(EventReference musicEvent)
    {
        if (IsUnresolvedEventReference(musicEvent))
        {
            LogAudioErrorOnce("area-create:" + musicEvent, "AudioService: missing FMOD music event id=\"" + musicEvent + "\" (GUID empty)");
            return default;
        }

        EventInstance inst = RuntimeManager.CreateInstance(musicEvent);
        if (!inst.isValid())
        {
            LogAudioError("AudioService: missing FMOD music event id=\"" + musicEvent + "\"");
            return default;
        }

        inst.setVolume(CategoryVolume(AudioCategory.Music));
        return inst;
    }

    public bool PlayTownTheme(string fmodEventPath)
    {
        if (_disabled || string.IsNullOrEmpty(fmodEventPath))
            return false;

        if (_townEventPath == fmodEventPath && _townInstance.isValid())
            return true;

        StopTownTheme();

        if (!TryResolveFmodEvent(fmodEventPath, out EventReference er))
        {
            LogAudioErrorOnce(
                "town-missing:" + fmodEventPath,
                "AudioService: missing FMOD town music event id=\"" + fmodEventPath + "\" (GUID empty or bank not loaded)");
            return false;
        }

        _townInstance = RuntimeManager.CreateInstance(er);
        if (!_townInstance.isValid())
        {
            LogAudioErrorOnce(
                "town-create:" + fmodEventPath,
                "AudioService: failed to create town music instance id=\"" + fmodEventPath + "\"");
            return false;
        }

        _townInstance.setVolume(CategoryVolume(AudioCategory.Music));
        _townInstance.start();
        _townEventPath = fmodEventPath;
        AudioPlayTrace.Write("play", Time.unscaledTime, fmodEventPath, "Music", null, 0, 0f, 0f, 1f, 0, "music", AudioCategory.Music);
        return true;
    }

    public bool PlayTownOggFile(string oggFilePath)
    {
        if (_disabled || string.IsNullOrEmpty(oggFilePath))
            return false;

        if (string.Equals(_townOggPath, oggFilePath, System.StringComparison.OrdinalIgnoreCase)
            && _townOggChannel.hasHandle())
            return true;

        StopTownTheme();

        FMOD.System core = RuntimeManager.CoreSystem;
        FMOD.RESULT createResult = core.createSound(
            oggFilePath,
            FMOD.MODE.CREATESTREAM | FMOD.MODE.LOOP_NORMAL,
            out FMOD.Sound sound);
        if (createResult != FMOD.RESULT.OK || !sound.hasHandle())
        {
            LogAudioErrorOnce(
                "town-ogg-create:" + oggFilePath,
                "AudioService: failed to open town music ogg path=\"" + oggFilePath + "\" result=" + createResult);
            return false;
        }

        FMOD.RESULT playResult = core.playSound(sound, default(FMOD.ChannelGroup), true, out FMOD.Channel channel);
        if (playResult != FMOD.RESULT.OK || !channel.hasHandle())
        {
            sound.release();
            LogAudioErrorOnce(
                "town-ogg-play:" + oggFilePath,
                "AudioService: failed to play town music ogg path=\"" + oggFilePath + "\" result=" + playResult);
            return false;
        }

        channel.setVolume(CategoryVolume(AudioCategory.Music));
        channel.setPaused(false);
        _townOggSound = sound;
        _townOggChannel = channel;
        _townOggPath = oggFilePath;
        AudioPlayTrace.Write("play", Time.unscaledTime, oggFilePath, "Music", null, 0, 0f, 0f, 1f, 0, "music-ogg", AudioCategory.Music);
        return true;
    }

    public void StopTownTheme()
    {
        _townEventPath = null;
        if (_townInstance.isValid())
        {
            _townInstance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
            _townInstance.release();
            _townInstance.clearHandle();
        }

        _townOggPath = null;
        if (_townOggChannel.hasHandle())
        {
            _townOggChannel.stop();
            _townOggChannel.clearHandle();
        }

        if (_townOggSound.hasHandle())
        {
            _townOggSound.release();
            _townOggSound.clearHandle();
        }
    }

    /// <summary>
    /// Startup splash intro — catalog id <see cref="AudioSoundCatalog.IdLoginIntro"/> (FMOD only).
    /// <paramref name="loop"/> is kept for existing callers; the splash intro always plays once and is
    /// stopped on splash dismiss (lobby screens use <see cref="PlayLobbyMusic"/>).
    /// </summary>
    public void PlayLoginIntro(bool loop)
    {
        if (_disabled)
            return;

        StopLoginIntro();

        if (!AudioSoundCatalog.TryResolve(AudioSoundCatalog.IdLoginIntro, out AudioPlaySpec spec)
            || spec.Source != AudioSourceKind.FmodStudioEvent)
        {
            LogAudioError(AudioSoundCatalog.FormatUnknownIdError(AudioSoundCatalog.IdLoginIntro));
            return;
        }

        StartLoginFmodEvent(spec.Id, " catalog=\"" + AudioSoundCatalog.IdLoginIntro + "\"");
    }

    /// <summary>
    /// Front-end lobby music from retail <c>ALAudio.int</c> [LobbySound]
    /// (Login LS01_F, CharacterSelect NT_Oren, CharacterCreate NS04_F, per-race CT_*).
    /// Keeps the current track when the same event is requested again (camera switches inside one screen).
    /// Never throws into UI window openers: bank/event failures are logged and the previous track stays stopped.
    /// </summary>
    public void PlayLobbyMusic(string fmodEventPath)
    {
        if (_disabled)
            return;

        if (string.IsNullOrEmpty(fmodEventPath))
        {
            LogAudioError("AudioService: PlayLobbyMusic called with an empty FMOD event path");
            return;
        }

        if (_loginFmodActive
            && _loginFmodInstance.isValid()
            && string.Equals(_loginFmodPath, fmodEventPath, StringComparison.Ordinal))
        {
            _loginFmodInstance.getPlaybackState(out PLAYBACK_STATE state);
            if (state != PLAYBACK_STATE.STOPPED)
                return;
        }

        if (!EnsureLobbyMusicBankLoaded(fmodEventPath))
        {
            StopLoginIntro();
            return;
        }

        StartLoginFmodEvent(fmodEventPath, " (lobby music)");
    }

    /// <summary>
    /// Retail lobby tracks loop while the player stays on the screen. <c>ls01_f</c>/<c>ns04_f</c> carry a
    /// full-length FMOD LoopRegion; the Music.bank events (<c>nt_oren</c>, <c>ct_*</c>) have none and are not
    /// modified, so a finished lobby track is restarted here. The splash <c>intro</c> is never restarted.
    /// </summary>
    void RestartStoppedLobbyMusic()
    {
        if (string.IsNullOrEmpty(_loginFmodPath)
            || string.Equals(_loginFmodPath, AudioMusicIds.LoginIntroFmodPath, StringComparison.Ordinal))
            return;

        _loginFmodInstance.getPlaybackState(out PLAYBACK_STATE state);
        if (state != PLAYBACK_STATE.STOPPED)
            return;

        FMOD.RESULT result = _loginFmodInstance.start();
        if (result != FMOD.RESULT.OK)
        {
            LogAudioErrorOnce(
                "lobby-loop:" + _loginFmodPath,
                "AudioService: failed to restart lobby music id=\"" + _loginFmodPath + "\": " + result);
        }
    }

    /// <summary>Loads LobbyMusic.bank on demand for its events. Returns false (logged) when it cannot be loaded.</summary>
    bool EnsureLobbyMusicBankLoaded(string fmodEventPath)
    {
        const string bank = AudioMusicIds.LobbyMusicBankName;
        if (fmodEventPath != AudioMusicIds.LobbyLogInFmodPath
            && fmodEventPath != AudioMusicIds.LobbyCharCreateFmodPath)
            return true;

        if (RuntimeManager.HasBankLoaded(bank))
            return true;

        try
        {
            RuntimeManager.LoadBank(bank, true);
        }
        catch (Exception e)
        {
            LogAudioError(
                "AudioService: failed to load FMOD bank=\"" + bank + "\" for event=\"" + fmodEventPath
                + "\": " + e.GetType().Name + " " + e.Message);
            return false;
        }

        if (!RuntimeManager.HasBankLoaded(bank))
        {
            LogAudioError(
                "AudioService: FMOD bank not loaded bank=\"" + bank + "\" for event=\"" + fmodEventPath + "\"");
            return false;
        }

        return true;
    }

    void StartLoginFmodEvent(string eventPath, string context)
    {
        // Never leak a previous splash/lobby instance, whichever caller starts the next one.
        StopLoginIntro();

        if (!TryResolveFmodEvent(eventPath, out EventReference er))
        {
            LogAudioErrorOnce(
                "login-missing:" + eventPath,
                "AudioService: missing FMOD music event id=\"" + eventPath + "\"" + context + " (GUID empty or bank not loaded)");
            return;
        }

        try
        {
            _loginFmodInstance = RuntimeManager.CreateInstance(er);
        }
        catch (Exception e)
        {
            _loginFmodInstance = default;
            LogAudioError(
                "AudioService: failed to create FMOD login music id=\"" + eventPath + "\"" + context
                + ": " + e.GetType().Name + " " + e.Message);
            return;
        }

        if (!_loginFmodInstance.isValid())
        {
            LogAudioError("AudioService: failed to create FMOD login music id=\"" + eventPath + "\"" + context);
            return;
        }

        _loginFmodInstance.setVolume(CategoryVolume(AudioCategory.Music));
        _loginFmodInstance.start();
        _loginFmodActive = true;
        _loginFmodPath = eventPath;
        AudioPlayTrace.Write("play", Time.unscaledTime, eventPath, "Music", null, 0, 0f, 0f, 1f, 0, "music", AudioCategory.Music);
    }

    public void StopLoginIntro()
    {
        if (_loginFmodActive)
        {
            if (_loginFmodInstance.isValid())
            {
                _loginFmodInstance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                _loginFmodInstance.release();
                _loginFmodInstance.clearHandle();
            }

            _loginFmodActive = false;
            _loginFmodPath = null;
        }
    }
}