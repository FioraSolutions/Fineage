using System;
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
    public void Login_screen_warmup_plan_covers_every_race_and_lobby_basic_controller()
    {
        var items = new ItemTable();
        items.Initialize();
        items.CacheItems();
        TablePacketServices.Bind(items: items);

        LobbyRosterAssetPlan plan = LobbyRosterEquipmentCollector.BuildLoginScreenWarmupPlan();
        int raceCount = Enum.GetValues(typeof(CharacterRaceAnimation)).Length;

        Assert.AreEqual(1, plan.AnimatorControllerResourcePaths.Count);
        Assert.AreEqual(
            LobbyRosterEquipmentCollector.LobbyBasicAnimatorResourcesPath,
            plan.AnimatorControllerResourcePaths[0]);
        Assert.GreaterOrEqual(plan.Armors.Count, raceCount, "each race should pull default naked pieces");
        Assert.GreaterOrEqual(plan.LobbyWaitClipLoads.Count, raceCount, "hand wait clips per race");
    }

    [Test]
    public void Preload_scheduler_emits_deduplicated_animator_controller_load()
    {
        var plan = new LobbyRosterAssetPlan();
        plan.AnimatorControllerResourcePaths.Add(LobbyRosterEquipmentCollector.LobbyBasicAnimatorResourcesPath);
        plan.AnimatorControllerResourcePaths.Add(LobbyRosterEquipmentCollector.LobbyBasicAnimatorResourcesPath);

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

    [Test]
    public void OnAuthAllowed_defers_char_select_camera_until_roster_build()
    {
        string source = System.IO.File.ReadAllText(
            UnityEngine.Application.dataPath
            + "/Scripts/Game/Manager/LobbyFlowController.Zone.Core.cs");
        Assert.IsFalse(
            source.Contains("LoginCamera.SwitchCamera(\"CharSelect\")"),
            "OnAuthAllowed must not unconditionally switch to the character hall");
        Assert.IsTrue(
            source.Contains("IsLobbyRosterPresentationPending"),
            "OnAuthAllowed should switch immediately only when roster presentation is not in flight");
        string buildSource = System.IO.File.ReadAllText(
            UnityEngine.Application.dataPath
            + "/Scripts/Game/Character/CharacterSelector.Lobby.Build.cs");
        Assert.IsTrue(
            buildSource.Contains("LobbyCharSelectHallPresentation.TrySwitchToCharSelectHall"),
            "roster build must switch the hall camera when the pass completes");
    }
}