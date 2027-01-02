using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// PR 1 (Foundation) of the unified Interlude skill cast pipeline: immutable snapshots, timeline plan, damage gate,
/// and cast session/coordinator lifecycle. No production entry-point wiring yet.
/// </summary>
public sealed class UnifiedSkillCastPipelineFoundationEditModeTests
{
    const int ObjectId = 920001;
    const int OtherTarget = 920002;
    const int WindStrike = 1177;
    const int SonicBlaster = 6;
    const int PowerStrike = 3;
    const int PetSkill = 4261;

    SkillCastResourceRegistry _resources;
    SkillCastCoordinator _coordinator;
    int _deliverCount;

    [OneTimeSetUp]
    public void BindSkillgrp()
    {
        EditModeSkillgrp.Bind();
        EditModeAnimTween.Bind();
    }

    [OneTimeTearDown]
    public void UnbindTables() => EditModeAnimTween.Unbind();

    [SetUp]
    public void SetUp()
    {
        _deliverCount = 0;
        _resources = new SkillCastResourceRegistry();
        _coordinator = new SkillCastCoordinator(_resources, CreateGate);
        CastLease.Clear();
        AnimChannel.Clear();
    }

    [TearDown]
    public void TearDown()
    {
        _coordinator.Clear();
        CastLease.Clear();
        AnimChannel.Clear();
    }

    ISkillDamageGate CreateGate(SkillCastId id, SkillTimelinePlan plan) =>
        new SkillDamageGate(id, plan, (_, __) => _deliverCount++);

    #region Identity and snapshots

    [Test]
    public void DifferentGenerationIsDifferentCast()
    {
        var first = new SkillCastId(ObjectId, 1);
        var second = new SkillCastId(ObjectId, 2);
        Assert.AreNotEqual(first, second);
        Assert.IsFalse(first.Equals(second));
    }

    [Test]
    public void SnapshotIsImmutable()
    {
        MagicSkillUseDto magic = Use(WindStrike, ObjectId, 1200, OtherTarget);
        SkillCastId id = new SkillCastId(ObjectId, 1);
        var profile = new SkillActorProfile(new EntityHandle(ObjectId, 1), "MFighter", "dual", false);
        SkillCastSnapshot snap = SkillCastSnapshot.Capture(
            id, magic, profile, () => SkillCastTargetCapture.FromMagic(magic, ObjectId));
        Assert.AreEqual(OtherTarget, snap.Target.TargetObjectId);

        magic.InitFromNet(ObjectId, ObjectId, WindStrike, 1, 1200, 1200, 0, 0, 0, 0, 0, 0, 0);
        Assert.AreEqual(OtherTarget, snap.Target.TargetObjectId, "snapshot must not track live MagicSkillUse mutations");
    }

    [Test]
    public void DoesNotReadCurrentSelection()
    {
        MagicSkillUseDto magic = Use(WindStrike, ObjectId, 1200, OtherTarget);
        int reads = 0;
        SkillCastSnapshot snap = SkillCastSnapshot.Capture(
            new SkillCastId(ObjectId, 1),
            magic,
            new SkillActorProfile(new EntityHandle(ObjectId, 1), "MFighter", "dual", false),
            () =>
            {
                reads++;
                return SkillCastTargetCapture.FromMagic(magic, ObjectId);
            });
        Assert.AreEqual(1, reads);
        Assert.AreEqual(SkillTargetKind.Entity, snap.Target.Kind);
    }

    #endregion

    #region SkillTimelinePlan

    [Test]
    public void Timeline_magic_wind_strike_is_server_impact_or_projectile_from_timing_only()
    {
        using SkillPlanRealTiming fixture = new SkillPlanRealTiming(ObjectId, "MFighter");
        MagicSkillUseDto use = fixture.Use(WindStrike, 1200, 2500, OtherTarget, 1);
        SkillPlanKind kind = SkillExecutionPlanResolver.PlayerCastKindOf(use);
        AnimationCombo combo = SkillExecutionPlanResolver.CastComboOf(use);
        SkillExecutionPlan plan = fixture.Build(use, kind, combo.GetAnimCycle(), () => DualBody(fixture));
        SkillCastSnapshot snap = Snapshot(use, 1, false);
        SkillTimelinePlan timeline = SkillTimelinePlanResolver.Build(snap, plan);
        Assert.IsTrue(
            timeline.Delivery.Shape == SkillDeliveryShape.ServerImpact ||
            timeline.Delivery.Shape == SkillDeliveryShape.Projectile);
        Assert.Greater(timeline.Release.ServerHitMs, 0);
    }

    [Test]
    public void Timeline_physical_sonic_blaster_uses_animation_contact()
    {
        using SkillPlanRealTiming fixture = new SkillPlanRealTiming(ObjectId, "MFighter");
        int hitMs = SkillgrpHitMs(SonicBlaster);
        int castMs = SkillgrpCastMs(SonicBlaster, hitMs);
        MagicSkillUseDto use = fixture.Use(SonicBlaster, hitMs, castMs, OtherTarget, 1);
        SkillPlanKind kind = SkillExecutionPlanResolver.PlayerCastKindOf(use);
        AnimationCombo combo = SkillExecutionPlanResolver.CastComboOf(use);
        SkillExecutionPlan plan = fixture.Build(use, kind, combo.GetAnimCycle(), () => DualBody(fixture));
        SkillTimelinePlan timeline = SkillTimelinePlanResolver.Build(Snapshot(use, 1, false), plan);
        Assert.AreEqual(SkillDeliveryShape.AnimationContact, timeline.Delivery.Shape);
        Assert.IsTrue(timeline.Delivery.UsesAnimationContact);
        Assert.IsTrue(timeline.Delivery.UsesProjectile, "Sonic Blaster Mix06 swing plus catalog flight");
        Assert.Greater(timeline.Release.FlightMs, 0f);
    }

    [Test]
    public void Timeline_creature_skill_shares_delivery_rules_from_plan_phases()
    {
        using SkillPlanRealTiming fixture = new SkillPlanRealTiming(ObjectId, "MFighter");
        MagicSkillUseDto use = fixture.Use(PetSkill, 1000, 2000, OtherTarget, 1);
        SkillPlanKind kind = SkillExecutionPlanResolver.PlayerCastKindOf(use);
        AnimationCombo combo = SkillExecutionPlanResolver.CastComboOf(use);
        SkillExecutionPlan plan = fixture.Build(use, kind, combo.GetAnimCycle(), () => DualBody(fixture));
        SkillTimelinePlan timeline = SkillTimelinePlanResolver.Build(Snapshot(use, 1, true), plan);
        Assert.IsNotNull(timeline.Delivery);
        Assert.AreEqual(plan.SkillId, timeline.SkillId);
    }

    [Test]
    public void Timeline_instant_hit_time_is_instant_when_no_combat_phase()
    {
        string[] emptyCycle = { "none" };
        SkillExecutionPlan plan = SkillExecutionPlanResolver.Build(new SkillPlanRequest(
            WindStrike, 1, SkillPlanKind.Magic, emptyCycle,
            _ => new SkillPlanTiming(0, 0f, SkillPlanPhaseLength.Clips(Array.Empty<float>()), 0f, 1, false, 0, 0)));
        SkillTimelinePlan timeline = SkillTimelinePlanResolver.Build(
            Snapshot(Use(WindStrike, ObjectId, 0, ObjectId), 1, false), plan);
        Assert.AreEqual(SkillDeliveryShape.Instant, timeline.Delivery.Shape);
    }

    #endregion

    #region SkillDamageGate

    [Test]
    public void DamageGate_rows_before_impact_delivers_once_at_impact_wall()
    {
        SkillDamageGate gate = Gate(SkillDeliveryShape.AnimationContact);
        gate.NotifyRowsReceived(100);
        gate.NotifyReleaseOrImpact(500);
        Assert.AreEqual(1, _deliverCount);
        gate.NotifyRowsReceived(900);
        gate.NotifyReleaseOrImpact(900);
        Assert.AreEqual(1, _deliverCount, "duplicate signals are ignored");
    }

    [Test]
    public void DamageGate_impact_before_rows_delivers_once_when_rows_arrive()
    {
        SkillDamageGate gate = Gate(SkillDeliveryShape.ServerImpact);
        gate.NotifyReleaseOrImpact(800);
        Assert.AreEqual(0, _deliverCount);
        gate.NotifyRowsReceived(1200);
        Assert.AreEqual(1, _deliverCount);
    }

    [Test]
    public void DamageGate_timeout_cancels_when_neither_signal_completes()
    {
        SkillDamageGate gate = Gate(SkillDeliveryShape.ServerImpact);
        gate.NotifyReleaseOrImpact(100);
        gate.TickTimeout(100 + 60000);
        Assert.IsTrue(gate.IsCanceled);
        Assert.AreEqual(0, _deliverCount);
    }

    [Test]
    public void DamageGate_cancel_before_delivery_blocks_fire()
    {
        SkillDamageGate gate = Gate(SkillDeliveryShape.AnimationContact);
        gate.Cancel();
        gate.NotifyRowsReceived(50);
        gate.NotifyReleaseOrImpact(50);
        Assert.AreEqual(0, _deliverCount);
    }

    [Test]
    public void DamageGate_preempt_preserves_authorized_pending_hit()
    {
        SkillDamageGate gate = Gate(SkillDeliveryShape.AnimationContact);
        gate.NotifyRowsReceived(200);
        gate.Preempt();
        Assert.AreEqual(0, _deliverCount, "impact not seen yet");
        gate.NotifyReleaseOrImpact(400);
        Assert.AreEqual(1, _deliverCount, "preempt detaches animation only; the hit still delivers");
        Assert.IsFalse(gate.IsCanceled);
    }

    #endregion

    #region SkillCastSession / Coordinator

    [Test]
    public void ReleaseIsIdempotent()
    {
        RecordingVisual visual = new RecordingVisual();
        SkillCastSession session = StartSession(visual, WindStrike, OtherTarget);
        session.NotifyReleased(300);
        SkillCastState afterFirst = session.State;
        session.NotifyReleased(900);
        Assert.AreEqual(afterFirst, session.State, "NotifyReleased is idempotent after the first release");
        Assert.IsTrue(
            afterFirst == SkillCastState.InFlight || afterFirst == SkillCastState.AwaitingImpact,
            "Wind Strike with catalog flight is in flight until impact; without flight it awaits impact");
    }

    [Test]
    public void CancelReleasesOwnedResources()
    {
        RecordingVisual visual = new RecordingVisual();
        SkillCastSession session = StartSession(visual, WindStrike, OtherTarget);
        Assert.IsTrue(CastLease.IsHeldBy(ObjectId));
        session.Cancel();
        Assert.IsFalse(CastLease.IsHeldBy(ObjectId));
        Assert.AreEqual(1, visual.EndCount);
    }

    [Test]
    public void PreemptDetachesAnimationOnly()
    {
        RecordingVisual visual = new RecordingVisual();
        SkillCastSession session = StartSession(visual, SonicBlaster, OtherTarget);
        session.Preempt();
        Assert.IsTrue(session.AnimationDetached);
        Assert.AreEqual(1, visual.DetachCount);
        Assert.AreNotEqual(SkillCastState.Canceled, session.State);
    }

    [Test]
    public void ExceptionInStartReleasesLeaseAndChannel()
    {
        var throwingVisual = new RecordingVisual { ThrowOnBegin = true };
        SkillCastId id = _coordinator.NewCastId(ObjectId);
        MagicSkillUseDto use = Use(WindStrike, ObjectId, 2000, OtherTarget);
        SkillTimelinePlan timeline = BuildTimeline(use);
        Assert.Throws<InvalidOperationException>(() =>
            _coordinator.StartCast(
                SkillCastSnapshot.Capture(id, use, Actor(false), () => SkillCastTargetCapture.FromMagic(use, ObjectId)),
                timeline,
                new RecordingFacing(),
                throwingVisual,
                use));
        Assert.IsFalse(CastLease.IsHeldBy(ObjectId));
        Assert.IsFalse(_resources.IsHeld(id));
        Assert.IsFalse(_coordinator.TryGet(id, out _), "faulted Start must not leave a dangling coordinator session");
    }

    [Test]
    public void Coordinator_same_generation_different_casters_do_not_collide()
    {
        const int otherCaster = 920003;
        RecordingVisual visualA = new RecordingVisual();
        RecordingVisual visualB = new RecordingVisual();
        var idA = new SkillCastId(ObjectId, 1);
        var idB = new SkillCastId(otherCaster, 1);
        MagicSkillUseDto useA = Use(WindStrike, ObjectId, 1200, OtherTarget);
        MagicSkillUseDto useB = Use(WindStrike, otherCaster, 1200, ObjectId);
        SkillTimelinePlan timeline = BuildTimeline(useA);

        SkillCastSession sessionA = _coordinator.StartCast(
            SkillCastSnapshot.Capture(idA, useA, Actor(false), () => SkillCastTargetCapture.FromMagic(useA, ObjectId)),
            timeline,
            new RecordingFacing(),
            visualA,
            useA);
        SkillCastSession sessionB = _coordinator.StartCast(
            SkillCastSnapshot.Capture(idB, useB, Actor(false), () => SkillCastTargetCapture.FromMagic(useB, otherCaster)),
            timeline,
            new RecordingFacing(),
            visualB,
            useB);

        Assert.AreNotSame(sessionA, sessionB);
        Assert.IsTrue(_coordinator.TryGet(idA, out SkillCastSession gotA) && ReferenceEquals(gotA, sessionA));
        Assert.IsTrue(_coordinator.TryGet(idB, out SkillCastSession gotB) && ReferenceEquals(gotB, sessionB));
        Assert.IsFalse(_coordinator.TryGet(new SkillCastId(otherCaster, 99), out _));
    }

    [Test]
    public void PruneStale_cancels_evicted_sessions_for_same_caster_only()
    {
        const int otherCaster = 920004;
        RecordingVisual firstVisual = new RecordingVisual();
        RecordingVisual otherCasterVisual = new RecordingVisual();
        SkillCastId firstId = _coordinator.NewCastId(ObjectId);
        SkillCastId otherId = _coordinator.NewCastId(otherCaster);
        MagicSkillUseDto useFirst = Use(WindStrike, ObjectId, 1500, OtherTarget);
        MagicSkillUseDto useOther = Use(WindStrike, otherCaster, 1500, ObjectId);
        MagicSkillUseDto useSecond = Use(WindStrike, ObjectId, 1500, OtherTarget);
        SkillTimelinePlan timeline = BuildTimeline(useFirst);

        _coordinator.StartCast(
            SkillCastSnapshot.Capture(firstId, useFirst, Actor(false), () => SkillCastTargetCapture.FromMagic(useFirst, ObjectId)),
            timeline,
            new RecordingFacing(),
            firstVisual,
            useFirst);
        _coordinator.StartCast(
            SkillCastSnapshot.Capture(otherId, useOther, Actor(false), () => SkillCastTargetCapture.FromMagic(useOther, otherCaster)),
            timeline,
            new RecordingFacing(),
            otherCasterVisual,
            useOther);

        SkillCastId secondGen = _coordinator.NewCastId(ObjectId);
        RecordingVisual secondVisual = new RecordingVisual();
        _coordinator.StartCast(
            SkillCastSnapshot.Capture(secondGen, useSecond, Actor(false), () => SkillCastTargetCapture.FromMagic(useSecond, ObjectId)),
            timeline,
            new RecordingFacing(),
            secondVisual,
            useSecond);

        Assert.AreEqual(1, firstVisual.EndCount, "superseded session must tear down drivers");
        Assert.AreEqual(0, otherCasterVisual.EndCount, "PruneStale must not cancel another caster's session");
        Assert.IsFalse(_coordinator.TryGet(firstId, out _));
        Assert.IsTrue(_coordinator.TryGet(otherId, out _));
        Assert.IsTrue(_coordinator.TryGet(secondGen, out _));
    }

    [Test]
    public void CompleteReleasesEveryLease()
    {
        RecordingVisual visual = new RecordingVisual();
        SkillCastSession session = StartSession(visual, PowerStrike, OtherTarget);
        Assert.IsTrue(_resources.IsHeld(session.CastId));
        session.Complete();
        Assert.IsFalse(_resources.IsHeld(session.CastId));
        Assert.IsFalse(CastLease.IsHeldBy(ObjectId));
        Assert.AreEqual(1, visual.EndCount);
    }

    #endregion

    #region Helpers

    SkillDamageGate Gate(SkillDeliveryShape shape)
    {
        var plan = new SkillTimelinePlan(
            1,
            1,
            new SkillReleasePlan(1000, 800, shape == SkillDeliveryShape.Projectile ? 200f : 0f),
            new SkillDeliveryPlan(shape, true, shape == SkillDeliveryShape.AnimationContact, shape == SkillDeliveryShape.Projectile),
            new SkillTimeoutPolicy(5000),
            MinimalPlan());
        return new SkillDamageGate(new SkillCastId(ObjectId, 99), plan, (_, __) => _deliverCount++);
    }

    static SkillExecutionPlan MinimalPlan() =>
        SkillExecutionPlanResolver.Build(new SkillPlanRequest(
            1, 1, SkillPlanKind.Magic, new[] { "none" },
            _ => new SkillPlanTiming(1000, 0f, SkillPlanPhaseLength.Clips(Array.Empty<float>()), 0f, 1, false, 0, 2000)));

    SkillCastSession StartSession(RecordingVisual visual, int skillId, int targetId)
    {
        int hitMs = SkillgrpHitMs(skillId);
        SkillCastId id = _coordinator.NewCastId(ObjectId);
        MagicSkillUseDto use = Use(skillId, ObjectId, hitMs, targetId);
        SkillTimelinePlan timeline = BuildCoordinatorTimeline(use);
        return _coordinator.StartCast(
            SkillCastSnapshot.Capture(id, use, Actor(false), () => SkillCastTargetCapture.FromMagic(use, ObjectId)),
            timeline,
            new RecordingFacing(),
            visual,
            use);
    }

    SkillTimelinePlan BuildTimeline(MagicSkillUseDto use)
    {
        using SkillPlanRealTiming fixture = new SkillPlanRealTiming(ObjectId, "MFighter");
        SkillPlanKind kind = SkillExecutionPlanResolver.PlayerCastKindOf(use);
        AnimationCombo combo = SkillExecutionPlanResolver.CastComboOf(use);
        SkillExecutionPlan plan = fixture.Build(use, kind, combo.GetAnimCycle(), () => DualBody(fixture));
        return SkillTimelinePlanResolver.Build(Snapshot(use, 1, false), plan);
    }

    /// <summary>Coordinator lifecycle tests do not need SpAtk body playback — empty magic plan avoids animator coupling.</summary>
    static SkillTimelinePlan BuildCoordinatorTimeline(MagicSkillUseDto use)
    {
        int hitMs = use.HitTime;
        int castMs = use.CastTime > 0 ? use.CastTime : SkillgrpCastMs(use.SkillId, hitMs);
        SkillExecutionPlan plan = SkillExecutionPlanResolver.Build(new SkillPlanRequest(
            use.SkillId, use.SkillLvl, SkillPlanKind.Magic, new[] { "none" },
            _ => new SkillPlanTiming(hitMs, 0f, SkillPlanPhaseLength.Clips(System.Array.Empty<float>()), 0f, 1, false, use.TargetId, castMs)));
        return SkillTimelinePlanResolver.Build(
            SkillCastSnapshot.Capture(
                new SkillCastId(ObjectId, 1),
                use,
                new SkillActorProfile(new EntityHandle(ObjectId, 1), "MFighter", "dual", false),
                () => SkillCastTargetCapture.FromMagic(use, ObjectId)),
            plan);
    }

    static SkillBodyProfile DualBody(SkillPlanRealTiming fixture) =>
        new SkillBodyProfile(
            new EntityHandle(fixture.ObjectId, 1), fixture.Race, fixture.WeaponToken, _ => true, _ => null,
            new SkillAnimationMissLog(new UnityConsoleMissSink()));

    SkillCastSnapshot Snapshot(MagicSkillUseDto use, ulong gen, bool creature) =>
        SkillCastSnapshot.Capture(
            new SkillCastId(ObjectId, gen),
            use,
            Actor(creature),
            () => SkillCastTargetCapture.FromMagic(use, ObjectId));

    SkillActorProfile Actor(bool creature) =>
        new SkillActorProfile(new EntityHandle(ObjectId, 1), creature ? "default" : "MFighter", "dual", creature);

    static MagicSkillUseDto Use(int skillId, int casterId, int hitMs, int targetId)
    {
        int castMs = SkillgrpCastMs(skillId, hitMs);
        var use = new MagicSkillUseDto();
        use.InitFromNet(casterId, targetId, skillId, 1, hitMs, castMs, 0, 0, 0, 0, 0, 0, 0);
        return use;
    }

    static int SkillgrpHitMs(int skillId, int level = 1)
    {
        Skillgrp row = TablePacketServices.SkillGrps.GetSkill(skillId, level);
        Assert.NotNull(row, "skillgrp " + skillId + " level " + level);
        return Mathf.RoundToInt((float)(row.HitTime * 1000.0));
    }

    static int SkillgrpCastMs(int skillId, int hitMs, int level = 1)
    {
        Skillgrp row = TablePacketServices.SkillGrps.GetSkill(skillId, level);
        Assert.NotNull(row, "skillgrp " + skillId + " level " + level);
        int tailMs = row.CoolTime > 0d
            ? Mathf.RoundToInt((float)(row.CoolTime * 1000.0))
            : 500;
        return Math.Max(hitMs, hitMs + tailMs);
    }

    sealed class RecordingFacing : ISkillFacingDriver
    {
        public void BeginCast(in SkillCastSnapshot snapshot) { }
        public void EndCast(in SkillCastId castId) { }
    }

    sealed class RecordingVisual : ISkillVisualDirector
    {
        public bool ThrowOnBegin;
        public int DetachCount;
        public int EndCount;

        public void BeginCast(SkillCastSession session)
        {
            if (ThrowOnBegin)
                throw new InvalidOperationException("test visual begin fault");
        }

        public void DetachAnimation(in SkillCastId castId) => DetachCount++;

        public void EndCast(in SkillCastId castId, SkillCastEndReason reason) => EndCount++;
    }

    #endregion
}