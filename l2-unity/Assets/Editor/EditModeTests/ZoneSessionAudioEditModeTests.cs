using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2346: zone session clip audio (tutorial <c>PlaySound</c> voice and delayed Interlude SFX)
/// must end when the production session host is released (<see cref="FineageZoneTransport.ReleaseSessionHost"/>).
/// </summary>
public sealed class ZoneSessionAudioEditModeTests
{
    const int SampleRate = 8000;
    const float DelayedPlaySeconds = 0.5f;
    const float AppContainerWaitSeconds = 30f;

    AudioClip _clip;
    GameObject _cameraHost;
    GameObject _bootHost;

    [UnitySetUp]
    public IEnumerator EnterPlayMode()
    {
        yield return new EnterPlayMode();
    }

    [UnityTearDown]
    public IEnumerator ExitPlayMode()
    {
        yield return new ExitPlayMode();
    }

    [SetUp]
    public void SetUp()
    {
        _clip = AudioClip.Create("tutorial_voice_test", SampleRate, 1, SampleRate, false);
        AudioClipCache.LoaderOverride = _ => _clip;

        _cameraHost = new GameObject("MainCamera");
        _cameraHost.tag = "MainCamera";
        _cameraHost.AddComponent<Camera>();
    }

    [TearDown]
    public void TearDown()
    {
        AudioClipCache.LoaderOverride = null;
        AudioClipCache.ClearForTests();

        if (_bootHost != null)
        {
            AppLifetimeScope[] scopes = UnityEngine.Object.FindObjectsByType<AppLifetimeScope>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < scopes.Length; i++)
            {
                if (scopes[i] != null)
                    DiBootstrap.ForgetAppScope(scopes[i]);
            }

            UnityEngine.Object.Destroy(_bootHost);
            for (int i = 0; i < scopes.Length; i++)
            {
                if (scopes[i] != null)
                    UnityEngine.Object.Destroy(scopes[i].gameObject);
            }

            App.Container = null;
            App.GameContainer = null;
            _bootHost = null;
        }

        if (_cameraHost != null)
            UnityEngine.Object.Destroy(_cameraHost);
        if (_clip != null)
            UnityEngine.Object.Destroy(_clip);

        _cameraHost = null;
        _clip = null;
    }

    IEnumerator BootProductionAppScope()
    {
        yield return null;
        if (_bootHost == null)
        {
            _bootHost = new GameObject("ZoneSessionAudioBoot");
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
    public IEnumerator ReleaseSessionHost_stops_tutorial_voice_from_PlaySound_path()
    {
        yield return BootProductionAppScope();

        AssertBootstrapSessionAndZoneClipAudioContract();

        QuestInterludeSound.Play("tutorial_voice_001a", 0);
        Assert.IsTrue(AnyTutorialVoiceClipPlaying(), "precondition: tutorial voice is playing");

        new FineageZoneTransport().ReleaseSessionHost();
        yield return null;

        Assert.IsFalse(AnyTutorialVoiceClipPlaying(), "ReleaseSessionHost must stop the tutorial voice channel");
    }

    [UnityTest]
    public IEnumerator ReleaseSessionHost_cancels_delayed_session_voice_before_it_plays()
    {
        yield return BootProductionAppScope();

        AssertBootstrapSessionAndZoneClipAudioContract();

        InterludeSfx.PlayAfter(DelayedPlaySeconds, () => InterludeSfx.PlayVoice2D(_clip, 1f));
        Assert.IsFalse(AnyTutorialVoiceClipPlaying(), "precondition: voice has not started yet");

        new FineageZoneTransport().ReleaseSessionHost();
        yield return new WaitForSecondsRealtime(DelayedPlaySeconds + 0.2f);

        Assert.IsFalse(AnyTutorialVoiceClipPlaying(), "delayed session voice must not start after session teardown");
    }

    [Test]
    public void CreateForCompositionRoot_rejects_different_zone_clip_audio_than_existing_host()
    {
        DestroyNetSessionHostForIsolatedEditMode();
        try
        {
            var bound = new StubZoneClipAudio();
            var other = new StubZoneClipAudio();
            NetSession.CreateForCompositionRoot(bound);

            InvalidOperationException ex = Assert.Throws<InvalidOperationException>(() =>
                NetSession.CreateForCompositionRoot(other));
            StringAssert.Contains("different IZoneSessionClipAudio", ex.Message);
        }
        finally
        {
            DestroyNetSessionHostForIsolatedEditMode();
        }
    }

    /// <summary>
    /// Play-mode bootstrap must expose the app-owned DDOL host and <see cref="LivePacketZoneClipAudio"/> binding.
    /// </summary>
    static void AssertBootstrapSessionAndZoneClipAudioContract()
    {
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

        NetSession rebound = NetSession.CreateForCompositionRoot(resolved);
        Assert.AreSame(session, rebound, "Matching binding must reuse the DDOL host, not create a second NetSession.");

        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(() =>
            NetSession.CreateForCompositionRoot(AudioPacketServices.Service));
        StringAssert.Contains("different IZoneSessionClipAudio", ex.Message);
    }

    static void DestroyNetSessionHostForIsolatedEditMode()
    {
        FieldInfo instanceField = typeof(NetSession).GetField("_instance", BindingFlags.Static | BindingFlags.NonPublic);
        Assert.NotNull(instanceField, "NetSession._instance for test teardown");
        if (instanceField.GetValue(null) is NetSession previous && previous != null)
            UnityEngine.Object.DestroyImmediate(previous.gameObject);
        instanceField.SetValue(null, null);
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

    [Test]
    public void EnsureClipHierarchy_lazily_creates_2d_channels_before_awake()
    {
        var go = new GameObject("audio-service-lazy-2d-test");
        go.SetActive(false);
        try
        {
            AudioService svc = go.AddComponent<AudioService>();
            svc.EnsureClipHierarchy();
            Assert.IsNotNull(go.transform.Find("ClipChannels/OneShot2D"));
            Assert.IsNotNull(go.transform.Find("ClipChannels/Voice"));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    sealed class StubZoneClipAudio : IZoneSessionClipAudio
    {
        public void EndZoneSession()
        {
        }
    }
}