using System.Text.RegularExpressions;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Refs #1841: playtest triage for Sonic Focus (skill 8). Fast sky, target drift, and apparent mob loss
/// shared one client mechanism — invalid zone <c>ClientSetTime</c> (e.g. 3480 minutes) was modulo-normalized
/// and retargeted <see cref="WorldClock.WorldHours"/> every packet, which drives day/night and celestial visuals.
/// TargetStatusWnd and SpAtk06 have dedicated fixtures; this file guards clock/cast invariants for the cast path.
/// </summary>
public sealed class SonicFocus1841RegressionEditModeTests
{
    const int SonicFocusSkillId = 8;
    const int LocalObjectId = 184_100;
    const int PlaytestInvalidGameMinutes = 3480;
    const int PlaytestBurstCount = 128;

    readonly System.Collections.Generic.List<GameObject> _hosts = new();

    [OneTimeSetUp]
    public void BindTables() => EditModeSkillgrp.Bind();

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
        foreach (GameObject host in _hosts)
        {
            if (host != null)
                Object.DestroyImmediate(host);
        }

        _hosts.Clear();
        WorldClock.ResetGameTimeSyncDiagnostics();
        WorldClock.ResetServerClockForNewSession();
        WorldClockPacketServices.Bind(clock: null);
        AppFlow.Reset();
        Time.timeScale = 1f;
    }

    WorldClock CreateClockHost()
    {
        var host = new GameObject("SonicFocus1841Clock");
        _hosts.Add(host);
        WorldClock clock = host.AddComponent<WorldClock>();
        WorldClockPacketServices.Bind(clock);
        return clock;
    }

    [Test]
    public void Playtest_burst_invalid_ClientSetTime_does_not_retarget_world_hours()
    {
        WorldClock clock = CreateClockHost();
        float hoursBefore = clock.WorldHours;
        float dayBefore = clock.Clock.dayRatio + clock.Clock.brightRatio;

        LogAssert.Expect(LogType.Error, new Regex("\\[GameTime\\] ClientSetTime rejected"));
        for (int i = 0; i < PlaytestBurstCount; i++)
            clock.ApplyMobiusClientSetTime(PlaytestInvalidGameMinutes, 6);

        Assert.IsFalse(clock.HasMobiusServerClock,
            "burst invalid packets must not establish Mobius sync");
        Assert.AreEqual(hoursBefore, clock.WorldHours, 0.02f,
            "invalid ClientSetTime must not jump WorldHours (sky / day-night)");
        Assert.AreEqual(dayBefore, clock.Clock.dayRatio + clock.Clock.brightRatio, 0.02f,
            "day lighting mix must stay stable (mobs must not plunge into erroneous night culling)");
        Assert.AreEqual(1f, Time.timeScale, "Unity time scale is never part of this pipeline");
    }

    [Test]
    public void Wire_apply_reject_during_sonic_focus_self_cast_keeps_clock_at_noon_default()
    {
        WorldClock clock = CreateClockHost();
        MagicSkillUseDto use = SelfCast(SonicFocusSkillId);
        Assert.AreEqual(SkillPlanKind.Physical, SkillExecutionPlanResolver.PlayerCastKindOf(use),
            "Sonic Focus is a self phys charge, not a magic projectile cast");

        byte[] payload = NetCodec.EncodeClientSetTime(new ClientSetTimeNetMsg
        {
            GameMinutes = PlaytestInvalidGameMinutes,
            ClockSpeed = 6
        });
        ClientSetTimeNetMsg decoded = NetCodec.DecodeClientSetTime(payload);
        WorldClockPacketServices.Bind(clock);
        LogAssert.Expect(LogType.Error, new Regex("\\[GameTime\\] ClientSetTime rejected"));
        ClientSetTimeApplyIncomingPacketServices.ApplyClientSetTime(decoded);

        Assert.IsFalse(clock.HasMobiusServerClock);
        Assert.AreEqual(12f, clock.WorldHours, 0.05f);
        Assert.AreEqual(1f, Time.timeScale);
    }

    [Test]
    public void Sonic_focus_visual_catalog_resolves_mo_8_without_world_clock_side_effects()
    {
        WorldClock clock = CreateClockHost();
        float hoursBefore = clock.WorldHours;

        SkillVisualCatalog catalog = SkillVisualRuntime.Catalog();
        SkillVisualResolution visual = catalog.Resolve(SonicFocusSkillId, 1, _ => true);
        Assert.AreEqual(SkillVisualStatus.Ready, visual.Status, "Sonic Focus (skill.mo.8) must resolve from the Interlude catalog");

        LogAssert.Expect(LogType.Error, new Regex("\\[GameTime\\] ClientSetTime rejected"));
        clock.ApplyMobiusClientSetTime(PlaytestInvalidGameMinutes, 6);
        Assert.AreEqual(hoursBefore, clock.WorldHours, 0.02f);
    }

    static MagicSkillUseDto SelfCast(int skillId)
    {
        Skillgrp row = TablePacketServices.SkillGrps.GetSkill(skillId, 1);
        Assert.NotNull(row, "skillgrp for Sonic Focus");
        int hitMs = Mathf.RoundToInt((float)(row.HitTime * 1000.0));
        int castMs = hitMs + 500;
        var use = new MagicSkillUseDto();
        use.InitFromNet(LocalObjectId, LocalObjectId, skillId, 1, hitMs, castMs, 0, 0, 0, 0, 0, 0, 0);
        return use;
    }
}