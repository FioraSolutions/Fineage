using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// #2346: tutorial / quest <see cref="QuestInterludeSound"/> voice must stop when the net session ends
/// (restart to char select, disconnect) via <see cref="NetSession"/> <c>OnDestroy</c>.
/// </summary>
public sealed class ZoneSessionAudioEditModeTests
{
    const int SampleRate = 8000;

    AudioClip _clip;
    AudioSource _voiceChannel;
    GameObject _voiceHost;
    GameObject _cameraHost;

    Action<AudioClip, float> _previousPlayVoice;
    Action _previousStopVoice;
    Func<string, AudioClip> _previousLoadClip;

    [SetUp]
    public void SetUp()
    {
        _clip = AudioClip.Create("tutorial_voice_test", SampleRate, 1, SampleRate, false);

        _voiceHost = new GameObject("VoiceChannel");
        _voiceChannel = _voiceHost.AddComponent<AudioSource>();
        _voiceChannel.playOnAwake = false;
        _voiceChannel.loop = true;

        _cameraHost = new GameObject("MainCamera");
        _cameraHost.tag = "MainCamera";
        _cameraHost.AddComponent<Camera>();
        Assert.IsTrue(AudioListenerLifecycle.TryPrepare());

        _previousPlayVoice = InterludeSfxBridge.PlayVoiceClip;
        _previousStopVoice = InterludeSfxBridge.StopVoice;
        _previousLoadClip = InterludeSfxBridge.LoadClip;

        InterludeSfxBridge.LoadClip = _ => _clip;
        InterludeSfxBridge.PlayVoiceClip = (clip, volume) =>
        {
            _voiceChannel.Stop();
            _voiceChannel.clip = clip;
            _voiceChannel.volume = volume;
            _voiceChannel.loop = true;
            _voiceChannel.Play();
        };
        InterludeSfxBridge.StopVoice = () =>
        {
            if (_voiceChannel != null && _voiceChannel.isPlaying)
                _voiceChannel.Stop();
        };
    }

    [TearDown]
    public void TearDown()
    {
        InterludeSfxBridge.PlayVoiceClip = _previousPlayVoice;
        InterludeSfxBridge.StopVoice = _previousStopVoice;
        InterludeSfxBridge.LoadClip = _previousLoadClip;

        if (_cameraHost != null)
            UnityEngine.Object.DestroyImmediate(_cameraHost);
        if (_voiceHost != null)
            UnityEngine.Object.DestroyImmediate(_voiceHost);
        if (_clip != null)
            UnityEngine.Object.DestroyImmediate(_clip);

        AudioClipCache.ClearForTests();
    }

    [Test]
    public void Net_session_teardown_stops_tutorial_voice_from_PlaySound_path()
    {
        QuestInterludeSound.Play("tutorial_voice_001a", 0);
        Assert.IsTrue(_voiceChannel.isPlaying, "precondition: tutorial voice is playing");

        var sessionHost = new GameObject("NetSessionHost");
        try
        {
            var session = sessionHost.AddComponent<NetSession>();
            MethodInfo onDestroy = typeof(NetSession).GetMethod(
                "OnDestroy",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(onDestroy);
            onDestroy.Invoke(session, null);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(sessionHost);
        }

        Assert.IsFalse(_voiceChannel.isPlaying, "session teardown must stop the tutorial voice channel");
    }
}