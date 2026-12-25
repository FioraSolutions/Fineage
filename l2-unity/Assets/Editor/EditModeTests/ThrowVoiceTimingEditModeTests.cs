using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Throw voice starts with the cast's throw phase (MagicShot / MagicThrow / MagicNoTarget), not at the release
/// (HitTime − flight) where the *_shot SFX plays. Casts without a throw phase keep the release cue.
/// </summary>
public sealed class ThrowVoiceTimingEditModeTests
{
    const int CasterId = 4242;
    readonly List<string> _played = new List<string>();
    readonly List<int> _stopped = new List<int>();
    GameObject _root;
    PlayerEntity _caster;

    [SetUp]
    public void SetUp()
    {
        _played.Clear();
        _stopped.Clear();
        SkillCastSound.ThrowVoicePlaySinkForTests = (id, kind) => _played.Add(kind);
        SkillCastSound.ThrowVoiceStopSinkForTests = id => _stopped.Add(id);
        _root = new GameObject("throw-voice-caster");
        _caster = _root.AddComponent<PlayerEntity>();
        _caster.Identity = new EntityIdentity { Id = CasterId };
    }

    [TearDown]
    public void TearDown()
    {
        SkillCastSound.ThrowVoicePlaySinkForTests = null;
        SkillCastSound.ThrowVoiceStopSinkForTests = null;
        SkillCastSound.EndCast(CasterId);
        if (_root != null)
            UnityEngine.Object.DestroyImmediate(_root);
    }

    static SkillExecutionPlan Plan(int skillId, string[] cycle, float[] lengths, int hitMs)
    {
        return SkillExecutionPlanResolver.Build(new SkillPlanRequest(
            skillId, 1, SkillPlanKind.Magic, cycle,
            _ => new SkillPlanTiming(hitMs, 0f, SkillPlanPhaseLength.Clips(lengths), 0f, 1, false, 0, hitMs)));
    }

    // Wind Shackle 1206: tag j = CastEnd + MagicNoTarget.
    static SkillExecutionPlan WindShackle() =>
        Plan(1206, new[] { "CastEnd", "MagicNoTarget" }, new[] { 0.125f, 1.875f }, 1178);

    // Hydro Blast 1235: tag f = CastMid + CastEnd + MagicThrow.
    static SkillExecutionPlan HydroBlast() =>
        Plan(1235, new[] { "CastMid", "CastEnd", "MagicThrow" }, new[] { 2.25f, 0.125f, 1.875f }, 3141);

    MagicSkillUseDto Dto(int skillId, int hitMs)
    {
        var dto = new MagicSkillUseDto();
        dto.InitFromNet(CasterId, 99, skillId, 1, hitMs, hitMs, 0, 0, 0, 0, 0, 0, 0);
        return dto;
    }

    void Begin(int skillId, string kind, float release)
    {
        SkillCastSound.ThrowVoiceBeginForTests(CasterId, _caster, skillId, kind, release);
    }

    [Test]
    public void Two_clip_cast_throw_phase_starts_after_CastEnd()
    {
        SkillExecutionPlan plan = WindShackle();
        Assert.IsTrue(SkillCastSound.TryResolveThrowPhaseStart(plan, out float start));
        Assert.AreEqual(plan.Timing.Cast.PhaseWallEndSeconds, start, 0.0001f);
        Assert.Greater(start, 0f);
        Assert.Less(start, 1.178f);
    }

    [Test]
    public void Three_clip_cast_throw_phase_starts_after_CastEnd()
    {
        SkillExecutionPlan plan = HydroBlast();
        Assert.IsTrue(SkillCastSound.TryResolveThrowPhaseStart(plan, out float start));
        Assert.AreEqual(plan.Timing.Cast.PhaseWallEndSeconds, start, 0.0001f);
        Assert.Greater(start, plan.Timing.Cast.PhaseWallMidSeconds);
    }

    [Test]
    public void Wind_Shackle_plays_throw_voice_when_MagicNoTarget_starts_not_at_release()
    {
        Begin(1206, "Notarget", 1.178f);
        SkillCastSound.OnCastTimelineBuilt(_caster, Dto(1206, 1178), WindShackle());
        SkillCastSound.NotifyCastPhaseStarted(CasterId, "CastEnd");
        Assert.AreEqual(0, _played.Count, "cast phase is not the throw phase");
        SkillCastSound.NotifyCastPhaseStarted(CasterId, "MagicNoTarget");
        CollectionAssert.AreEqual(new[] { "Notarget" }, _played);
        SkillCastSound.ThrowVoiceReleaseForTests(CasterId);
        Assert.AreEqual(1, _played.Count, "release does not replay the throw voice");
    }

    [Test]
    public void Hydro_Blast_plays_throw_voice_when_MagicThrow_starts()
    {
        Begin(1235, "Throw", 3.141f);
        SkillCastSound.OnCastTimelineBuilt(_caster, Dto(1235, 3141), HydroBlast());
        SkillCastSound.NotifyCastPhaseStarted(CasterId, "CastMid");
        SkillCastSound.NotifyCastPhaseStarted(CasterId, "CastEnd");
        Assert.AreEqual(0, _played.Count);
        SkillCastSound.NotifyCastPhaseStarted(CasterId, "MagicThrow");
        CollectionAssert.AreEqual(new[] { "Throw" }, _played);
    }

    [Test]
    public void Throw_phase_is_detected_by_clip_type_not_position()
    {
        Assert.IsTrue(SkillCastSound.IsThrowPhaseClip("MagicShot"));
        Assert.IsTrue(SkillCastSound.IsThrowPhaseClip("MagicThrow"));
        Assert.IsTrue(SkillCastSound.IsThrowPhaseClip("MagicNoTarget"));
        Assert.IsTrue(SkillCastSound.IsThrowPhaseClip("MagicFriend"));
        Assert.IsFalse(SkillCastSound.IsThrowPhaseClip("CastEnd"));
        Assert.IsFalse(SkillCastSound.IsThrowPhaseClip("CastMid"));
        Assert.IsFalse(SkillCastSound.IsThrowPhaseClip("SpAtk01"));
    }

    [Test]
    public void Shot_release_is_still_scheduled_at_hit_minus_flight()
    {
        var delayed = new List<float>();
        Action<float, System.Action> prev = InterludeSfxBridge.PlayDelayed;
        InterludeSfxBridge.PlayDelayed = (d, a) => delayed.Add(d);
        try
        {
            var dto = Dto(1206, 1178);
            try { SkillCastSound.OnMagicSkillUse(_caster, dto); }
            catch (System.Exception) { /* missing streamed clips in EditMode */ }
            Assert.IsTrue(delayed.Exists(d => Mathf.Abs(d - 1.178f) < 0.01f),
                "release timer at HitTime − flight, got [" + string.Join(",", delayed) + "]");
        }
        finally
        {
            InterludeSfxBridge.PlayDelayed = prev;
        }
    }

    [Test]
    public void Exactly_once_when_timer_and_cast_bar_both_release()
    {
        Begin(1206, "Notarget", 1.178f);
        SkillCastSound.OnCastTimelineBuilt(_caster, Dto(1206, 1178), WindShackle());
        SkillCastSound.NotifyCastPhaseStarted(CasterId, "MagicNoTarget");
        SkillCastSound.NotifyCastPhaseStarted(CasterId, "MagicNoTarget");
        SkillCastSound.ThrowVoiceReleaseForTests(CasterId);
        SkillCastSound.ThrowVoiceReleaseForTests(CasterId);
        Assert.AreEqual(1, _played.Count);
    }

    [Test]
    public void Cancel_before_throw_phase_drops_the_voice()
    {
        Begin(1235, "Throw", 3.141f);
        SkillCastSound.OnCastTimelineBuilt(_caster, Dto(1235, 3141), HydroBlast());
        SkillCastSound.EndCast(CasterId, "magic-skill-canceled");
        SkillCastSound.NotifyCastPhaseStarted(CasterId, "MagicThrow");
        SkillCastSound.ThrowVoiceReleaseForTests(CasterId);
        Assert.AreEqual(0, _played.Count);
        Assert.AreEqual(0, _stopped.Count);
    }

    [Test]
    public void Death_before_throw_phase_drops_the_voice()
    {
        Begin(1235, "Throw", 3.141f);
        SkillCastSound.OnCastTimelineBuilt(_caster, Dto(1235, 3141), HydroBlast());
        SkillCastSound.EndCast(CasterId, "die");
        SkillCastSound.NotifyCastPhaseStarted(CasterId, "MagicThrow");
        Assert.AreEqual(0, _played.Count);
    }

    [Test]
    public void New_cast_before_throw_phase_drops_the_old_voice()
    {
        Begin(1235, "Throw", 3.141f);
        SkillCastSound.OnCastTimelineBuilt(_caster, Dto(1235, 3141), HydroBlast());
        Begin(1206, "Notarget", 1.178f);
        SkillCastSound.OnCastTimelineBuilt(_caster, Dto(1206, 1178), WindShackle());
        Assert.AreEqual(0, _played.Count);
        SkillCastSound.NotifyCastPhaseStarted(CasterId, "MagicNoTarget");
        CollectionAssert.AreEqual(new[] { "Notarget" }, _played, "only the new cast's voice");
    }

    [Test]
    public void Cancel_after_throw_phase_stops_the_voice()
    {
        // Nikita (2026-12-25): on cancel / interrupt the cast, skill and voice sounds stop, even if the throw voice started.
        Begin(1235, "Throw", 3.141f);
        SkillCastSound.OnCastTimelineBuilt(_caster, Dto(1235, 3141), HydroBlast());
        SkillCastSound.NotifyCastPhaseStarted(CasterId, "MagicThrow");
        SkillCastSound.EndCast(CasterId, "magic-skill-canceled");
        Assert.AreEqual(1, _played.Count);
        CollectionAssert.AreEqual(new[] { CasterId }, _stopped);
    }

    [Test]
    public void New_cast_after_throw_phase_does_not_stop_the_voice()
    {
        Begin(1235, "Throw", 3.141f);
        SkillCastSound.OnCastTimelineBuilt(_caster, Dto(1235, 3141), HydroBlast());
        SkillCastSound.NotifyCastPhaseStarted(CasterId, "MagicThrow");
        Begin(1206, "Notarget", 1.178f);
        Assert.AreEqual(0, _stopped.Count);
    }

    [Test]
    public void Death_after_throw_phase_stops_the_voice()
    {
        Begin(1235, "Throw", 3.141f);
        SkillCastSound.OnCastTimelineBuilt(_caster, Dto(1235, 3141), HydroBlast());
        SkillCastSound.NotifyCastPhaseStarted(CasterId, "MagicThrow");
        SkillCastSound.EndCast(CasterId, "die");
        CollectionAssert.AreEqual(new[] { CasterId }, _stopped);
    }

    [Test]
    public void Normal_end_does_not_cut_the_playing_throw_voice()
    {
        Begin(1206, "Notarget", 1.178f);
        SkillCastSound.OnCastTimelineBuilt(_caster, Dto(1206, 1178), WindShackle());
        SkillCastSound.NotifyCastPhaseStarted(CasterId, "MagicNoTarget");
        SkillCastSound.ThrowVoiceReleaseForTests(CasterId);
        SkillCastSound.EndCast(CasterId);
        Assert.AreEqual(1, _played.Count);
        Assert.AreEqual(0, _stopped.Count, "release / normal end never stops the throw voice");
    }

    [Test]
    public void Large_dt_past_phase_start_and_release_does_not_play()
    {
        Begin(1206, "Notarget", 1.178f);
        SkillCastSound.ThrowVoiceAgeForTests(CasterId, 1.5f);
        SkillCastSound.OnCastTimelineBuilt(_caster, Dto(1206, 1178), WindShackle());
        SkillCastSound.NotifyCastPhaseStarted(CasterId, "MagicNoTarget");
        Assert.AreEqual(0, _played.Count);
    }

    [Test]
    public void Mid_cast_join_after_throw_start_before_release_plays_immediately()
    {
        SkillExecutionPlan plan = HydroBlast();
        SkillCastSound.TryResolveThrowPhaseStart(plan, out float start);
        Begin(1235, "Throw", 3.141f);
        SkillCastSound.ThrowVoiceAgeForTests(CasterId, (start + 3.141f) * 0.5f);
        SkillCastSound.OnCastTimelineBuilt(_caster, Dto(1235, 3141), plan);
        CollectionAssert.AreEqual(new[] { "Throw" }, _played);
        SkillCastSound.NotifyCastPhaseStarted(CasterId, "MagicThrow");
        Assert.AreEqual(1, _played.Count, "no duplicate when the phase then starts");
    }

    [Test]
    public void Mid_cast_join_after_release_does_not_play()
    {
        Begin(1235, "Throw", 3.141f);
        SkillCastSound.ThrowVoiceAgeForTests(CasterId, 3.3f);
        SkillCastSound.OnCastTimelineBuilt(_caster, Dto(1235, 3141), HydroBlast());
        Assert.AreEqual(0, _played.Count);
    }

    [Test]
    public void Two_consecutive_casts_do_not_leak_state()
    {
        Begin(1206, "Notarget", 1.178f);
        SkillCastSound.OnCastTimelineBuilt(_caster, Dto(1206, 1178), WindShackle());
        SkillCastSound.NotifyCastPhaseStarted(CasterId, "MagicNoTarget");
        SkillCastSound.ThrowVoiceReleaseForTests(CasterId);

        Begin(1235, "Throw", 3.141f);
        SkillCastSound.OnCastTimelineBuilt(_caster, Dto(1235, 3141), HydroBlast());
        Assert.AreEqual(1, _played.Count, "second cast waits for its own throw phase");
        SkillCastSound.NotifyCastPhaseStarted(CasterId, "MagicThrow");
        CollectionAssert.AreEqual(new[] { "Notarget", "Throw" }, _played);
    }

    [Test]
    public void Empty_throw_voice_plays_nothing()
    {
        Begin(1206, "", 1.178f);
        SkillCastSound.OnCastTimelineBuilt(_caster, Dto(1206, 1178), WindShackle());
        SkillCastSound.NotifyCastPhaseStarted(CasterId, "MagicNoTarget");
        SkillCastSound.ThrowVoiceReleaseForTests(CasterId);
        Assert.AreEqual(0, _played.Count);
    }

    [Test]
    public void Cast_without_throw_phase_falls_back_to_release()
    {
        SkillExecutionPlan plan = Plan(3, new[] { "CastEnd" }, new[] { 1f }, 1080);
        Assert.IsFalse(SkillCastSound.TryResolveThrowPhaseStart(plan, out _));
        Begin(3, "Shot", 1.08f);
        SkillCastSound.OnCastTimelineBuilt(_caster, Dto(3, 1080), plan);
        Assert.AreEqual(0, _played.Count, "not before release");
        SkillCastSound.ThrowVoiceReleaseForTests(CasterId);
        CollectionAssert.AreEqual(new[] { "Shot" }, _played);
        SkillCastSound.ThrowVoiceReleaseForTests(CasterId);
        Assert.AreEqual(1, _played.Count);
    }

    [Test]
    public void Instant_release_before_timeline_still_falls_back_once_timeline_is_built()
    {
        SkillExecutionPlan plan = Plan(3633, new[] { "CastEnd" }, new[] { 1f }, 0);
        Begin(3633, "Notarget", 0f);
        SkillCastSound.ThrowVoiceReleaseForTests(CasterId);
        Assert.AreEqual(0, _played.Count, "fallback waits until the timeline decides");
        SkillCastSound.OnCastTimelineBuilt(_caster, Dto(3633, 0), plan);
        CollectionAssert.AreEqual(new[] { "Notarget" }, _played);
    }

    [Test]
    public void Throw_phase_with_throw_phase_is_not_replayed_at_release_when_phase_never_started()
    {
        Begin(1235, "Throw", 3.141f);
        SkillCastSound.OnCastTimelineBuilt(_caster, Dto(1235, 3141), HydroBlast());
        SkillCastSound.ThrowVoiceReleaseForTests(CasterId);
        Assert.AreEqual(0, _played.Count, "release is not a catch-all for a cast that has a throw phase");
    }
}
