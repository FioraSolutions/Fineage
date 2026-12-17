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

    AudioClip _clip;
    GameObject _cameraHost;

    [UnitySetUp]
    public IEnumerator EnterPlayMode()
    {
        yield return new EnterPlayMode();
    }

    [UnityTearDown]
    public IEnumerator ExitPlayModeAndClearFixtures()
    {
        AudioClipCache.LoaderOverride = null;
        AudioClipCache.ClearForTests();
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

        yield return new ExitPlayMode();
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

        GameObject sessionHost = NetSession.CreateForCompositionRoot(AudioPacketServices.Service).gameObject;
        NetworkingPacketServices.Bind(session: sessionHost.GetComponent<NetSession>());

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