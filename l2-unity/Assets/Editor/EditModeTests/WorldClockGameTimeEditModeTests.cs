using System.Collections.Generic;
using System.IO;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;

/// <summary>World clock ClientSetTime grace / lobby silence (#1671).</summary>
public sealed class WorldClockGameTimeEditModeTests
{
    readonly List<GameObject> _createdHosts = new();

    [SetUp]
    public void SetUp()
    {
        AppFlow.Reset();
        WorldClock.ResetGameTimeSyncDiagnostics();
        WorldClockPacketServices.Bind(clock: null);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (GameObject host in _createdHosts)
        {
            if (host != null)
                Object.DestroyImmediate(host);
        }

        _createdHosts.Clear();
        WorldClock.ResetGameTimeSyncDiagnostics();
        WorldClock.ResetServerClockForNewSession();
        WorldClockPacketServices.Bind(clock: null);
        AppFlow.Reset();
    }

    WorldClock CreateTestClockHost(string name = "WorldClockTestHost")
    {
        var host = new GameObject(name);
        _createdHosts.Add(host);
        return host.AddComponent<WorldClock>();
    }

    [Test]
    public void Await_policy_silent_in_char_select_before_and_after_grace()
    {
        AppFlow.EnterFrontEndLoading();
        AppFlow.SyncCharSelectPhase();
        WorldClockGameTimeAwait.BeginWorldGrace(100f);

        Assert.IsFalse(WorldClockGameTimeAwait.ShouldLogMissingClientSetTime(
            isPlaying: true,
            hasMobiusServerClock: false,
            alreadyLogged: false,
            phase: AppFlow.Phase.CharSelect,
            unscaledTime: 100f + WorldClockGameTimeAwait.GraceSeconds + 1f));
    }

    [Test]
    public void Await_policy_waits_for_grace_in_world_then_allows_log()
    {
        AppFlow.OnWorldSceneReady();
        float start = 50f;
        WorldClockGameTimeAwait.BeginWorldGrace(start);
        Assert.IsFalse(WorldClockGameTimeAwait.ShouldLogMissingClientSetTime(
            isPlaying: true,
            hasMobiusServerClock: false,
            alreadyLogged: false,
            phase: AppFlow.Phase.World,
            unscaledTime: start + WorldClockGameTimeAwait.GraceSeconds - 0.5f));

        Assert.IsTrue(WorldClockGameTimeAwait.ShouldLogMissingClientSetTime(
            isPlaying: true,
            hasMobiusServerClock: false,
            alreadyLogged: false,
            phase: AppFlow.Phase.World,
            unscaledTime: start + WorldClockGameTimeAwait.GraceSeconds + 0.01f));
    }

    [Test]
    public void Relog_resets_await_state_so_next_world_entry_can_log_again()
    {
        AppFlow.OnWorldSceneReady();
        float firstEntry = 10f;
        WorldClockGameTimeAwait.BeginWorldGrace(firstEntry);
        Assert.IsTrue(WorldClockGameTimeAwait.ShouldLogMissingClientSetTime(
            isPlaying: true,
            hasMobiusServerClock: false,
            alreadyLogged: false,
            phase: AppFlow.Phase.World,
            unscaledTime: firstEntry + WorldClockGameTimeAwait.GraceSeconds + 1f));

        AppFlow.SyncFrontEndFromRelogin();
        WorldClock.ResetGameTimeSyncDiagnostics();

        Assert.IsFalse(WorldClockGameTimeAwait.ShouldLogMissingClientSetTime(
            isPlaying: true,
            hasMobiusServerClock: false,
            alreadyLogged: false,
            phase: AppFlow.Phase.FrontEnd,
            unscaledTime: firstEntry + WorldClockGameTimeAwait.GraceSeconds + 5f));

        AppFlow.OnWorldSceneReady();
        float secondEntry = 200f;
        WorldClockGameTimeAwait.BeginWorldGrace(secondEntry);
        Assert.IsTrue(WorldClockGameTimeAwait.ShouldLogMissingClientSetTime(
            isPlaying: true,
            hasMobiusServerClock: false,
            alreadyLogged: false,
            phase: AppFlow.Phase.World,
            unscaledTime: secondEntry + WorldClockGameTimeAwait.GraceSeconds + 0.01f));
    }

    [Test]
    public void Session_end_reset_clears_mobius_sync_from_prior_ClientSetTime()
    {
        WorldClock clock = CreateTestClockHost();
        WorldClockPacketServices.Bind(clock);

        ClientSetTimeApplyIncomingPacketServices.ApplyClientSetTime(
            new ClientSetTimeNetMsg { GameMinutes = 8 * 60, ClockSpeed = 6 });
        Assert.IsTrue(clock.HasMobiusServerClock);

        WorldClock.ResetServerClockForNewSession();
        Assert.IsFalse(clock.HasMobiusServerClock);
    }

    [Test]
    public void Early_ClientSetTime_before_day_night_is_preserved_on_clock_instance()
    {
        WorldClock clock = CreateTestClockHost();
        WorldClockPacketServices.Bind(clock);

        ClientSetTimeApplyIncomingPacketServices.ApplyClientSetTime(
            new ClientSetTimeNetMsg { GameMinutes = 13 * 60 + 37, ClockSpeed = 6 });

        Assert.IsTrue(clock.HasMobiusServerClock);
        Assert.IsTrue(clock.TryGetMobiusGameHourMinute(out int hour, out int minute));
        Assert.AreEqual(13, hour);
        Assert.AreEqual(37, minute);
    }

    [Test]
    public void EnsurePersistent_returns_null_and_spawns_no_driver_in_edit_mode()
    {
        int beforeDrivers = CountL2ClockDriverObjects();
        WorldClock ensured = WorldClock.EnsurePersistent();
        int afterDrivers = CountL2ClockDriverObjects();
        Assert.IsNull(ensured);
        Assert.AreEqual(beforeDrivers, afterDrivers, "edit mode must not create L2ClockDriver roots");
    }

    [Test]
    public void Persistent_driver_update_invokes_awaiting_log_each_frame_until_synced()
    {
        string path = Path.Combine(Application.dataPath, "Scripts/Rendering/Sky/WorldClock.Format.Core.cs");
        Assert.IsTrue(File.Exists(path), "missing " + path);
        string text = File.ReadAllText(path);
        int persistentBranch = text.IndexOf("if (Application.isPlaying && _persistentDriver)", System.StringComparison.Ordinal);
        Assert.Greater(persistentBranch, 0, "persistent driver Update branch missing");
        int logCall = text.IndexOf("LogAwaitingServerGameTimeOnce();", persistentBranch, System.StringComparison.Ordinal);
        Assert.Greater(logCall, persistentBranch, "awaiting log must run on each persistent-driver Update tick");
        int branchReturn = text.IndexOf("return;", logCall, System.StringComparison.Ordinal);
        Assert.Greater(branchReturn, logCall, "awaiting log must run before leaving the persistent-driver branch");
    }

    static int CountL2ClockDriverObjects()
    {
        int count = 0;
        foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (go.name == "L2ClockDriver")
                count++;
        }

        return count;
    }
}