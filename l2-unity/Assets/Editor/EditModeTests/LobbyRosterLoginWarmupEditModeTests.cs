using System.Collections.Generic;
using NUnit.Framework;

public sealed class LobbyRosterLoginWarmupEditModeTests
{
    ItemTable _previousItems;

    [SetUp]
    public void SetUp() => _previousItems = TablePacketServices.Items;

    [TearDown]
    public void TearDown()
    {
        TablePacketServices.RestoreItemsForEditModeTests(_previousItems);
        LobbyRosterLoginWarmup.Cancel();
    }

    [Test]
    public void Login_screen_warmup_plan_covers_fourteen_player_races_and_Lobby_Basic()
    {
        var items = new ItemTable();
        items.Initialize();
        items.CacheItems();
        TablePacketServices.Bind(items: items);

        LobbyRosterAssetPlan plan = LobbyRosterEquipmentCollector.BuildLoginScreenWarmupPlan();
        Assert.AreEqual(LobbyRosterEquipmentCollector.LoginWarmupPlayerRaces.Length, 14);

        Assert.AreEqual(1, plan.AnimatorControllerResourcePaths.Count);
        Assert.AreEqual(
            LobbyPawnAnimatorSetup.LobbyBasicResourcesPath,
            plan.AnimatorControllerResourcePaths[0]);
        Assert.GreaterOrEqual(plan.Armors.Count, 14, "each player race should pull default naked armor");
        Assert.GreaterOrEqual(plan.LobbyWaitClipLoads.Count, 14, "hand wait clips per player race");
    }

    [Test]
    public void Preload_scheduler_emits_deduplicated_animator_controller_load()
    {
        var plan = new LobbyRosterAssetPlan();
        plan.AnimatorControllerResourcePaths.Add(LobbyPawnAnimatorSetup.LobbyBasicResourcesPath);
        plan.AnimatorControllerResourcePaths.Add(LobbyPawnAnimatorSetup.LobbyBasicResourcesPath);

        List<LobbyRosterPreloadScheduler.ResourceLoadEntry> queue =
            LobbyRosterPreloadScheduler.BuildDeduplicatedLoadQueue(plan);

        int controllerLoads = 0;
        for (int i = 0; i < queue.Count; i++)
        {
            if (queue[i].LoadKind == LobbyRosterPreloadScheduler.ResourceLoadKind.AnimatorController)
                controllerLoads++;
        }

        Assert.AreEqual(1, controllerLoads);
    }

    [Test]
    public void YieldToRosterBuild_and_Cancel_are_safe_when_idle()
    {
        LobbyRosterLoginWarmup.YieldToRosterBuild();
        LobbyRosterLoginWarmup.Cancel();
        Assert.IsFalse(LobbyRosterLoginWarmup.IsRunning);
    }
}