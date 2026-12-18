using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;

/// <summary>
/// #2408: production Play Mode must boot past ModelTable.CacheNpcs and AppLifetimeScope audio wiring.
/// </summary>
public sealed class PlayModeStartupBlockersEditModeTests
{
    const float AppContainerWaitSeconds = 30f;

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

    [TearDown]
    public void TearDownCleanup()
    {
        AppLifetimeScope[] scopes = Object.FindObjectsByType<AppLifetimeScope>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < scopes.Length; i++)
        {
            if (scopes[i] != null)
                DiBootstrap.ForgetAppScope(scopes[i]);
        }

        if (_bootHost != null)
        {
            Object.Destroy(_bootHost);
            _bootHost = null;
        }

        for (int i = 0; i < scopes.Length; i++)
        {
            if (scopes[i] != null)
                Object.Destroy(scopes[i].gameObject);
        }

        NetSession[] sessions = Object.FindObjectsByType<NetSession>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < sessions.Length; i++)
        {
            if (sessions[i] != null)
                Object.Destroy(sessions[i].gameObject);
        }

        App.Container = null;
        App.GameContainer = null;
    }

    /// <summary>
    /// Same component set as <c>Resources/Prefab/Game</c>: <see cref="GameManager.Awake"/> runs
    /// <see cref="AppScopeStartup.Run"/> so <see cref="AppLifetimeScope"/> builds on this host.
    /// </summary>
    void EnsureProductionBootHost()
    {
        if (_bootHost != null)
            return;

        _bootHost = new GameObject("PlayModeStartupBlockersBoot");
        _bootHost.AddComponent<SceneLoader>();
        _bootHost.AddComponent<LoginClient>();
        _bootHost.AddComponent<GameClient>();
        _bootHost.AddComponent<GameManager>();
    }

    static void LoadTablesThroughModelInitialize(ITableInitializer tables)
    {
        var init = (TableInitializer)tables;
        const BindingFlags instanceNonPublic = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(TableInitializer).GetMethod("WireTablePacketServices", instanceNonPublic).Invoke(init, null);

        ItemTable items = TablePacketServices.Items;
        items.Initialize();
        TablePacketServices.ItemNames.Initialize();
        TablePacketServices.ArmorGrps.Initialize();
        TablePacketServices.EtcItemGrps.Initialize();
        TablePacketServices.WeaponGrps.Initialize();
        items.CacheItems();
        NpcDecoEffectsTable decoEffects = TablePacketServices.NpcDecoEffects;
        decoEffects.Initialize();
        TablePacketServices.NpcGrps.Initialize(decoEffects);
        TablePacketServices.QuestNames.Initialize();
        TablePacketServices.Recipes.Initialize();
        TablePacketServices.NpcNames.Initialize();
        TablePacketServices.ActionNames.Initialize();
        TablePacketServices.AnimLengths.Initialize();
        TablePacketServices.SysStrings.Initialize();
        TablePacketServices.SkillNames.Initialize();
        TablePacketServices.SkillGrps.Initialize();
        TablePacketServices.MobSkillAnimGrps.Initialize();
        TablePacketServices.AnimTweens.Initialize();
        SkillAnimationDatabase.InitializeSpAtkCatalog(new ResourcesAnimationClipLoader());
        TablePacketServices.EnterEvents.Initialize();
        TablePacketServices.Models.Initialize();
    }

    static IEnumerator WaitForAppContainer(AppLifetimeScope app)
    {
        float deadline = Time.realtimeSinceStartup + AppContainerWaitSeconds;
        while (app != null && app.Container == null && Time.realtimeSinceStartup < deadline)
            yield return null;

        Assert.IsNotNull(app, "Production boot must leave an AppLifetimeScope");
        Assert.IsNotNull(app.Container, "AppLifetimeScope must build its container in Play Mode");
    }

    [UnityTest]
    public IEnumerator Production_app_scope_resolves_zone_session_clip_audio()
    {
        yield return null;

        EnsureProductionBootHost();
        AppLifetimeScope app = _bootHost.GetComponent<AppLifetimeScope>();
        yield return WaitForAppContainer(app);

        IZoneSessionClipAudio clipAudio = app.Container.Resolve<IZoneSessionClipAudio>();
        Assert.IsNotNull(clipAudio, "IZoneSessionClipAudio must resolve after AudioSessionBootstrap");
        Assert.IsNotNull(AudioPacketServices.Service, "AudioPacketServices.Service must be bound");
        // Production resolves a live forwarder so a session restart reaches the current AudioService.
        Assert.DoesNotThrow(() => clipAudio.EndZoneSession());
    }

    [UnityTest]
    public IEnumerator ModelTable_initializes_without_unmapped_npcgrp_packages()
    {
        yield return null;

        EnsureProductionBootHost();
        AppLifetimeScope app = _bootHost.GetComponent<AppLifetimeScope>();
        yield return WaitForAppContainer(app);

        ITableInitializer tables = app.Container.Resolve<ITableInitializer>();
        // Armor/npc material gaps log errors but must not abort; unmapped npcgrp mesh packages throw from CacheNpcs.
        bool previousIgnore = LogAssert.ignoreFailingMessages;
        LogAssert.ignoreFailingMessages = true;
        try
        {
            Assert.DoesNotThrow(
                () => LoadTablesThroughModelInitialize(tables),
                "ModelTable.Initialize must complete CacheNpcs without unmapped npcgrp packages");
        }
        finally
        {
            LogAssert.ignoreFailingMessages = previousIgnore;
        }
    }
}