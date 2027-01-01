using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Throw voice (*_throw) plays once at cast release (HitTime − flight) with *_shot — Interlude TriggerShot /
/// AnimNotify_AttackShot. Pending voice is dropped on cancel / death / supersede before release; a completed end
/// before release must not block the release voice (flight = 0 self-casts).
/// </summary>
public sealed class ThrowVoiceTimingEditModeTests
{
    const int CasterId = 4242;
    readonly List<string> _played = new List<string>();
    readonly List<int> _stopped = new List<int>();
    readonly List<(float delay, Action action)> _delayed = new List<(float, Action)>();
    Action<float, Action> _previousDelayed;
    Action<float, Action> _previousDelayedScaled;
    GameObject _root;
    PlayerEntity _caster;
    ulong _nextPipelineGen = 1;

    [SetUp]
    public void SetUp()
    {
        SkillCastEndLedger.ClearAll();
        _nextPipelineGen = 1;
        _played.Clear();
        _stopped.Clear();
        _delayed.Clear();
        _previousDelayed = InterludeSfxBridge.PlayDelayed;
        _previousDelayedScaled = InterludeSfxBridge.PlayDelayedScaled;
        InterludeSfxBridge.PlayDelayed = (d, a) => _delayed.Add((d, a));
        InterludeSfxBridge.PlayDelayedScaled = (d, a) => _delayed.Add((d, a));
        SkillCastSound.ThrowVoicePlaySinkForTests = (id, kind) => _played.Add(kind);
        SkillCastSound.ThrowVoiceStopSinkForTests = id => _stopped.Add(id);
        _root = new GameObject("throw-voice-caster");
        _caster = _root.AddComponent<PlayerEntity>();
        _caster.Identity = new EntityIdentity { Id = CasterId };
        DomainPacketServices.Bind(localPlayer: _caster);
    }

    [TearDown]
    public void TearDown()
    {
        InterludeSfxBridge.PlayDelayed = _previousDelayed;
        InterludeSfxBridge.PlayDelayedScaled = _previousDelayedScaled;
        SkillCastSound.ThrowVoicePlaySinkForTests = null;
        SkillCastSound.ThrowVoiceStopSinkForTests = null;
        SkillCastSound.EndCast(CasterId);
        SkillCastEndLedger.ClearAll();
        DomainPacketServices.Bind(localPlayer: null);
        if (_root != null)
            UnityEngine.Object.DestroyImmediate(_root);
    }

    [OneTimeSetUp]
    public void BindTables() => EditModeSkillgrp.Bind();

    static SkillExecutionPlan Plan(int skillId, string[] cycle, float[] lengths, int hitMs)
    {
        return SkillExecutionPlanResolver.Build(new SkillPlanRequest(
            skillId, 1, SkillPlanKind.Magic, cycle,
            _ => new SkillPlanTiming(hitMs, 0f, SkillPlanPhaseLength.Clips(lengths), 0f, 1, false, 0, hitMs)));
    }

    MagicSkillUseDto Dto(int skillId, int hitMs)
    {
        var dto = new MagicSkillUseDto();
        dto.InitFromNet(CasterId, 99, skillId, 1, hitMs, hitMs, 0, 0, 0, 0, 0, 0, 0);
        return dto;
    }

    void BeginMagicSound(int skillId, int hitMs)
    {
        EditModeWindStrike1177Voice.ConfigureHumanMageCaster(_caster);
        Func<string, AudioClip> previousLoad = InterludeSfxBridge.LoadClip;
        InterludeSfxBridge.LoadClip = path =>
            path != null && path.Contains("SkillVoice") ? AudioClip.Create("voice-stub", 100, 1, 1000, false) : previousLoad(path);
        try
        {
            var dto = Dto(skillId, hitMs);
            EditModeWindStrike1177Voice.ExpectCastVoiceFromGrp(skillId);
            SkillCastSound.OnMagicSkillUse(_caster, dto);
            BindEditModePipelineCast(skillId);
            var plan = Plan(skillId, new[] { "MagicNoTarget", "MagicShot" }, new[] { 0.4f, 0.4f, 0.9f }, hitMs);
            _caster.ApplyCastTiming(skillId, plan.Timing);
        }
        finally
        {
            InterludeSfxBridge.LoadClip = previousLoad;
        }
    }

    /// <summary>Production binds pipeline cast after audio; PlayRelease requires non-zero castGen (#3122).</summary>
    void BindEditModePipelineCast(int skillId) =>
        SkillCastEndLedger.BindPipelineCast(CasterId, _nextPipelineGen++, skillId);

    void Begin(int skillId, string kind, float release)
    {
        SkillCastSound.ThrowVoiceBeginForTests(CasterId, _caster, skillId, kind, release);
        int gen = SkillCastSound.ScheduleGenerationForTests(CasterId);
        SkillCastEndLedger.BeginAudioCast(CasterId, gen, skillId);
        SkillCastEndLedger.NoteNewCast(CasterId);
        BindEditModePipelineCast(skillId);
    }

    void Release() => SkillCastSound.ThrowVoiceReleaseForTests(CasterId);

    [Test]
    public void Launched_then_cancel_before_local_release_never_plays_voice()
    {
        Begin(1235, "Throw", 3.141f);
        Assert.IsTrue(SkillCastEndLedger.MarkReleasedFromLaunched(CasterId, 1235));
        SkillCastSound.EndCast(CasterId, "magic-skill-canceled");
        Release();
        Assert.AreEqual(0, _played.Count);
        Assert.IsTrue(SkillCastSound.ThrowVoiceDroppedForTests(CasterId));
    }

    [Test]
    public void Launched_then_death_before_local_release_never_plays_voice()
    {
        Begin(1235, "Throw", 3.141f);
        Assert.IsTrue(SkillCastEndLedger.MarkReleasedFromLaunched(CasterId, 1235));
        SkillCastSound.EndCast(CasterId, "die");
        Release();
        Assert.AreEqual(0, _played.Count);
    }

    [Test]
    public void Launched_then_normal_release_plays_voice_once()
    {
        Begin(1235, "Throw", 3.141f);
        Assert.IsTrue(SkillCastEndLedger.MarkReleasedFromLaunched(CasterId, 1235));
        SkillCastSound.PlayReleaseForTests(CasterId, _caster, "", "Throw", "timer");
        CollectionAssert.AreEqual(new[] { "Throw" }, _played);
        SkillCastSound.PlayReleaseForTests(CasterId, _caster, "", "Throw", "timer");
        Assert.AreEqual(1, _played.Count);
    }

    [Test]
    public void Old_release_timer_after_new_cast_does_not_play_old_or_consume_new()
    {
        BeginMagicSound(1235, 3141);
        Assert.GreaterOrEqual(_delayed.Count, 1);
        Action oldRelease = _delayed[0].action;
        int countAfterFirst = _delayed.Count;

        BeginMagicSound(1206, 1178);
        Assert.Greater(_delayed.Count, countAfterFirst);

        oldRelease();
        Assert.AreEqual(0, _played.Count, "superseded cast release timer is a no-op");

        Action newRelease = _delayed[_delayed.Count - 1].action;
        LogAssert.Expect(LogType.Error, new Regex("\\[SkillCastSound\\] missing clip .* skill=1206 phase=shot"));
        newRelease();
        CollectionAssert.AreEqual(new[] { "Notarget" }, _played);
    }

    [Test]
    public void Voice_plays_at_release_when_timeline_never_built()
    {
        Begin(1235, "Throw", 3.141f);
        Assert.AreEqual(0, _played.Count);
        Release();
        CollectionAssert.AreEqual(new[] { "Throw" }, _played);
    }

    [Test]
    public void Voice_without_shot_sfx_still_plays_at_release()
    {
        Begin(10, "Throw", 2.5f);
        Release();
        CollectionAssert.AreEqual(new[] { "Throw" }, _played);
    }

    [Test]
    public void Hydro_Blast_nothing_at_throw_phase_start_voice_once_at_release()
    {
        SkillExecutionPlan plan = Plan(1235, new[] { "CastMid", "CastEnd", "MagicThrow" },
            new[] { 2.25f, 0.125f, 1.875f }, 3141);
        float release = 3.141f;
        float throwStart = plan.Timing.Cast.PhaseWallEndSeconds;
        Assert.Less(throwStart, release);

        Begin(1235, "Throw", release);
        Assert.AreEqual(0, _played.Count, "MagicThrow phase start must not play throw voice");
        SkillCastSound.PlayReleaseForTests(CasterId, _caster, "", "Throw", "timer");
        CollectionAssert.AreEqual(new[] { "Throw" }, _played);
    }

    [Test]
    public void Wind_Shackle_nothing_at_MagicNoTarget_start_voice_at_release()
    {
        float release = 1.178f;
        Begin(1206, "Notarget", release);
        Assert.AreEqual(0, _played.Count);
        Release();
        CollectionAssert.AreEqual(new[] { "Notarget" }, _played);
    }

    [Test]
    public void Zero_flight_completed_before_release_still_plays_voice_once()
    {
        Begin(3633, "Notarget", 0f);
        SkillCastSound.EndCastWithReason(CasterId, SkillCastEndReason.Completed, "completed");
        Assert.IsFalse(SkillCastSound.ThrowVoiceDroppedForTests(CasterId));
        Release();
        CollectionAssert.AreEqual(new[] { "Notarget" }, _played);
        Assert.AreEqual(1, _played.Count);
    }

    [Test]
    public void Stale_server_cancel_after_launched_still_plays_once_at_release()
    {
        Begin(1235, "Throw", 3.141f);
        Assert.IsTrue(SkillCastEndLedger.MarkReleasedFromLaunched(CasterId, 1235));
        SkillCastSound.EndCast(CasterId, "abort-local");
        SkillCastEndLedger.NoteLocalAbort(CasterId);
        Begin(1206, "Notarget", 1.178f);
        Assert.IsTrue(SkillCastEndLedger.ConsumeStaleServerCancel(CasterId));
        Release();
        CollectionAssert.AreEqual(new[] { "Notarget" }, _played);
    }

    [Test]
    public void Timer_and_cast_bar_both_release_play_voice_once()
    {
        Begin(1206, "Notarget", 1.178f);
        Release();
        Release();
        Assert.AreEqual(1, _played.Count);
    }

    [Test]
    public void Cancel_before_release_drops_pending_voice()
    {
        Begin(1235, "Throw", 3.141f);
        SkillCastSound.EndCast(CasterId, "magic-skill-canceled");
        Release();
        Assert.AreEqual(0, _played.Count);
    }

    [Test]
    public void Death_after_release_stops_playing_voice()
    {
        Begin(1235, "Throw", 3.141f);
        Release();
        SkillCastSound.EndCast(CasterId, "die");
        CollectionAssert.AreEqual(new[] { CasterId }, _stopped);
    }

    [Test]
    public void Normal_end_after_release_does_not_cut_voice()
    {
        Begin(1206, "Notarget", 1.178f);
        Release();
        SkillCastSound.EndCastWithReason(CasterId, SkillCastEndReason.Completed, "completed");
        Assert.AreEqual(1, _played.Count);
        Assert.AreEqual(0, _stopped.Count);
    }

    [Test]
    public void Cancel_after_release_does_not_stop_throw_tail()
    {
        Begin(1235, "Throw", 3.141f);
        Release();
        SkillCastEndLedger.MarkReleased(CasterId);
        SkillCastSound.EndCast(CasterId, "magic-skill-canceled");
        Assert.AreEqual(1, _played.Count);
        Assert.AreEqual(0, _stopped.Count);
    }

    [Test]
    public void Empty_throw_kind_plays_nothing_at_release()
    {
        Begin(1206, "", 1.178f);
        Release();
        Assert.AreEqual(0, _played.Count);
    }

    [Test]
    public void Shot_release_timer_still_scheduled_at_plan_release_wall()
    {
        BeginMagicSound(1206, 1178);
        float delay = _delayed[_delayed.Count - 1].delay;
        var plan = Plan(1206, new[] { "MagicNoTarget", "MagicShot" }, new[] { 0.4f, 0.4f, 0.9f }, 1178);
        float expected = SkillTimelinePlanResolver.ReleaseNotifyMilliseconds(plan.Timing) / 1000f;
        Assert.AreEqual(expected, delay, 0.05f);
    }

    [Test]
    public void Cast_bar_empty_completes_without_driving_release()
    {
        BeginMagicSound(1206, 1178);
        Assert.Greater(_delayed.Count, 0);
        SkillCastSound.NotifyLocalCastBarFinished();
        Assert.AreEqual(0, _played.Count, "cast bar must not invoke PlayRelease");
        Assert.IsFalse(SkillCastSound.ThrowVoiceDroppedForTests(CasterId));
        LogAssert.Expect(LogType.Error, new Regex("\\[SkillCastSound\\] missing clip .* skill=1206 phase=shot"));
        _delayed[0].action.Invoke();
        Assert.Greater(_played.Count, 0, "backup timer still plays release voice");
    }
}