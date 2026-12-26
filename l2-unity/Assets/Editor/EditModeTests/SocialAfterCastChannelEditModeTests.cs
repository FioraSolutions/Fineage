using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2870: AnimChannel.Cast stayed held after a cast, blocking social actions. The run must adopt the hold the session
/// opened (read after OnCastPlanned) and release it at its exit; the pipeline closes each cast through one EndLive path
/// once both delivery and run end happened, in either order, matched by cast id.
/// </summary>
public sealed class SocialAfterCastChannelEditModeTests
{
    const int ObjectId = 902870;
    const int TargetId = 902871;
    const int SkillA = 1177;
    const int SkillB = 1178;
    const int HitMs = 1500;
    const int CastTimeMs = 60000;

    SkillCastPipeline _pipeline;
    SkillCastResourceRegistry _resources;
    PlayerEntity _caster;
    PlayerEntity _previousLocal;
    readonly List<int> _deliveredSkills = new List<int>();
    readonly List<GameObject> _spawned = new List<GameObject>();

    [OneTimeSetUp]
    public void BindSkillgrp() => EditModeSkillgrp.Bind();

    [SetUp]
    public void SetUp()
    {
        _deliveredSkills.Clear();
        _previousLocal = DomainPacketServices.LocalPlayer;
        var go = new GameObject("fin493-caster");
        _spawned.Add(go);
        _caster = go.AddComponent<PlayerEntity>();
        _caster.Identity = new EntityIdentity { Id = ObjectId };
        DomainPacketServices.Bind(localPlayer: _caster);

        _resources = new SkillCastResourceRegistry();
        _pipeline = new SkillCastPipeline(_resources);
        SkillCastPipeline.TestDeliverSink = (_, skill, __, ___) => _deliveredSkills.Add(skill);
        CastLease.Clear();
        AnimChannel.Clear();
    }

    [TearDown]
    public void TearDown()
    {
        SkillCastPipeline.TestDeliverSink = null;
        _pipeline?.Clear();
        CastLease.Clear();
        AnimChannel.Clear();
        DomainPacketServices.Bind(localPlayer: _previousLocal);
        foreach (GameObject go in _spawned)
        {
            if (go != null)
                UnityEngine.Object.DestroyImmediate(go);
        }
        _spawned.Clear();
    }

    MagicSkillUseDto Use(int skillId)
    {
        var use = new MagicSkillUseDto();
        use.InitFromNet(ObjectId, TargetId, skillId, 1, HitMs, CastTimeMs, 0, 0, 0, 0, 0, 0, 0);
        return use;
    }

    static SkillExecutionPlan MinimalPlan(int skillId) =>
        SkillExecutionPlanResolver.Build(new SkillPlanRequest(
            skillId, 1, SkillPlanKind.Magic, new[] { "none" },
            _ => new SkillPlanTiming(HitMs, 0f, SkillPlanPhaseLength.Clips(Array.Empty<float>()), 0f, 1, false, 0, CastTimeMs)));

    static SkillTimelinePlan Timeline(int skillId, SkillDeliveryShape shape)
    {
        SkillDeliveryPlan delivery = shape == SkillDeliveryShape.Instant
            ? new SkillDeliveryPlan(SkillDeliveryShape.Instant, false, false, false)
            : new SkillDeliveryPlan(SkillDeliveryShape.ServerImpact, true, false, false);
        return new SkillTimelinePlan(
            skillId, 1, new SkillReleasePlan(HitMs, HitMs, 0f), delivery, new SkillTimeoutPolicy(5000), MinimalPlan(skillId));
    }

    readonly Dictionary<int, MagicSkillUseDto> _uses = new Dictionary<int, MagicSkillUseDto>();

    AnimChannel.Handle HoldOf(int skillId) => _uses[skillId].CastHold;

    SkillCastSession Start(ulong generation, int skillId, SkillDeliveryShape shape)
    {
        MagicSkillUseDto use = Use(skillId);
        _uses[skillId] = use;
        return _pipeline.TestStartSession(
            SkillCastSnapshot.Capture(
                new SkillCastId(ObjectId, generation),
                use,
                new SkillActorProfile(new EntityHandle(ObjectId, 1), "MMagic", "dual", false),
                () => SkillCastTargetCapture.FromMagic(use, ObjectId)),
            Timeline(skillId, shape),
            new NoopFacing(),
            new NoopVisual(),
            use,
            Environment.TickCount);
    }

    void Rows(int skillId) => _pipeline.OnSkillHitRows(_caster, skillId, 1, new[] { new Hit(TargetId, 10, 0) });

    bool SocialAllowed => AnimChannel.CanPlay(AnimChannel.Kind.Social, ObjectId);
    bool CastHeld => AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, ObjectId);

    void AssertSocialAllowed()
    {
        Assert.IsTrue(SocialAllowed, "AnimChannel.Cast must not block socials");
    }

    [Test]
    public void Normal_cast_delivery_then_run_end_releases_hold_and_allows_socials()
    {
        SkillCastSession session = Start(1, SkillA, SkillDeliveryShape.Instant);
        Assert.IsTrue(CastHeld, "precondition: the session opened the cast hold");
        Assert.IsFalse(SocialAllowed, "precondition: socials blocked while casting");

        Rows(SkillA);
        Assert.AreEqual(1, _deliveredSkills.Count, "instant delivery at rows");
        _pipeline.TickTimeouts(Environment.TickCount);
        Assert.IsTrue(_pipeline.HasLiveCast(ObjectId), "delivery before run end keeps the live context bound");
        Assert.IsFalse(session.Ended);

        _pipeline.OnCastRunEnded(ObjectId, 1UL, SkillA, SkillRunEnd.Completed);
        Assert.IsTrue(session.Ended, "run end after delivery closes the session");
        Assert.AreEqual(SkillCastState.Completed, session.State);
        Assert.IsFalse(_pipeline.HasLiveCast(ObjectId));
        Assert.AreEqual(0, _pipeline.BoundContextCount);
        Assert.IsFalse(_resources.IsHeld(session.CastId), "lease released");
        Assert.IsFalse(CastLease.IsHeldBy(ObjectId));
        Assert.IsFalse(CastHeld, "hold released");
        AssertSocialAllowed();
    }

    [Test]
    public void Moved_run_ends_before_delivery_allows_socials_before_hit_then_closes_after_delivery()
    {
        SkillCastSession session = Start(1, SkillA, SkillDeliveryShape.ServerImpact);
        Assert.IsTrue(CastHeld);

        // The run exits Moved and releases its own hold at FinishRun.
        AnimChannel.End(HoldOf(SkillA));
        _pipeline.OnCastRunEnded(ObjectId, 1UL, SkillA, SkillRunEnd.Moved);
        AssertSocialAllowed();
        Assert.IsFalse(session.Ended, "delivery still pending: session stays open for the hit");
        Assert.IsTrue(_pipeline.HasLiveCast(ObjectId));

        Rows(SkillA);
        _pipeline.NotifyProjectileImpact(ObjectId, Environment.TickCount);
        Assert.AreEqual(1, _deliveredSkills.Count, "hit delivered after Moved");
        Assert.IsTrue(session.Ended, "delivery after run end closes the session");
        Assert.AreEqual(SkillCastState.Completed, session.State);
        Assert.IsFalse(_resources.IsHeld(session.CastId), "lease released");
        Assert.IsFalse(CastLease.IsHeldBy(ObjectId));
        Assert.AreEqual(0, _pipeline.BoundContextCount);
        AssertSocialAllowed();
    }

    [Test]
    public void Replaced_cast_hit_still_delivered_without_touching_newer_cast()
    {
        SkillCastSession a = Start(1, SkillA, SkillDeliveryShape.ServerImpact);
        _pipeline.NotifyProjectileImpact(ObjectId, Environment.TickCount);

        SkillCastSession b = Start(2, SkillB, SkillDeliveryShape.ServerImpact);
        Assert.IsFalse(_resources.IsHeld(a.CastId), "starting B releases A's lease");
        Assert.IsTrue(_resources.IsHeld(b.CastId), "B holds its lease");
        Assert.IsTrue(CastHeld, "B holds the cast channel");
        AnimChannel.Handle bHold = HoldOf(SkillB);

        Rows(SkillA);
        Assert.AreEqual(1, _deliveredSkills.Count, "A's hit rows still delivered after B started");
        Assert.AreEqual(SkillA, _deliveredSkills[0]);
        Assert.IsTrue(AnimChannel.IsCurrent(bHold), "B's hold untouched by A's late hit");
        Assert.IsTrue(_resources.IsHeld(b.CastId), "B's lease untouched");
        Assert.IsFalse(b.Ended, "B's session untouched");
        Assert.IsTrue(_pipeline.HasLiveCast(ObjectId), "B still the caster's live cast");
    }

    [Test]
    public void Preempted_old_run_exiting_late_does_not_touch_newer_cast()
    {
        SkillCastSession a = Start(1, SkillA, SkillDeliveryShape.ServerImpact);
        SkillCastSession b = Start(2, SkillB, SkillDeliveryShape.ServerImpact);
        AnimChannel.Handle bHold = HoldOf(SkillB);

        _pipeline.OnCastRunEnded(ObjectId, 1UL, SkillA, SkillRunEnd.Preempted);
        Rows(SkillA);
        _pipeline.NotifyProjectileImpact(ObjectId, Environment.TickCount);
        _pipeline.OnCastRunEnded(ObjectId, 1UL, SkillA, SkillRunEnd.Completed);

        Assert.IsTrue(AnimChannel.IsCurrent(bHold), "B's hold untouched");
        Assert.IsTrue(_resources.IsHeld(b.CastId), "B's lease untouched");
        Assert.IsFalse(b.Ended, "B's session untouched");
        Assert.IsTrue(_pipeline.HasLiveCast(ObjectId), "B still live");
        Assert.IsTrue(a.Ended, "A closed once delivered and its run ended");
    }

    [Test]
    public void Delivery_with_no_run_started_leaves_no_context_or_hold()
    {
        SkillCastSession session = Start(1, SkillA, SkillDeliveryShape.Instant);
        _pipeline.NoteCastRunUnavailable(ObjectId, 1UL);
        Rows(SkillA);
        Assert.AreEqual(1, _deliveredSkills.Count);
        Assert.IsTrue(session.Ended);
        Assert.AreEqual(0, _pipeline.BoundContextCount, "no live context remains");
        Assert.IsFalse(_resources.IsHeld(session.CastId));
        Assert.IsFalse(CastHeld, "no hold remains");
        AssertSocialAllowed();
    }

    [Test]
    public void Delivery_with_missing_caster_leaves_no_context_or_hold()
    {
        SkillCastSession session = Start(1, SkillA, SkillDeliveryShape.ServerImpact);
        _pipeline.NoteCastRunUnavailable(ObjectId, 1UL);
        Rows(SkillA);
        // The caster pawn is destroyed before the hit lands.
        UnityEngine.Object.DestroyImmediate(_caster.gameObject);
        _caster = null;
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("damage gate delivered but caster"));
        _pipeline.NotifyProjectileImpact(ObjectId, Environment.TickCount);
        Assert.IsTrue(session.Ended, "session closed when the caster is gone");
        Assert.AreEqual(0, _pipeline.BoundContextCount);
        Assert.IsFalse(_resources.IsHeld(session.CastId));
        Assert.IsFalse(CastHeld);
    }

    [Test]
    public void Timeout_and_magic_skill_canceled_close_session_and_release_hold()
    {
        SkillCastSession timed = Start(1, SkillA, SkillDeliveryShape.ServerImpact);
        Rows(SkillA);
        Assert.AreEqual(0, _deliveredSkills.Count);
        _pipeline.TickTimeouts(Environment.TickCount + 60000);
        Assert.IsTrue(timed.Ended, "gate timeout closes the session");
        Assert.AreEqual(SkillCastState.Canceled, timed.State);
        Assert.IsFalse(_resources.IsHeld(timed.CastId));
        Assert.IsFalse(CastHeld, "timeout released the hold");
        Assert.AreEqual(0, _pipeline.BoundContextCount);

        SkillCastSession canceled = Start(2, SkillA, SkillDeliveryShape.ServerImpact);
        Assert.IsTrue(CastHeld);
        _pipeline.CancelCast(ObjectId, "magic-skill-canceled-packet");
        Assert.IsTrue(canceled.Ended, "MagicSkillCanceled closes the session");
        Assert.IsFalse(_resources.IsHeld(canceled.CastId));
        Assert.IsFalse(CastHeld, "cancel released the hold");
        Assert.IsFalse(_pipeline.HasLiveCast(ObjectId));
        Assert.AreEqual(0, _pipeline.BoundContextCount);
        AssertSocialAllowed();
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
        public void EndCast(in SkillCastId castId) { }
    }
}
