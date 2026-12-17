using System.Collections;
using FMODUnity;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2358: scene/login/world camera switches must keep exactly one FMOD StudioListener and one Unity AudioListener.
/// </summary>
public sealed class ClientAudioListenerLifecycleEditModeTests
{
    GameObject _bootstrapHost;
    GameObject _cameraAHost;
    GameObject _cameraBHost;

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
        _bootstrapHost = new GameObject("AppLifetimeScope_Test");
        StudioListenerLifecycle.EnsureBootstrapHost(_bootstrapHost);

        _cameraAHost = CreateMainCamera("LoginCam");
        _cameraBHost = CreateMainCamera("WorldCam");
        _cameraBHost.tag = "Untagged";
    }

    [TearDown]
    public void TearDown()
    {
        if (_cameraAHost != null)
            Object.Destroy(_cameraAHost);
        if (_cameraBHost != null)
            Object.Destroy(_cameraBHost);
        if (_bootstrapHost != null)
            Object.Destroy(_bootstrapHost);

        _cameraAHost = null;
        _cameraBHost = null;
        _bootstrapHost = null;
    }

    [UnityTest]
    public IEnumerator Attach_reparents_single_StudioListener_when_login_then_world_cameras_switch()
    {
        yield return null;

        Camera camA = _cameraAHost.GetComponent<Camera>();
        Camera camB = _cameraBHost.GetComponent<Camera>();

        // Simulate legacy bug: extra listeners on each camera.
        camA.gameObject.AddComponent<StudioListener>();
        camB.gameObject.AddComponent<StudioListener>();
        Assert.Greater(CountStudioListeners(), 1, "precondition: duplicate StudioListeners exist before fix path runs");

        StudioListenerLifecycle.Attach(camA);
        yield return null;
        Assert.AreEqual(1, CountStudioListeners(), "after login camera bind");
        Assert.AreEqual(camA.transform, GetSingletonStudioListener().transform.parent);

        camA.enabled = false;
        camB.enabled = true;
        camB.tag = "MainCamera";
        _cameraAHost.tag = "Untagged";
        StudioListenerLifecycle.Attach(camB);
        yield return null;

        Assert.AreEqual(1, CountStudioListeners(), "after world camera bind");
        Assert.AreEqual(camB.transform, GetSingletonStudioListener().transform.parent);
    }

    [UnityTest]
    public IEnumerator Attach_keeps_one_enabled_AudioListener_across_camera_switch()
    {
        yield return null;

        Camera camA = _cameraAHost.GetComponent<Camera>();
        Camera camB = _cameraBHost.GetComponent<Camera>();

        camA.gameObject.AddComponent<AudioListener>();
        camB.gameObject.AddComponent<AudioListener>();

        Assert.IsTrue(AudioListenerLifecycle.Attach(camA));
        yield return null;
        Assert.AreEqual(1, CountAudioListeners());

        camA.enabled = false;
        camB.enabled = true;
        camB.tag = "MainCamera";
        _cameraAHost.tag = "Untagged";
        Assert.IsTrue(AudioListenerLifecycle.Attach(camB));
        yield return null;

        Assert.AreEqual(1, CountAudioListeners());
        AudioListener listener = GetSingletonAudioListener();
        Assert.IsTrue(listener.enabled);
        Assert.AreEqual(camB.transform, listener.transform.parent);
    }

    static GameObject CreateMainCamera(string name)
    {
        GameObject go = new GameObject(name);
        go.tag = "MainCamera";
        go.AddComponent<Camera>();
        return go;
    }

    static int CountStudioListeners()
    {
        return Object.FindObjectsByType<StudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
    }

    static StudioListener GetSingletonStudioListener()
    {
        StudioListener[] listeners = Object.FindObjectsByType<StudioListener>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        Assert.AreEqual(1, listeners.Length, "expected exactly one StudioListener component in the scene");
        return listeners[0];
    }

    static int CountAudioListeners()
    {
        return Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
    }

    static AudioListener GetSingletonAudioListener()
    {
        AudioListener[] listeners = Object.FindObjectsByType<AudioListener>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        Assert.AreEqual(1, listeners.Length, "expected exactly one AudioListener component in the scene");
        return listeners[0];
    }
}