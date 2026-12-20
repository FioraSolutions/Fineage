using System;
using System.IO;
using IOFile = System.IO.File;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// PR 3 combat wiring: SkillCastPipeline + SkillDamageGate integration, decoupling from HitManager.BeginSkillSwing, facing.
/// </summary>
public sealed class UnifiedSkillCastPipelineCombatEditModeTests
{
    const int ObjectId = 930001;
    const int OtherTarget = 930002;
    const int PowerStrike = 3;

    static readonly string RepoRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));

    SkillCastPipeline _pipeline;
    SkillCastResourceRegistry _resources;
    int _deliverCount;

    [OneTimeSetUp]
    public void BindSkillgrp() => EditModeSkillgrp.Bind();

    [SetUp]
    public void SetUp()
    {
        _deliverCount = 0;
        _resources = new SkillCastResourceRegistry();
        _pipeline = new SkillCastPipeline(_resources);
        SkillCastPipeline.TestDeliverSink = (_, __, ___, ____) => _deliverCount++;
        CastLease.Clear();
        AnimChannel.Clear();
    }

    [TearDown]
    public void TearDown()
    {
        SkillCastPipeline.TestDeliverSink = null;
        _pipeline.Clear();
        SkillCastPipelinePacketServices.ResetForTests();
        CastLease.Clear();
        AnimChannel.Clear();
    }

    [Test]
    public void Pipeline_rows_before_release_delivers_once_at_animation_contact()
    {
        MagicSkillUseDto use = Use(PowerStrike, 1500, OtherTarget);
        _pipeline.TestStartSession(
            SkillCastSnapshot.Capture(
                new SkillCastId(ObjectId, 1),
                use,
                Actor(),
                () => SkillCastTargetCapture.FromMagic(use, ObjectId)),
            AnimationContactTimeline(),
            new RecordingFacing(),
            new RecordingVisual(),
            use,
            Environment.TickCount);

        _pipeline.OnSkillHitRows(StubEntity(ObjectId), PowerStrike, StubRows());
        Assert.AreEqual(0, _deliverCount);
        _pipeline.TryNotifyAnimationRelease(StubEntity(ObjectId), 400);
        Assert.AreEqual(1, _deliverCount);
        _pipeline.TryNotifyAnimationRelease(StubEntity(ObjectId), 900);
        Assert.AreEqual(1, _deliverCount);
    }

    [Test]
    public void Pipeline_cancel_before_delivery_blocks_combat_deliver()
    {
        MagicSkillUseDto use = Use(PowerStrike, 1500, OtherTarget);
        _pipeline.TestStartSession(
            SkillCastSnapshot.Capture(
                new SkillCastId(ObjectId, 2),
                use,
                Actor(),
                () => SkillCastTargetCapture.FromMagic(use, ObjectId)),
            AnimationContactTimeline(),
            new RecordingFacing(),
            new RecordingVisual(),
            use,
            Environment.TickCount);
        _pipeline.CancelCast(ObjectId, "test");
        _pipeline.OnSkillHitRows(StubEntity(ObjectId), PowerStrike, StubRows());
        _pipeline.TryNotifyAnimationRelease(StubEntity(ObjectId), 300);
        Assert.AreEqual(0, _deliverCount);
    }

    [Test]
    public void Pipeline_timeout_with_authorized_pending_flushes_fail_safe()
    {
        SkillDamageGate gate = AnimationContactGate();
        gate.NotifyRowsReceived(100);
        gate.Preempt();
        gate.NotifyReleaseOrImpact(200);
        gate.TickTimeout(200 + 60000);
        Assert.AreEqual(1, _deliverCount, "authorized pending hit must still deliver on timeout");
    }

    [Test]
    public void Skill_cast_paths_do_not_invoke_BeginSkillSwing()
    {
        string core = IOFile.ReadAllText(Path.Combine(RepoRoot,
            "l2-unity/Assets/Scripts/Controller/EntityAction/EntityActionSkill.CastExecute.Core.cs"));
        StringAssert.DoesNotContain("BeginSkillSwing", core);

        string helpers = IOFile.ReadAllText(Path.Combine(RepoRoot,
            "l2-unity/Assets/Scripts/Controller/EntityAction/EntityActionSkill.CastExecute.Helpers.cs"));
        StringAssert.DoesNotContain("BeginSkillSwing", helpers);

        string presentation = IOFile.ReadAllText(Path.Combine(RepoRoot,
            "l2-unity/Assets/Scripts/Audio/MagicSkillPresentation.Helpers.cs"));
        StringAssert.DoesNotContain("BeginLocalSkillSwing", presentation);
        StringAssert.DoesNotContain("BeginSkillSwing", presentation);
    }

    [Test]
    public void Production_facing_driver_begin_cast_resolves_snapshot_target()
    {
        var recorder = new FacingRecorder();
        MagicSkillUseDto magic = Use(PowerStrike, 1200, OtherTarget);
        SkillCastSnapshot snap = SkillCastSnapshot.Capture(
            new SkillCastId(ObjectId, 1),
            magic,
            new SkillActorProfile(new EntityHandle(ObjectId, 1), "MFighter", "dual", false),
            () => SkillCastTargetCapture.FromMagic(magic, ObjectId));
        recorder.BeginCast(snap);
        Assert.AreEqual(1, recorder.BeginCount);
        Assert.AreEqual(OtherTarget, recorder.LastTargetId);
    }

    static SkillTimelinePlan AnimationContactTimeline() =>
        new SkillTimelinePlan(
            PowerStrike,
            1,
            new SkillReleasePlan(1500, 800, 0f),
            new SkillDeliveryPlan(SkillDeliveryShape.AnimationContact, true, true, false),
            new SkillTimeoutPolicy(5000),
            MinimalPlan());

    static SkillExecutionPlan MinimalPlan() =>
        SkillExecutionPlanResolver.Build(new SkillPlanRequest(
            PowerStrike, 1, SkillPlanKind.Physical, new[] { "SpAtk" },
            _ => new SkillPlanTiming(800, 0f, SkillPlanPhaseLength.Clips(new[] { 0.8f }), 0f, 1, false, 0, 1500)));

    SkillDamageGate AnimationContactGate()
    {
        var plan = new SkillTimelinePlan(
            1,
            1,
            new SkillReleasePlan(1000, 800, 0f),
            new SkillDeliveryPlan(SkillDeliveryShape.AnimationContact, true, true, false),
            new SkillTimeoutPolicy(5000),
            MinimalPlan());
        return new SkillDamageGate(new SkillCastId(ObjectId, 42), plan, (_, __) => _deliverCount++);
    }

    static SkillActorProfile Actor() =>
        new SkillActorProfile(new EntityHandle(ObjectId, 1), "MFighter", "dual", false);

    static MagicSkillUseDto Use(int skillId, int hitMs, int targetId)
    {
        var use = new MagicSkillUseDto();
        use.InitFromNet(ObjectId, targetId, skillId, 1, hitMs, Math.Max(hitMs, hitMs + 500), 0, 0, 0, 0, 0, 0, 0);
        return use;
    }

    static Hit[] StubRows() => new[] { new Hit(OtherTarget, 42, 0) };

    static Entity StubEntity(int objectId)
    {
        var go = new GameObject("stub-caster-" + objectId);
        var entity = go.AddComponent<UserEntity>();
        var identity = go.AddComponent<EntityIdentity>();
        identity.Id = objectId;
        return entity;
    }

    sealed class FacingRecorder : ISkillFacingDriver
    {
        public int BeginCount;
        public int LastTargetId;

        public void BeginCast(in SkillCastSnapshot snapshot)
        {
            BeginCount++;
            LastTargetId = snapshot.Target.TargetObjectId;
        }

        public void EndCast(in SkillCastId castId) { }
    }

    sealed class RecordingFacing : ISkillFacingDriver
    {
        public void BeginCast(in SkillCastSnapshot snapshot) { }
        public void EndCast(in SkillCastId castId) { }
    }

    sealed class RecordingVisual : ISkillVisualDirector
    {
        public void BeginCast(SkillCastSession session) { }
        public void DetachAnimation(in SkillCastId castId) { }
        public void EndCast(in SkillCastId castId) { }
    }
}