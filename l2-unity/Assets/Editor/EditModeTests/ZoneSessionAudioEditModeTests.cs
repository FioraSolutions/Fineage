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

    AudioClip _clip;
    GameObject _cameraHost;
    GameObject _sessionHost;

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

        if (_sessionHost != null)
            Object.Destroy(_sessionHost);
        if (_cameraHost != null)
            Object.Destroy(_cameraHost);
        if (_clip != null)
            Object.Destroy(_clip);

        _sessionHost = null;
        _cameraHost = null;
        _clip = null;
    }

    [UnityTest]
    public IEnumerator ReleaseSessionHost_stops_tutorial_voice_from_PlaySound_path()
    {
        yield return null;

        Assert.IsTrue(AudioListenerLifecycle.TryPrepare());

        AudioService audio = AudioPacketServices.Service;
        Assert.NotNull(audio, "AudioSessionBootstrap must bind AudioPacketServices.Service in play mode");

        _sessionHost = NetSession.CreateForCompositionRoot().gameObject;
        NetworkingPacketServices.Bind(session: _sessionHost.GetComponent<NetSession>());

        QuestInterludeSound.Play("tutorial_voice_001a", 0);
        Assert.IsTrue(VoiceChannelIsPlaying(audio), "precondition: tutorial voice is playing");

        new FineageZoneTransport().ReleaseSessionHost();
        yield return null;

        Assert.IsFalse(VoiceChannelIsPlaying(audio), "ReleaseSessionHost must stop the tutorial voice channel");
    }

    [UnityTest]
    public IEnumerator ReleaseSessionHost_cancels_delayed_session_voice_before_it_plays()
    {
        yield return null;

        Assert.IsTrue(AudioListenerLifecycle.TryPrepare());

        AudioService audio = AudioPacketServices.Service;
        Assert.NotNull(audio, "AudioSessionBootstrap must bind AudioPacketServices.Service in play mode");

        _sessionHost = NetSession.CreateForCompositionRoot().gameObject;
        NetworkingPacketServices.Bind(session: _sessionHost.GetComponent<NetSession>());

        InterludeSfx.PlayAfter(DelayedPlaySeconds, () => InterludeSfx.PlayVoice(_clip, 1f));
        Assert.IsFalse(VoiceChannelIsPlaying(audio), "precondition: voice has not started yet");

        new FineageZoneTransport().ReleaseSessionHost();
        yield return new WaitForSecondsRealtime(DelayedPlaySeconds + 0.2f);

        Assert.IsFalse(VoiceChannelIsPlaying(audio), "delayed session voice must not start after session teardown");
    }

    static bool VoiceChannelIsPlaying(AudioService audio)
    {
        Assert.NotNull(audio);
        FieldInfo field = typeof(AudioService).GetField(
            "_voiceChannel",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field, "AudioService._voiceChannel");
        var source = field.GetValue(audio) as AudioSource;
        return source != null && source.isPlaying;
    }
}