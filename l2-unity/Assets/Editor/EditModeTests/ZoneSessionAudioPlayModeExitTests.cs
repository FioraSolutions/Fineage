using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2346: exiting play mode with an active zone session and tutorial voice must not log teardown errors.
/// </summary>
public sealed class ZoneSessionAudioPlayModeExitTests
{
    const int SampleRate = 8000;
    const float AppContainerWaitSeconds = 30f;

    AudioClip _clip;
    GameObject _cameraHost;
    GameObject _bootHost;

    [UnitySetUp]
    public IEnumerator EnterPlayMode()
    {
        yield return new EnterPlayMode();
        yield return BootProductionAppScope();
    }

    [UnityTearDown]
    public IEnumerator ExitPlayModeAndClearFixtures()
    {
        AudioClipCache.LoaderOverride = null;
        AudioClipCache.ClearForTests();
        AppLifetimeScope[] scopes = UnityEngine.Object.FindObjectsByType<AppLifetimeScope>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < scopes.Length; i++)
        {
            if (scopes[i] != null)
                DiBootstrap.ForgetAppScope(scopes[i]);
        }

        if (_bootHost != null)
            UnityEngine.Object.Destroy(_bootHost);
        for (int i = 0; i < scopes.Length; i++)
        {
            if (scopes[i] != null)
                UnityEngine.Object.Destroy(scopes[i].gameObject);
        }

        if (_cameraHost != null)
        {
            UnityEngine.Object.Destroy(_cameraHost);
            _cameraHost = null;
        }

        if (_clip != null)
        {
            UnityEngine.Object.Destroy(_clip);
            _clip = null;
        }

        App.Container = null;
        App.GameContainer = null;
        _bootHost = null;
        yield return new ExitPlayMode();
    }

    IEnumerator BootProductionAppScope()
    {
        yield return null;
        if (_bootHost == null)
        {
            _bootHost = new GameObject("ZoneSessionAudioExitBoot");
            _bootHost.AddComponent<SceneLoader>();
            _bootHost.AddComponent<LoginClient>();
            _bootHost.AddComponent<GameClient>();
            _bootHost.AddComponent<GameManager>();
        }

        AppLifetimeScope app = _bootHost.GetComponent<AppLifetimeScope>();
        float deadline = Time.realtimeSinceStartup + AppContainerWaitSeconds;
        while (app != null && app.Container == null && Time.realtimeSinceStartup < deadline)
            yield return null;

        Assert.IsNotNull(app, "GameManager boot must leave an AppLifetimeScope on the host");
        Assert.IsTrue(App.HasContainer, "AppLifetimeScope must publish App.Container after EnterPlayMode");
    }

    [UnityTest]
    public IEnumerator Exit_play_mode_with_active_tutorial_voice_does_not_log_teardown_error()
    {
        yield return null;

        _clip = AudioClip.Create("tutorial_voice_test", SampleRate, 1, SampleRate, false);
        AudioClipCache.LoaderOverride = _ => _clip;

        _cameraHost = new GameObject("MainCamera");
        _cameraHost.tag = "MainCamera";
        _cameraHost.AddComponent<Camera>();

        Assert.IsTrue(AudioListenerLifecycle.TryPrepare());
        Assert.NotNull(AudioPacketServices.Service, "AudioSessionBootstrap must bind AudioPacketServices.Service in play mode");
        Assert.IsTrue(App.HasContainer, "AppLifetimeScope must publish App.Container after EnterPlayMode");

        IZoneSessionClipAudio resolved = App.Resolve<IZoneSessionClipAudio>();
        Assert.NotNull(resolved, "IZoneSessionClipAudio must resolve from the app container");
        Assert.AreNotSame(
            AudioPacketServices.Service,
            resolved,
            "Production binds LivePacketZoneClipAudio forwarder, not the AudioService reference.");

        NetSession session = NetworkingPacketServices.Session;
        Assert.NotNull(session, "AppLifetimeScope must bind a single NetSession host");
        Assert.AreSame(session, NetSession.CreateForCompositionRoot(resolved));

        QuestInterludeSound.Play("tutorial_voice_001a", 0);
        Assert.IsTrue(AnyTutorialVoiceClipPlaying(), "precondition: tutorial voice is playing");
    }

    static bool AnyTutorialVoiceClipPlaying()
    {
        AudioSource[] sources = UnityEngine.Object.FindObjectsByType<AudioSource>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        for (int i = 0; i < sources.Length; i++)
        {
            AudioSource source = sources[i];
            if (source == null || !source.isPlaying || source.clip == null)
                continue;
            if (source.clip.name.StartsWith("tutorial_voice", StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}