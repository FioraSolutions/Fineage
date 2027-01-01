using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class LobbyRosterPreloadSessionEditModeTests
{
    const BindingFlags StaticNonPublic = BindingFlags.NonPublic | BindingFlags.Static;

    ItemTable _previousItems;
    ModelTable _previousModels;

    [SetUp]
    public void SetUp()
    {
        _previousItems = TablePacketServices.Items;
        _previousModels = TablePacketServices.Models;
        LoginPresentationGate.Reset();
        LobbyRosterPreloadSession.Cancel();
    }

    [TearDown]
    public void TearDown()
    {
        LobbyRosterPreloadSession.Cancel();
        LoginPresentationGate.Reset();
        TablePacketServices.RestoreItemsForEditModeTests(_previousItems);
        TablePacketServices.RestoreModelsBinding(_previousModels);
    }

    [Test]
    public void Collect_roster_plan_includes_Lobby_Basic_animator()
    {
        BindDefaultItems();
        var roster = new List<LobbyCharacter> { MakeCharacter(1) };

        LobbyRosterAssetPlan plan = LobbyRosterEquipmentCollector.Collect(roster);
        Assert.AreEqual(1, plan.AnimatorControllerResourcePaths.Count);
        Assert.AreEqual(
            LobbyPawnAnimatorSetup.LobbyBasicResourcesPath,
            plan.AnimatorControllerResourcePaths[0]);
    }

    [Test]
    public void YieldToRosterBuild_does_not_cancel_preload_session()
    {
        VersionedWorkSession session = GetPreloadWorkSession();
        int generation = session.BeginNext();
        CancellationToken token = session.Token;

        LobbyRosterPreloadSession.YieldToRosterBuild();

        Assert.IsTrue(session.IsCurrent(generation));
        Assert.IsFalse(token.IsCancellationRequested);

        LobbyRosterPreloadSession.Cancel();
    }

    [Test]
    public void Cancel_clears_active_preload_coroutine_state()
    {
        SetPreloadCoroutineActive(true);
        LobbyRosterPreloadSession.Cancel();
        Assert.IsFalse(LobbyRosterPreloadSession.IsPreloadCoroutineActive);
        Assert.IsFalse(LobbyRosterPreloadSession.IsLoginWarmupRunning);
    }

    [UnityTest]
    public IEnumerator PreloadForRosterBuildAsync_waits_for_in_flight_login_warmup()
    {
        BindDefaultItems();
        var models = new ModelTable();
        models.EnsureLobbyEquipmentDictionaries();
        TablePacketServices.Bind(models: models);

        SetPreloadCoroutineActive(true);

        var roster = new List<LobbyCharacter> { MakeCharacter(1) };
        LobbyRosterAssetPlan rosterPlan = LobbyRosterEquipmentCollector.Collect(roster);

        IEnumerator rosterPreload = LobbyRosterPreloadSession.PreloadForRosterBuildAsync(
            models,
            rosterPlan,
            CancellationToken.None,
            () => true);

        IEnumerator flat = NestedCoroutineRunner.Flatten(rosterPreload);
        Assert.IsTrue(flat.MoveNext(), "roster preload should yield while login warmup is still active");

        SetPreloadCoroutineActive(false);

        int guard = 500_000;
        while (flat.MoveNext() && guard-- > 0)
            yield return flat.Current;

        Assert.Greater(guard, 0, "roster preload should complete after login warmup finishes");
    }

    [UnityTest]
    public IEnumerator Mid_login_warmup_handoff_allows_coroutine_to_finish_without_cancellation()
    {
        BindDefaultItems();
        var models = new ModelTable();
        TablePacketServices.Bind(models: models);

        VersionedWorkSession session = GetPreloadWorkSession();
        int generation = session.BeginNext();
        SetPreloadCoroutineActive(true);
        SetActivePreloadGeneration(generation);

        MethodInfo runWarmup = typeof(LobbyRosterPreloadSession).GetMethod(
            "RunLoginWarmupCoroutine",
            StaticNonPublic);
        Assert.IsNotNull(runWarmup);
        var warmup = (IEnumerator)runWarmup.Invoke(null, new object[] { generation });
        IEnumerator flat = NestedCoroutineRunner.Flatten(warmup);

        for (int i = 0; i < 4 && flat.MoveNext(); i++)
            yield return flat.Current;

        LobbyRosterPreloadSession.YieldToRosterBuild();
        Assert.IsFalse(LobbyRosterPreloadSession.IsLoginWarmupRunning);
        Assert.IsTrue(LobbyRosterPreloadSession.IsPreloadCoroutineActive);
        Assert.IsFalse(LobbyRosterPreloadSession.PreloadCancellation.IsCancellationRequested);

        int guard = 500_000;
        while (flat.MoveNext() && guard-- > 0)
            yield return flat.Current;

        Assert.Greater(guard, 0);
        Assert.IsFalse(LobbyRosterPreloadSession.IsPreloadCoroutineActive);
        Assert.IsFalse(LobbyRosterPreloadSession.PreloadCancellation.IsCancellationRequested);
    }

    static void BindDefaultItems()
    {
        var items = new ItemTable();
        items.Initialize();
        items.CacheItems();
        TablePacketServices.Bind(items: items);
    }

    static LobbyCharacter MakeCharacter(int id) =>
        new LobbyCharacter
        {
            Id = id,
            Slot = id,
            Name = "c" + id,
            Level = 1,
            ClassId = 0,
            Race = (int)CharacterRace.Human,
            Sex = 0,
            Face = 0,
            HairStyle = 0,
            HairColor = 0,
            Paperdoll = new int[NetPaperdoll.Count],
        };

    static VersionedWorkSession GetPreloadWorkSession() =>
        (VersionedWorkSession)typeof(LobbyRosterPreloadSession)
            .GetField("s_session", StaticNonPublic)
            .GetValue(null);

    static void SetPreloadCoroutineActive(bool value) =>
        typeof(LobbyRosterPreloadSession)
            .GetField("s_preloadCoroutineActive", StaticNonPublic)
            .SetValue(null, value);

    static void SetActivePreloadGeneration(int generation) =>
        typeof(LobbyRosterPreloadSession)
            .GetField("s_activePreloadGeneration", StaticNonPublic)
            .SetValue(null, generation);
}