using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;

/// <summary>
/// #2408: production Play Mode must boot past ModelTable.CacheNpcs and AppLifetimeScope audio wiring.
/// </summary>
public sealed class PlayModeStartupBlockersEditModeTests
{
    GameObject _sceneHost;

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

    [TearDown]
    public void TearDownCleanup()
    {
        if (_sceneHost != null)
        {
            Object.Destroy(_sceneHost);
            _sceneHost = null;
        }

        AppLifetimeScope[] scopes = Object.FindObjectsByType<AppLifetimeScope>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < scopes.Length; i++)
        {
            if (scopes[i] != null)
                Object.Destroy(scopes[i].gameObject);
        }

        App.Container = null;
        App.GameContainer = null;
    }

    void EnsureSceneHostComponents()
    {
        if (_sceneHost != null)
            return;

        _sceneHost = new GameObject("PlayModeStartupBlockersSceneHost");
        _sceneHost.SetActive(false);
        _sceneHost.AddComponent<GameManager>();
        _sceneHost.AddComponent<SceneLoader>();
    }

    [UnityTest]
    public IEnumerator Production_app_scope_resolves_zone_session_clip_audio()
    {
        yield return null;

        EnsureSceneHostComponents();
        DiBootstrap.EnsureAppScope();
        yield return null;

        AppLifetimeScope app = Object.FindFirstObjectByType<AppLifetimeScope>(FindObjectsInactive.Include);
        Assert.IsNotNull(app, "EnsureAppScope must leave an AppLifetimeScope");
        Assert.IsNotNull(app.Container, "AppLifetimeScope must build its container in Play Mode");

        IZoneSessionClipAudio clipAudio = app.Container.Resolve<IZoneSessionClipAudio>();
        Assert.IsNotNull(clipAudio, "IZoneSessionClipAudio must resolve after AudioSessionBootstrap");
        Assert.IsInstanceOf<AudioService>(clipAudio);
        Assert.IsNotNull(AudioPacketServices.Service, "AudioPacketServices.Service must be bound");
    }

    [UnityTest]
    public IEnumerator ModelTable_initializes_without_unmapped_npcgrp_packages()
    {
        yield return null;

        EnsureSceneHostComponents();
        DiBootstrap.EnsureAppScope();
        yield return null;

        AppLifetimeScope app = Object.FindFirstObjectByType<AppLifetimeScope>(FindObjectsInactive.Include);
        Assert.IsNotNull(app?.Container);

        ITableInitializer tables = app.Container.Resolve<ITableInitializer>();
        Assert.DoesNotThrow(() => tables.LoadTables(), "LoadTables must complete CacheNpcs without unmapped packages");
    }
}
