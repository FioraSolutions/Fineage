using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2838: cast release SFX uses the animation clock (Time.time), plan release wall, anim + backup single-play, cancel
/// invalidates backup, cast bar completes without driving release.
/// </summary>
public sealed class CastSoundReleaseSyncEditModeTests
{
    const int CasterId = 8372838;
    const int TargetId = 99001;

    readonly List<string> _playedVoice = new List<string>();
    readonly List<(float delay, Action action)> _scaledDelayed = new List<(float, Action)>();
    Action<float, Action> _previousScaled;
    Action<float, Action> _previousDelayed;
    GameObject _root;
    PlayerEntity _caster;
    ulong _nextPipelineGen = 1;

    [SetUp]
    public void SetUp()
    {
        SkillCastEndLedger.ClearAll();
        _playedVoice.Clear();
        _scaledDelayed.Clear();
        _nextPipelineGen = 1;
        _previousScaled = InterludeSfxBridge.PlayDelayedScaled;
        _previousDelayed = InterludeSfxBridge.PlayDelayed;
        InterludeSfxBridge.PlayDelayedScaled = (d, a) => _scaledDelayed.Add((d, a));
        InterludeSfxBridge.PlayDelayed = (d, a) => _scaledDelayed.Add((d, a));
        SkillCastSound.ThrowVoicePlaySinkForTests = (_, kind) => _playedVoice.Add(kind);
        _root = new GameObject("cast-sound-sync-caster");
        _caster = _root.AddComponent<PlayerEntity>();
        _caster.Identity = new EntityIdentity { Id = CasterId };
        DomainPacketServices.Bind(localPlayer: _caster);
    }

    [TearDown]
    public void TearDown()
    {
        InterludeSfxBridge.PlayDelayedScaled = _previousScaled;
        InterludeSfxBridge.PlayDelayed = _previousDelayed;
        SkillCastSound.ThrowVoicePlaySinkForTests = null;
        SkillCastSound.EndCast(CasterId);
        SkillCastEndLedger.ClearAll();
        DomainPacketServices.Bind(localPlayer: null);
        if (_root != null)
            UnityEngine.Object.DestroyImmediate(_root);
    }

    [OneTimeSetUp]
    public void BindTables() => EditModeSkillgrp.Bind();

    static SkillExecutionPlan Plan(int skillId, int hitMs, float shotClipSec)
    {
        float mid = shotClipSec * 0.35f;
        float end = shotClipSec * 0.35f;
        float shotEvt = shotClipSec * 0.3f;
        return SkillExecutionPlanResolver.Build(new SkillPlanRequest(
            skillId, 1, SkillPlanKind.Magic,
            new[] { "MagicNoTarget", "MagicShot" },
            _ => new SkillPlanTiming(
                hitMs, 0f,
                SkillPlanPhaseLength.Clips(new[] { mid, end, shotClipSec }),
                shotEvt, 1, false, 0, hitMs)));
    }

    static MagicSkillUseDto Use(int skillId, int hitMs)
    {
        var dto = new MagicSkillUseDto();
        dto.InitFromNet(CasterId, TargetId, skillId, 1, hitMs, hitMs, 0, 0, 0, 0, 0, 0, 0);
        return dto;
    }

    float ExpectedReleaseSec(SkillPlanTiming timing) =>
        SkillTimelinePlanResolver.ReleaseNotifyMilliseconds(timing) / 1000f;

    void BeginLocalCast(int skillId, int hitMs, float shotClipSec)
    {
        EditModeWindStrike1177Voice.ConfigureHumanMageCaster(_caster);
        var plan = Plan(skillId, hitMs, shotClipSec);
        float expectedRelease = ExpectedReleaseSec(plan.Timing);
        var dto = Use(skillId, hitMs);
        Func<string, AudioClip> previousLoad = InterludeSfxBridge.LoadClip;
        InterludeSfxBridge.LoadClip = path =>
            path != null && path.Contains("SkillVoice") ? AudioClip.Create("voice-stub", 100, 1, 1000, false) : previousLoad(path);
        try
        {
            EditModeWindStrike1177Voice.ExpectCastVoiceFromGrp(skillId);
            SkillCastSound.OnMagicSkillUse(_caster, dto);
            SkillCastEndLedger.BindPipelineCast(CasterId, _nextPipelineGen++, skillId);
            _caster.ApplyCastTiming(skillId, plan.Timing);
            Assert.AreEqual(1, _scaledDelayed.Count, "local cast defers release to plan timing");
            Assert.AreEqual(expectedRelease, _scaledDelayed[0].delay, 0.02f, "backup delay matches plan release wall");
        }
        finally
        {
            InterludeSfxBridge.LoadClip = previousLoad;
        }
    }

    void InvokeBackupTimer()
    {
        Assert.Greater(_scaledDelayed.Count, 0);
        _scaledDelayed[0].action.Invoke();
    }

    [Test]
    public void Fast_cast_backup_uses_plan_release_wall()
    {
        BeginLocalCast(1206, 600, 0.55f);
    }

    [Test]
    public void Normal_cast_backup_uses_plan_release_wall()
    {
        BeginLocalCast(1206, 1178, 1.1f);
    }

    [Test]
    public void Slow_cast_backup_uses_plan_release_wall()
    {
        BeginLocalCast(1206, 2800, 1.8f);
    }

    /// <summary>
    /// Plan timing often arrives after OnMagicSkillUse (PresentLocal → intention → ExecuteCast). Backup delay must be
    /// the remaining wall from the audio cast start, not the full plan wall from ApplyCastTiming.
    /// </summary>
    [Test]
    public void Plan_timing_after_packet_uses_remaining_release_wall()
    {
        const float gapSec = 0.22f;
        int skillId = 1206;
        int hitMs = 1178;
        EditModeWindStrike1177Voice.ConfigureHumanMageCaster(_caster);
        var plan = Plan(skillId, hitMs, 1.1f);
        float releaseWall = ExpectedReleaseSec(plan.Timing);
        var dto = Use(skillId, hitMs);
        Func<string, AudioClip> previousLoad = InterludeSfxBridge.LoadClip;
        InterludeSfxBridge.LoadClip = path =>
            path != null && path.Contains("SkillVoice") ? AudioClip.Create("voice-stub", 100, 1, 1000, false) : previousLoad(path);
        try
        {
            EditModeWindStrike1177Voice.ExpectCastVoiceFromGrp(skillId);
            SkillCastSound.OnMagicSkillUse(_caster, dto);
            BackdatePendingCastStart(CasterId, gapSec);
            _scaledDelayed.Clear();
            SkillCastEndLedger.BindPipelineCast(CasterId, _nextPipelineGen++, skillId);
            _caster.ApplyCastTiming(skillId, plan.Timing);
            Assert.AreEqual(1, _scaledDelayed.Count, "release backup is scheduled once when plan timing lands");
            float expectedRemaining = Mathf.Max(0f, releaseWall - gapSec);
            Assert.AreEqual(expectedRemaining, _scaledDelayed[0].delay, 0.03f,
                "backup must fire at the original cast-start release wall, not plan-time + full wall");
        }
        finally
        {
            InterludeSfxBridge.LoadClip = previousLoad;
        }
    }

    static void BackdatePendingCastStart(int casterId, float secondsEarlier)
    {
        FieldInfo pendingField = typeof(SkillCastSound).GetField("_pending", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(pendingField, "_pending field");
        var dict = pendingField.GetValue(null) as System.Collections.IDictionary;
        Assert.NotNull(dict, "_pending dict");
        Assert.IsTrue(dict.Contains(casterId), "pending cast exists");
        Type pendingType = typeof(SkillCastSound).GetNestedType("PendingCast", BindingFlags.NonPublic);
        Assert.NotNull(pendingType, "PendingCast type");
        FieldInfo startField = pendingType.GetField("StartTime");
        Assert.NotNull(startField, "StartTime field");
        object pending = dict[casterId];
        float start = (float)startField.GetValue(pending);
        startField.SetValue(pending, start - secondsEarlier);
    }

    [Test]
    public void Anim_and_backup_fire_release_voice_once()
    {
        BeginLocalCast(1206, 1178, 1.1f);
        LogAssert.Expect(LogType.Error, new Regex("\\[SkillCastSound\\] missing clip .* skill=1206 phase=shot"));
        SkillCastSound.NotifyReleaseFromAnimation(CasterId);
        InvokeBackupTimer();
        Assert.AreEqual(1, _playedVoice.Count, "throw voice must play only once across anim + backup");
    }

    [Test]
    public void Cancel_invalidates_backup_timer()
    {
        BeginLocalCast(1206, 1178, 1.1f);
        SkillCastSound.EndCast(CasterId, "magic-skill-canceled");
        LogAssert.Expect(LogType.Error, new Regex("\\[SkillCastSound\\] missing clip .* skill=1206 phase=shot"));
        InvokeBackupTimer();
        Assert.AreEqual(0, _playedVoice.Count, "canceled cast backup must not play release");
    }

    [Test]
    public void Cast_bar_finishes_without_playing_release_when_sound_missing()
    {
        BeginLocalCast(1206, 1178, 1.1f);
        Assert.AreEqual(0, _playedVoice.Count, "no release before bar empty");
        SkillCastSound.NotifyLocalCastBarFinished();
        Assert.AreEqual(0, _playedVoice.Count, "cast bar must not drive PlayRelease");
        InvokeBackupTimer();
        Assert.Greater(_playedVoice.Count, 0, "backup still releases after bar completed");
    }
}