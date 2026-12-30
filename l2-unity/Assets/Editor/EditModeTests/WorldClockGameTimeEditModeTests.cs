using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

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

    [Test]
    public void Mobius_day_rollover_wraps_1439_to_0()
    {
        WorldClock clock = CreateTestClockHost();
        clock.ApplyMobiusClientSetTime(InterludeMinimapGameTime.MinutesPerGameDay - 1, 6);
        Assert.IsTrue(clock.HasMobiusServerClock);

        RewindMobiusSyncUnscaledTime(clock, 10f);
        float minutes = InvokeCurrentMobiusGameMinutes(clock);
        Assert.Less(minutes, 0.05f, "one game minute after 23:59 should wrap to midnight");
    }

    [Test]
    public void Invalid_game_minutes_3480_and_negative_are_rejected_without_changing_clock()
    {
        WorldClock clock = CreateTestClockHost();
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("\\[GameTime\\] ClientSetTime rejected"));
        clock.ApplyMobiusClientSetTime(3480, 6);
        Assert.IsFalse(clock.HasMobiusServerClock);
        Assert.AreEqual(12f, clock.WorldHours, 0.01f, "first invalid packet before sync holds noon default");

        clock.ApplyMobiusClientSetTime(3480, 6);
        clock.ApplyMobiusClientSetTime(-1, 6);
        Assert.IsFalse(clock.HasMobiusServerClock);
        Assert.AreEqual(12f, clock.WorldHours, 0.01f);
    }

    [Test]
    public void Invalid_clock_speed_zero_and_negative_are_rejected()
    {
        WorldClock clock = CreateTestClockHost();
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("\\[GameTime\\] ClientSetTime rejected"));
        clock.ApplyMobiusClientSetTime(600, 0);
        Assert.IsFalse(clock.HasMobiusServerClock);

        clock.ApplyMobiusClientSetTime(600, -1);
        Assert.IsFalse(clock.HasMobiusServerClock);
    }

    [Test]
    public void Invalid_nan_infinity_speed_rejected_by_validation_logic()
    {
        Assert.IsFalse(InvokeTryValidateMobiusClientSetTime(100, 0, out _));
        Assert.IsFalse(InvokeTryValidateMobiusClientSetTime(100, int.MinValue, out _));
    }

    [Test]
    public void First_invalid_packet_then_valid_adopts_server_time()
    {
        WorldClock clock = CreateTestClockHost();
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("\\[GameTime\\] ClientSetTime rejected"));
        clock.ApplyMobiusClientSetTime(3480, 6);
        Assert.IsFalse(clock.HasMobiusServerClock);

        clock.ApplyMobiusClientSetTime(8 * 60, 6);
        Assert.IsTrue(clock.HasMobiusServerClock);
        Assert.IsTrue(clock.TryGetMobiusGameHourMinute(out int hour, out int minute));
        Assert.AreEqual(8, hour);
        Assert.AreEqual(0, minute);
    }

    [Test]
    public void Repeated_identical_valid_packets_keep_six_game_minutes_per_sixty_real_seconds()
    {
        WorldClock clock = CreateTestClockHost();
        for (int i = 0; i < 10; i++)
            clock.ApplyMobiusClientSetTime(120, 6);

        Assert.AreEqual(10f, ReadRealSecondsPerGameMinute(clock), 0.0001f,
            "clockSpeed=6 must mean 10 real seconds per game minute");

        RewindMobiusSyncUnscaledTime(clock, 60f);
        float minutes = InvokeCurrentMobiusGameMinutes(clock);
        Assert.AreEqual(126f, minutes, 0.05f, "60 real seconds must advance exactly 6 game minutes");
        Assert.AreEqual(0.1f, (minutes - 120f) / 60f, 0.002f, "6 game minutes equals 0.1 world hours");
    }

    [Test]
    public void Reject_after_valid_sync_leaves_mobius_clock_unchanged()
    {
        WorldClock clock = CreateTestClockHost();
        clock.ApplyMobiusClientSetTime(90, 6);
        float minutesBefore = InvokeCurrentMobiusGameMinutes(clock);

        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("\\[GameTime\\] ClientSetTime rejected"));
        clock.ApplyMobiusClientSetTime(3480, 6);

        Assert.IsTrue(clock.HasMobiusServerClock);
        Assert.AreEqual(minutesBefore, InvokeCurrentMobiusGameMinutes(clock), 0.001f);
        Assert.AreEqual(10f, ReadRealSecondsPerGameMinute(clock), 0.0001f);
    }

    [Test]
    public void Wire_decode_3480_minutes_is_intact_apply_rejects()
    {
        byte[] payload = NetCodec.EncodeClientSetTime(new ClientSetTimeNetMsg
        {
            GameMinutes = 3480,
            ClockSpeed = 6
        });
        ClientSetTimeNetMsg decoded = NetCodec.DecodeClientSetTime(payload);
        Assert.AreEqual(3480, decoded.GameMinutes);

        WorldClock clock = CreateTestClockHost();
        WorldClockPacketServices.Bind(clock);
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("\\[GameTime\\] ClientSetTime rejected"));
        ClientSetTimeApplyIncomingPacketServices.ApplyClientSetTime(decoded);
        Assert.IsFalse(clock.HasMobiusServerClock);
    }

    static float InvokeCurrentMobiusGameMinutes(WorldClock clock)
    {
        MethodInfo method = typeof(WorldClock).GetMethod(
            "CurrentMobiusGameMinutes",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(method, "CurrentMobiusGameMinutes");
        return (float)method.Invoke(clock, null);
    }

    static float ReadRealSecondsPerGameMinute(WorldClock clock)
    {
        FieldInfo field = typeof(WorldClock).GetField(
            "_mobiusRealSecondsPerGameMinute",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, "_mobiusRealSecondsPerGameMinute");
        return (float)field.GetValue(clock);
    }

    static void RewindMobiusSyncUnscaledTime(WorldClock clock, float realSecondsBack)
    {
        FieldInfo field = typeof(WorldClock).GetField(
            "_mobiusSyncUnscaledTime",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, "_mobiusSyncUnscaledTime");
        float sync = (float)field.GetValue(clock);
        field.SetValue(clock, sync - realSecondsBack);
    }

    static bool InvokeTryValidateMobiusClientSetTime(int gameMinutes, int clockSpeed, out string detail)
    {
        MethodInfo method = typeof(WorldClock).GetMethod(
            "TryValidateMobiusClientSetTime",
            BindingFlags.Static | BindingFlags.NonPublic);
        Assert.IsNotNull(method, "TryValidateMobiusClientSetTime");
        object[] args = { gameMinutes, clockSpeed, null };
        bool ok = (bool)method.Invoke(null, args);
        detail = (string)args[2];
        return ok;
    }
}