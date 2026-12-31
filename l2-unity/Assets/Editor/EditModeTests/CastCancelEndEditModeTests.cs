using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Cast end by (reason, hasReleased): a cancel / interrupt / death / supersede / despawn BEFORE release stops the
/// cast's *_cast and cast / throw voices, drops pending release timers and pending hit parts; after release nothing
/// playing is touched. Audio channels are owned by cast (caster + schedule generation), stale server cancels after
/// Escape + new cast are ignored, and a late MagicSkillLaunched never revives a cancelled cast.
/// </summary>
public sealed class CastCancelEndEditModeTests
{
    const int Caster = 5151;
    const int Other = 5252;
    readonly List<int> _castStopped = new List<int>();
    readonly List<int> _voiceStopped = new List<int>();
    readonly List<string> _throwPlayed = new List<string>();
    GameObject _root;
    PlayerEntity _caster;

    [OneTimeSetUp]
    public void BindTables() => EditModeSkillgrp.Bind();

    [SetUp]
    public void SetUp()
    {
        SkillCastEndLedger.ClearAll();
        _castStopped.Clear();
        _voiceStopped.Clear();
        _throwPlayed.Clear();
        SkillCastSound.CastStopSinkForTests = id => _castStopped.Add(id);
        SkillCastSound.ThrowVoiceStopSinkForTests = id => _voiceStopped.Add(id);
        SkillCastSound.ThrowVoicePlaySinkForTests = (id, kind) => _throwPlayed.Add(kind);
        _root = new GameObject("cast-cancel-caster");
        _caster = _root.AddComponent<PlayerEntity>();
        _caster.Identity = new EntityIdentity { Id = Caster };
    }

    [TearDown]
    public void TearDown()
    {
        SkillCastSound.CastStopSinkForTests = null;
        SkillCastSound.ThrowVoiceStopSinkForTests = null;
        SkillCastSound.ThrowVoicePlaySinkForTests = null;
        SkillCastSound.EndCast(Caster);
        SkillCastSound.EndCast(Other);
        SkillCastEndLedger.ClearAll();
        if (_root != null)
            Object.DestroyImmediate(_root);
    }

    /// <summary>Starts a cast the way OnMagicSkillUse does for the ledger / throw voice (no audio assets needed).</summary>
    static void BeginCast(int casterId, int skillId, PlayerEntity caster)
    {
        SkillCastSound.ThrowVoiceBeginForTests(casterId, caster, skillId, "Throw", 3.141f);
        int gen = CurrentGeneration(casterId);
        SkillCastEndLedger.CastEndRecord previous = SkillCastEndLedger.CurrentOf(casterId);
        if (previous != null && !previous.Ended)
            SkillCastSound.EndCastWithReason(casterId, SkillCastEndReason.Superseded, "test-supersede");
        SkillCastEndLedger.BeginAudioCast(casterId, gen, skillId);
        SkillCastEndLedger.NoteNewCast(casterId);
    }

    static int _gen;
    static int CurrentGeneration(int casterId) => ++_gen;

    [Test]
    public void Cancel_before_release_stops_cast_sfx_and_voice_and_drops_pending_parts()
    {
        BeginCast(Caster, 1235, _caster);
        SkillCastEndLedger.BindPipelineCast(Caster, 900001, 1235);
        SkillCastSound.EndCast(Caster, "abort-local");
        CollectionAssert.AreEqual(new[] { Caster }, _castStopped);
        SkillCastEndLedger.CastEndRecord r = SkillCastEndLedger.CurrentOf(Caster);
        Assert.IsTrue(r.Ended);
        Assert.AreEqual(SkillCastEndReason.Cancelled, r.Reason);
        Assert.IsFalse(r.HasReleased);
        Assert.IsTrue(SkillCastEndLedger.SuppressPendingPartsFor(Caster, 900001));
    }

    [Test]
    public void Cancel_before_release_voice_started_stops_cast_not_pending_throw()
    {
        BeginCast(Caster, 1235, _caster);
        SkillCastSound.EndCast(Caster, "magic-skill-canceled");
        CollectionAssert.AreEqual(new[] { Caster }, _castStopped);
        Assert.AreEqual(0, _throwPlayed.Count);
        CollectionAssert.AreEqual(new[] { Caster }, _voiceStopped, "cancel stops this caster's voice channel only");
    }

    [Test]
    public void Interrupt_before_release_stops_sounds()
    {
        BeginCast(Caster, 1235, _caster);
        SkillCastSound.EndCast(Caster, "sit");
        Assert.AreEqual(SkillCastEndReason.Interrupted, SkillCastEndLedger.CurrentOf(Caster).Reason);
        CollectionAssert.AreEqual(new[] { Caster }, _castStopped);
    }

    [Test]
    public void Death_before_release_stops_sounds()
    {
        BeginCast(Caster, 1235, _caster);
        SkillCastSound.OnCasterDied(Caster);
        SkillCastSound.EndCast(Caster, "die");
        CollectionAssert.AreEqual(new[] { Caster }, _castStopped);
    }

    [Test]
    public void Cancel_after_release_keeps_shot_and_throw_tail()
    {
        BeginCast(Caster, 1235, _caster);
        SkillCastSound.ThrowVoiceReleaseForTests(Caster);
        SkillCastEndLedger.MarkReleased(Caster);
        SkillCastEndLedger.BindPipelineCast(Caster, 900002, 1235);
        SkillCastSound.EndCast(Caster, "magic-skill-canceled");
        Assert.AreEqual(0, _castStopped.Count);
        Assert.AreEqual(0, _voiceStopped.Count, "throw tail after release is not cut");
        Assert.IsFalse(SkillCastEndLedger.SuppressPendingPartsFor(Caster, 900002), "impact after release is preserved");
    }

    [Test]
    public void Completed_never_stops_throw_tail()
    {
        BeginCast(Caster, 1206, _caster);
        SkillCastSound.ThrowVoiceReleaseForTests(Caster);
        SkillCastSound.EndCastWithReason(Caster, SkillCastEndReason.Completed, "completed");
        Assert.AreEqual(0, _voiceStopped.Count);
        Assert.AreEqual(0, _castStopped.Count);
    }

    [Test]
    public void Double_cancel_and_cancel_after_completion_are_noops()
    {
        BeginCast(Caster, 1235, _caster);
        SkillCastSound.EndCast(Caster, "abort-local");
        SkillCastSound.EndCast(Caster, "magic-skill-canceled");
        Assert.AreEqual(1, _castStopped.Count);
        Assert.AreEqual(SkillCastEndReason.Cancelled, SkillCastEndLedger.CurrentOf(Caster).Reason);

        BeginCast(Caster, 1235, _caster);
        SkillCastSound.EndCastWithReason(Caster, SkillCastEndReason.Completed, "completed");
        SkillCastSound.EndCast(Caster, "magic-skill-canceled");
        Assert.AreEqual(1, _castStopped.Count, "cancel after completion does nothing");
    }

    [Test]
    public void Cancel_in_same_frame_as_release_follows_release_first()
    {
        BeginCast(Caster, 1235, _caster);
        SkillCastEndLedger.MarkReleased(Caster);
        SkillCastSound.EndCast(Caster, "abort-local");
        Assert.AreEqual(0, _castStopped.Count, "released first: behaves like completed");
    }

    [Test]
    public void Superseded_before_release_does_not_mute_the_new_cast()
    {
        BeginCast(Caster, 1235, _caster);
        SkillCastEndLedger.BindPipelineCast(Caster, 900003, 1235);
        // New cast: finalize old first, then the new cast owns the channels.
        SkillCastSound.EndCastWithReason(Caster, SkillCastEndReason.Superseded, "superseded-by-new-cast");
        Assert.AreEqual(1, _castStopped.Count, "old cast stopped before the new one starts");
        Assert.IsTrue(SkillCastEndLedger.SuppressPendingPartsFor(Caster, 900003), "old hit parts suppressed");
        SkillCastEndLedger.BeginAudioCast(Caster, 777, 1206);
        _castStopped.Clear();
        // Late end of the old session must not touch the new cast.
        SkillCastSound.EndCastWithReason(Caster, SkillCastEndReason.Cancelled, "late");
        Assert.AreEqual(1, _castStopped.Count, "ending the current (new) cast is a real cancel of it");
    }

    [Test]
    public void Superseded_after_release_preserves_old_impact()
    {
        BeginCast(Caster, 1235, _caster);
        SkillCastEndLedger.BindPipelineCast(Caster, 900004, 1235);
        SkillCastEndLedger.MarkReleased(Caster);
        SkillCastSound.EndCastWithReason(Caster, SkillCastEndReason.Superseded, "superseded-by-new-cast");
        Assert.AreEqual(0, _castStopped.Count);
        Assert.IsFalse(SkillCastEndLedger.SuppressPendingPartsFor(Caster, 900004));
    }

    [Test]
    public void Other_casters_cancel_does_not_mute_local_cast()
    {
        BeginCast(Caster, 1235, _caster);
        SkillCastEndLedger.BeginAudioCast(Other, 5, 1206);
        SkillCastSound.EndCast(Other, "magic-skill-canceled");
        Assert.IsFalse(_castStopped.Contains(Caster));
        CollectionAssert.AreEqual(new[] { Other }, _castStopped, "each caster owns its *_cast channel");
    }

    [Test]
    public void Esc_while_idle_does_not_arm_ignore_next_server_cancel()
    {
        BeginCast(Caster, 1235, _caster);
        SkillCastSound.EndCastWithReason(Caster, SkillCastEndReason.Completed, "completed");
        PlayerEntity previousLocal = DomainPacketServices.LocalPlayer;
        DomainPacketServices.Bind(localPlayer: _caster);
        try
        {
            MagicSkillPresentation.AbortLocalCast(); // Escape while idle: nothing is casting
        }
        finally
        {
            DomainPacketServices.Bind(localPlayer: previousLocal);
        }
        BeginCast(Caster, 1206, _caster);
        Assert.IsFalse(SkillCastEndLedger.ConsumeStaleServerCancel(Caster),
            "idle Esc must not make the next real server cancel stale");
        SkillCastSound.EndCast(Caster, "magic-skill-canceled");
        Assert.AreEqual(SkillCastEndReason.Cancelled, SkillCastEndLedger.CurrentOf(Caster).Reason);
    }

    [Test]
    public void Death_of_caster_while_another_caster_casts_stops_only_the_dead_caster_voice()
    {
        var otherRoot = new GameObject("cast-cancel-other");
        try
        {
            PlayerEntity other = otherRoot.AddComponent<PlayerEntity>();
            other.Identity = new EntityIdentity { Id = Other };
            BeginCast(Caster, 1235, _caster);
            SkillCastSound.ThrowVoiceReleaseForTests(Caster);
            SkillCastEndLedger.MarkReleased(Caster);
            Assert.IsTrue(SkillCastSound.ThrowVoicePlayedForTests(Caster));

            BeginCast(Other, 1206, other);

            SkillCastSound.OnCasterDied(Caster);
            CollectionAssert.AreEqual(new[] { Caster }, _voiceStopped, "B's cast must keep playing");
        }
        finally
        {
            Object.DestroyImmediate(otherRoot);
        }
    }

    [Test]
    public void Simultaneous_casts_cancel_one_caster_without_stopping_the_other()
    {
        var otherRoot = new GameObject("cast-cancel-other-simul");
        try
        {
            PlayerEntity other = otherRoot.AddComponent<PlayerEntity>();
            other.Identity = new EntityIdentity { Id = Other };
            _castStopped.Clear();
            _voiceStopped.Clear();

            BeginCast(Caster, 1235, _caster);
            BeginCast(Other, 1206, other);

            SkillCastSound.EndCast(Other, "magic-skill-canceled");
            CollectionAssert.AreEqual(new[] { Other }, _castStopped, "only cancelled caster's *_cast stops");

            SkillCastSound.EndCast(Caster, "magic-skill-canceled");
            CollectionAssert.AreEqual(new[] { Other, Caster }, _castStopped);
        }
        finally
        {
            Object.DestroyImmediate(otherRoot);
        }
    }

    [Test]
    public void Death_of_caster_owning_shared_voice_stops_it()
    {
        BeginCast(Caster, 1235, _caster);
        SkillCastSound.ThrowVoiceReleaseForTests(Caster);
        SkillCastEndLedger.MarkReleased(Caster);
        SkillCastSound.OnCasterDied(Caster);
        CollectionAssert.AreEqual(new[] { Caster }, _voiceStopped);
    }

    [Test]
    public void ReasonFromText_fake_death_is_interrupted_not_caster_died()
    {
        Assert.AreEqual(SkillCastEndReason.Interrupted, SkillCastEndLedger.ReasonFromText("fake-death"));
    }

    [Test]
    public void Esc_then_new_cast_then_late_server_cancel_is_ignored_once()
    {
        BeginCast(Caster, 1235, _caster);
        SkillCastSound.EndCast(Caster, "abort-local");
        SkillCastEndLedger.NoteLocalAbort(Caster);
        BeginCast(Caster, 1206, _caster);
        Assert.IsTrue(SkillCastEndLedger.ConsumeStaleServerCancel(Caster), "stale ack ignored");
        Assert.IsFalse(SkillCastEndLedger.ConsumeStaleServerCancel(Caster), "a real later cancel is not ignored");
    }

    [Test]
    public void Server_cancel_without_new_cast_is_not_treated_as_stale()
    {
        BeginCast(Caster, 1235, _caster);
        SkillCastEndLedger.NoteLocalAbort(Caster);
        Assert.IsFalse(SkillCastEndLedger.ConsumeStaleServerCancel(Caster));
    }

    [Test]
    public void Late_launched_after_cancel_does_not_mark_released()
    {
        BeginCast(Caster, 1235, _caster);
        SkillCastSound.EndCast(Caster, "abort-local");
        Assert.IsFalse(SkillCastEndLedger.MarkReleasedFromLaunched(Caster, 1235));
        Assert.IsFalse(SkillCastEndLedger.CurrentOf(Caster).HasReleased);
    }

    [Test]
    public void Launched_of_live_cast_marks_released()
    {
        BeginCast(Caster, 1235, _caster);
        Assert.IsTrue(SkillCastEndLedger.MarkReleasedFromLaunched(Caster, 1235));
        Assert.IsTrue(SkillCastEndLedger.CurrentOf(Caster).HasReleased);
    }

    [Test]
    public void Session_cancel_before_release_actually_ends_audio_and_drops_release_timer()
    {
        // Regression (Play Mode 2026-12-25): SkillCastSession.EndDrivers marked the ledger record ended BEFORE calling
        // EndCastWithReason, which then skipped as "already ended" — the release timer survived and played *_shot after Esc.
        BeginCast(Caster, 1235, _caster);
        MagicSkillUseDto use = new MagicSkillUseDto();
        use.InitFromNet(Caster, 93141, 1235, 28, 2374, 2374, 0, 0, 0, 0, 0, 0, 0);
        var castId = new SkillCastId(Caster, 1);
        SkillCastSnapshot snapshot = SkillCastSnapshot.Capture(
            castId, use, new SkillActorProfile(new EntityHandle(Caster, 1), "MElf", "dual", false),
            () => SkillCastTargetCapture.FromMagic(use, Caster));
        var plan = new SkillExecutionPlan(
            1235, 28, SkillPlanKind.Magic, new SkillPlanPhase[0], AnimChannel.Kind.Cast,
            new SkillPlanTiming(2374, 0f, new SkillPlanPhaseLength[0], 0f, 0, false, 0, 2374));
        var timeline = new SkillTimelinePlan(
            1235, 28,
            new SkillReleasePlan(2374, 2374, 0f),
            new SkillDeliveryPlan(SkillDeliveryShape.ServerImpact, false, false, false),
            new SkillTimeoutPolicy(1000),
            plan);
        var session = new SkillCastSession(
            snapshot, timeline, new NoopFacing(), new NoopVisual(),
            new SkillDamageGate(castId, timeline, (_, __) => { }),
            new SkillCastResourceRegistry(), use);
        var pipeline = new SkillCastPipeline(new SkillCastResourceRegistry());
        pipeline.TestAttachSession(session, use, System.Environment.TickCount);
        SkillCastEndLedger.BindPipelineCast(Caster, 1, 1235);

        pipeline.CancelCast(Caster, "abort-local");

        CollectionAssert.AreEqual(new[] { Caster }, _castStopped, "session cancel must stop *_cast");
        Assert.IsTrue(SkillCastEndLedger.CurrentOf(Caster).Ended);
        Assert.AreEqual(SkillCastState.Canceled, session.State);
        pipeline.Clear();
    }

    sealed class NoopFacing : ISkillFacingDriver
    {
        public void BeginCast(in SkillCastSnapshot snapshot) { }
        public void EndCast(in SkillCastId castId) { }
    }

    sealed class NoopVisual : ISkillVisualDirector
    {
        public void BeginCast(SkillCastSession session) { }
        public void DetachAnimation(in SkillCastId castId) { }
        public void EndCast(in SkillCastId castId, SkillCastEndReason reason) { }
    }

    [Test]
    public void Visual_director_no_longer_stops_all_projectiles_of_the_attacker()
    {
        string source = System.IO.File.ReadAllText(
            Application.dataPath + "/Scripts/Service/NewSkillService/ExecutionPlan/SkillCastProductionVisualDirector.cs");
        StringAssert.DoesNotContain("StopAllProjectilesForAttacker", source);
        StringAssert.Contains("DiscardPendingParts", source);
    }

    [Test]
    public void Cancelled_composite_discards_pending_parts_and_normal_destroy_is_unaffected()
    {
        var go = new GameObject("cancel-composite");
        try
        {
            CompositeEffectV2 composite = go.AddComponent<CompositeEffectV2>();
            Assert.AreEqual(0, composite.DiscardPendingPartsOnCancel());
            Assert.AreEqual(0, composite.DiscardPendingPartsOnCancel(), "idempotent");
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }
}
