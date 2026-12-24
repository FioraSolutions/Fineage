using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;

/// <summary>World clock ClientSetTime grace / lobby silence (#1671).</summary>
public sealed class WorldClockGameTimeEditModeTests
{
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
        WorldClock.ResetGameTimeSyncDiagnostics();
        WorldClockPacketServices.Bind(clock: null);
        AppFlow.Reset();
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
    public void Early_ClientSetTime_before_day_night_is_preserved_on_clock_instance()
    {
        var host = new GameObject("WorldClockTestHost");
        WorldClock clock = host.AddComponent<WorldClock>();
        WorldClockPacketServices.Bind(clock);

        ClientSetTimeApplyIncomingPacketServices.ApplyClientSetTime(
            new ClientSetTimeNetMsg { GameMinutes = 13 * 60 + 37, ClockSpeed = 6 });

        Assert.IsTrue(clock.HasMobiusServerClock);
        Assert.IsTrue(clock.TryGetMobiusGameHourMinute(out int hour, out int minute));
        Assert.AreEqual(13, hour);
        Assert.AreEqual(37, minute);

        Object.DestroyImmediate(host);
    }

    [Test]
    public void EnsurePersistent_does_not_spawn_driver_in_edit_mode()
    {
        var host = new GameObject("ExistingWorldClock");
        WorldClock existing = host.AddComponent<WorldClock>();
        int beforeDrivers = CountL2ClockDriverObjects();
        WorldClock ensured = WorldClock.EnsurePersistent();
        int afterDrivers = CountL2ClockDriverObjects();
        Assert.AreEqual(beforeDrivers, afterDrivers, "edit mode must not create L2ClockDriver roots");
        Assert.AreEqual(existing, ensured);
        Object.DestroyImmediate(host);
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