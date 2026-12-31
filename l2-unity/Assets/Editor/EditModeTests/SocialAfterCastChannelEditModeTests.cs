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
        Assert.IsTrue(_resources.IsHeld(session.CastId), "lease stays until local release when Moved precedes it");
        SkillCastEndLedger.BindPipelineCast(ObjectId, 1UL, SkillA);
        _pipeline.NotifyLocalCastReleased(ObjectId, 1UL);
        Assert.IsFalse(_resources.IsHeld(session.CastId), "lease released after local release (#2827)");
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
        _pipeline.NotifyProjectileImpact(ObjectId, 1UL, Environment.TickCount);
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
        Rows(SkillA);
        _pipeline.NoteCastRunUnavailable(ObjectId, 1UL);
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
        Rows(SkillA);
        _pipeline.NoteCastRunUnavailable(ObjectId, 1UL);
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


    // ----- #2870 review round 2: real ExecuteCast regression tests -----

    SkillPlanRealTiming _real;
    EditModeSkillVisualTargetHarness _visualTargets;
    SkillExecutor _executor;
    IAnimationManager _prevAnimPacket;
    IAnimationManager _prevCtrlAnim;
    IMoveAllCharacters _prevMoves;
    IAnimationManager _prevServiceAnim;
    readonly List<SkillRunEnd> _ends = new List<SkillRunEnd>();

    void BeginReal()
    {
        _ends.Clear();
        try
        {
            _real = new SkillPlanRealTiming(ObjectId, "MMagic");
            _visualTargets = new EditModeSkillVisualTargetHarness(TargetId);
        }
        catch
        {
            EndReal();
            throw;
        }

        _prevAnimPacket = AnimationPacketServices.Animations;
        _prevCtrlAnim = ControllerPacketServices.Animations;
        _prevMoves = ControllerPacketServices.Moves;
        _prevServiceAnim = ServicePacketServices.Animations;
        ServicePacketServices.Bind(animations: _real.Manager);
        AnimationPacketServices.Bind(animations: _real.Manager);
        ControllerPacketServices.Bind(animations: _real.Manager);
        SkillCastPipelinePacketServices.Bind(_pipeline);
        _executor = _real.Caster.gameObject.AddComponent<SkillExecutor>();
        _executor.OnAllAnimationFinished += (_, end, __) => _ends.Add(end);
    }

    void EndReal()
    {
        try
        {
            if (_real == null)
                return;
            AnimationPacketServices.Bind(animations: _prevAnimPacket);
            ControllerPacketServices.Bind(animations: _prevCtrlAnim, moves: _prevMoves);
            if (_prevServiceAnim != null)
                ServicePacketServices.Bind(animations: _prevServiceAnim);
        }
        finally
        {
            if (_visualTargets != null)
            {
                _visualTargets.Dispose();
                _visualTargets = null;
            }
            if (_real != null)
            {
                _real.Dispose();
                _real = null;
            }
        }
    }

    /// <summary>Unbound DTO for ExecuteCast (hold opens in session <see cref="SkillCastResourceRegistry.Acquire"/>, same as production).</summary>
    MagicSkillUseDto RealUse(int skillId, int targetId) =>
        _real.Use(skillId, HitMs, CastTimeMs, targetId, 1);

    static System.Collections.IEnumerator SettleRun(System.Threading.Tasks.Task task)
    {
        float deadline = Time.realtimeSinceStartup + 8f;
        while (!task.IsCompleted && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.IsTrue(task.IsCompleted, "skill run must exit");
    }

    [Test]
    public void ExecuteCast_plan_carries_the_hold_the_session_opened_and_it_has_an_owner()
    {
        BeginReal();
        try
        {
            MagicSkillUseDto use = _real.Use(SkillA, HitMs, CastTimeMs, TargetId, 1);
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("EffectManager is missing"));
            SkillExecutionPlan plan = _executor.ExecuteCast(
                use, _real.Caster, SkillPlanKind.Magic, SkillExecutionPlanResolver.CastComboOf(use), null,
                out System.Threading.Tasks.Task run);
            Assert.IsNotNull(plan);
            Assert.IsTrue(use.CastHold.HasOwner, "the session opened an owned hold");
            Assert.IsTrue(plan.CastHold.HasOwner, "plan.CastHold has an owner");
            Assert.AreEqual(use.CastHold, plan.CastHold, "plan.CastHold is the hold of this cast's MagicSkillUse");
        }
        finally
        {
            EndReal();
        }
    }

    [UnityTest]
    public System.Collections.IEnumerator ExecuteCast_normal_cast_runs_to_its_end_and_socials_are_allowed_without_manual_end()
    {
        BeginReal();
        try
        {
            MagicSkillUseDto use = _real.Use(SkillA, HitMs, CastTimeMs, TargetId, 1);
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("EffectManager is missing"));
            SkillExecutionPlan plan = _executor.ExecuteCast(
                use, _real.Caster, SkillPlanKind.Magic, SkillExecutionPlanResolver.CastComboOf(use), null,
                out System.Threading.Tasks.Task run);
            Assert.IsNotNull(plan);
            Assert.Greater(plan.Phases.Count, 0, "precondition: Wind Strike has body phases");
            Assert.IsFalse(SocialAllowed, "precondition: socials blocked while casting");
            Assert.AreEqual(1, _pipeline.BoundContextCount);

            var body = (BaseAnimationController)_real.Manager.GetRegisteredController(ObjectId);
            float budget = 20f;
            while (!run.IsCompleted && budget > 0f)
            {
                body.EvaluateMotionGraph(0.1f);
                budget -= 0.1f;
                yield return null;
            }
            yield return SettleRun(run);
            CollectionAssert.AreEqual(new[] { SkillRunEnd.Completed }, _ends);

            // Rows arrive after the run ended: delivered through the fallback, nothing stays bound.
            _pipeline.OnSkillHitRows(_real.Caster, SkillA, 1, new[] { new Hit(TargetId, 10, 0) });
            _pipeline.TickTimeouts(Environment.TickCount);
            Assert.AreEqual(0, _pipeline.BoundContextCount, "no context left after the run ended");
            Assert.IsFalse(CastHeld, "hold released by the run/pipeline");
            Assert.IsFalse(CastLease.IsHeldBy(ObjectId), "lease released");
            AssertSocialAllowed();
        }
        finally
        {
            EndReal();
        }
    }

    [UnityTest]
    public System.Collections.IEnumerator ExecuteCast_moved_allows_socials_before_delivery()
    {
        BeginReal();
        var moves = new MoveStub();
        ControllerPacketServices.Bind(animations: _real.Manager, moves: moves);
        try
        {
            MagicSkillUseDto use = _real.Use(SkillA, HitMs, CastTimeMs, TargetId, 1);
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("EffectManager is missing"));
            SkillExecutionPlan plan = _executor.ExecuteCast(
                use, _real.Caster, SkillPlanKind.Magic, SkillExecutionPlanResolver.CastComboOf(use), null,
                out System.Threading.Tasks.Task run);
            Assert.IsNotNull(plan);
            var body = (BaseAnimationController)_real.Manager.GetRegisteredController(ObjectId);
            body.EvaluateMotionGraph(0.5f);
            yield return null;
            Assert.IsFalse(run.IsCompleted, "precondition: still casting");

            moves.Arm(_real.Caster);
            _real.Manager.PlayAnimation(ObjectId, AnimationNames.RUN.ToString(), true);
            body.GetAnimator().Update(0.05f);
            float fade = 8f;
            while (!run.IsCompleted && fade > 0f)
            {
                body.EvaluateMotionGraph(0.05f);
                fade -= 0.05f;
                yield return null;
            }
            yield return SettleRun(run);
            CollectionAssert.AreEqual(new[] { SkillRunEnd.Moved }, _ends);

            Assert.AreEqual(0, _deliveredSkills.Count, "precondition: nothing delivered yet");
            AssertSocialAllowed();

            _pipeline.OnSkillHitRows(_real.Caster, SkillA, 1, new[] { new Hit(TargetId, 10, 0) });
            _pipeline.NotifyProjectileImpact(ObjectId, Environment.TickCount);
            _pipeline.TickTimeouts(Environment.TickCount);
            Assert.AreEqual(0, _pipeline.BoundContextCount);
            AssertSocialAllowed();
        }
        finally
        {
            EndReal();
        }
    }

    [Test]
    public void ExecuteCast_missing_clip_leaves_no_context_or_hold()
    {
        BeginReal();
        try
        {
            MagicSkillUseDto use = RealUse(SkillA, TargetId);
            LogAssert.ignoreFailingMessages = true;
            SkillExecutionPlan plan = _executor.ExecuteCast(
                use, _real.Caster, SkillPlanKind.Magic,
                new AnimationCombo("fin493", new[] { "NoSuchClip_fin493" }, string.Empty), null,
                out System.Threading.Tasks.Task run);
            LogAssert.ignoreFailingMessages = false;
            Assert.IsNull(plan, "missing clip: no plan");
            Assert.AreEqual(0, _pipeline.BoundContextCount, "no context left");
            Assert.IsFalse(CastHeld, "no hold left");
            Assert.IsFalse(CastLease.IsHeldBy(ObjectId), "no lease left");
            AssertSocialAllowed();
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
            EndReal();
        }
    }

    [UnityTest]
    public System.Collections.IEnumerator ExecuteCast_buff_without_hit_rows_closes_completed_when_its_run_ends()
    {
        BeginReal();
        try
        {
            var use = new MagicSkillUseDto();
            use.InitFromNet(ObjectId, ObjectId, SkillA, 1, 80, CastTimeMs, 0, 0, 0, 0, 0, 0, 0);
            Skillgrp row = TablePacketServices.SkillGrps.GetSkill(SkillA, 1);
            SkillExecutionPlan plan = _executor.ExecuteCast(
                use, _real.Caster, SkillPlanKind.Magic,
                SkillExecutionPlanResolver.NoBodyAnimationCombo(row.Animation), null,
                out System.Threading.Tasks.Task run);
            Assert.IsNotNull(plan);
            Assert.AreEqual(0, plan.Phases.Count);
            yield return SettleRun(run);
            CollectionAssert.AreEqual(new[] { SkillRunEnd.Completed }, _ends);
            Assert.IsFalse(CastHeld, "cast hold released when the empty-plan run ends");
            Assert.IsFalse(CastLease.IsHeldBy(ObjectId), "cast lease released when the run ends");
            AssertSocialAllowed();
        }
        finally
        {
            EndReal();
        }
    }

    [Test]
    public void Buff_with_body_phases_and_no_hit_rows_closes_completed_when_its_run_ends()
    {
        SkillCastSession session = Start(1, SkillA, SkillDeliveryShape.ServerImpact);
        Assert.IsTrue(CastHeld);
        _pipeline.OnCastRunEnded(ObjectId, 1UL, SkillA, SkillRunEnd.Completed);
        Assert.IsTrue(session.Ended, "completed run with no hit rows closes immediately");
        Assert.AreEqual(SkillCastState.Completed, session.State);
        Assert.AreEqual(0, _pipeline.BoundContextCount);
        Assert.IsFalse(_resources.IsHeld(session.CastId));
        Assert.IsFalse(CastHeld);
        AssertSocialAllowed();

        // Late rows find no context and go through the fallback.
        _pipeline.OnSkillHitRows(_caster, SkillA, 1, new[] { new Hit(TargetId, 10, 0) });
        Assert.AreEqual(0, _pipeline.BoundContextCount);
    }

    [Test]
    public void Completed_run_with_rows_received_but_impact_pending_releases_lease_and_keeps_gate()
    {
        SkillCastSession session = Start(1, SkillA, SkillDeliveryShape.ServerImpact);
        Rows(SkillA);
        Assert.AreEqual(0, _deliveredSkills.Count, "precondition: impact pending");
        _pipeline.OnCastRunEnded(ObjectId, 1UL, SkillA, SkillRunEnd.Completed);
        Assert.IsFalse(session.Ended, "gate stays open for the pending impact");
        Assert.AreEqual(1, _pipeline.BoundContextCount);
        Assert.IsFalse(_resources.IsHeld(session.CastId), "lease released at run end");
        Assert.IsFalse(CastHeld, "hold released at run end");
        AssertSocialAllowed();

        _pipeline.NotifyProjectileImpact(ObjectId, 1UL, Environment.TickCount);
        Assert.AreEqual(1, _deliveredSkills.Count);
        Assert.IsTrue(session.Ended);
        Assert.AreEqual(SkillCastState.Completed, session.State);
        Assert.AreEqual(0, _pipeline.BoundContextCount);
    }

    [Test]
    public void Casts_A_and_B_in_flight_B_lands_first_delivers_B_and_A_waits_for_its_own_impact()
    {
        SkillCastSession a = Start(1, SkillA, SkillDeliveryShape.ServerImpact);
        SkillCastSession b = Start(2, SkillB, SkillDeliveryShape.ServerImpact);
        Rows(SkillA);
        Rows(SkillB);
        Assert.AreEqual(0, _deliveredSkills.Count);

        _pipeline.NotifyProjectileImpact(ObjectId, 2UL, Environment.TickCount);
        CollectionAssert.AreEqual(new[] { SkillB }, _deliveredSkills, "B's impact delivers B");
        Assert.IsFalse(a.Ended, "A stays pending until A's impact");

        _pipeline.NotifyProjectileImpact(ObjectId, 1UL, Environment.TickCount);
        CollectionAssert.AreEqual(new[] { SkillB, SkillA }, _deliveredSkills, "A's impact delivers A");
    }

    [Test]
    public void Supersede_by_real_visual_driver_keeps_the_flying_projectile_of_the_earlier_cast()
    {
        var root = new GameObject("fin493-visual-root-A");
        var orb = new GameObject("fin493-orb-A");
        _spawned.Add(root);
        _spawned.Add(orb);
        orb.transform.SetParent(root.transform, false);
        SkillCastVisualTag.StampTree(root, ObjectId, 1UL);

        // Launch: the projectile is unparented and keeps its cast tag.
        ulong stamped = SkillCastVisualTag.GenerationOf(orb, 0);
        orb.transform.SetParent(null, true);
        Assert.AreEqual(1UL, stamped);
        Assert.AreEqual(1UL, SkillCastVisualTag.GenerationOf(orb, ObjectId), "unparented projectile still carries cast A");

        var director = new SkillCastProductionVisualDirector(null, null, null);
        var live = typeof(SkillCastProductionVisualDirector).GetField(
            "LiveByCastId", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        object dict = live.GetValue(null);
        System.Type handleType = typeof(SkillCastProductionVisualDirector).GetNestedType(
            "SkillCastVisualHandle", System.Reflection.BindingFlags.NonPublic);
        object handle = System.Activator.CreateInstance(
            handleType,
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic,
            null, new object[] { new SkillCastId(ObjectId, 1UL) }, null);
        handleType.GetField("VisualRoot").SetValue(handle, root);
        dict.GetType().GetMethod("set_Item").Invoke(dict, new object[] { new SkillCastId(ObjectId, 1UL), handle });

        // Cast B starts: A's session is superseded and its real visual driver ends A's cast visuals.
        MagicSkillUseDto useA = Use(SkillA);
        SkillCastSession a = _pipeline.TestStartSession(
            SkillCastSnapshot.Capture(
                new SkillCastId(ObjectId, 1UL),
                useA,
                new SkillActorProfile(new EntityHandle(ObjectId, 1), "MMagic", "dual", false),
                () => SkillCastTargetCapture.FromMagic(useA, ObjectId)),
            Timeline(SkillA, SkillDeliveryShape.ServerImpact),
            new NoopFacing(),
            director,
            useA,
            Environment.TickCount);
        // Cast B starts: the coordinator supersedes A, and A's real visual driver ends A's cast visuals.
        SkillCastSession b = Start(2, SkillB, SkillDeliveryShape.ServerImpact);
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Destroy may not be called from edit mode"));
        Assert.IsTrue(orb != null, "A's flying projectile survives the end of A's cast visuals");
        Assert.IsTrue(orb.activeSelf);
        Assert.IsFalse(b.Ended);
    }

    sealed class MoveStub : IMoveAllCharacters
    {
        readonly Dictionary<int, MovementData> _live = new Dictionary<int, MovementData>();
        public void Arm(Entity entity)
        {
            if (entity?.Identity == null)
                return;
            var target = new MovementTarget(entity.transform.position + Vector3.forward * 5f, 0.1f, true);
            _live[entity.Identity.Id] = new MovementData(entity, target, new L2PawnYaw());
        }
        public void AddMoveData(int id, MovementData data) => _live[id] = data;
        public void CancelMove(int objId) => _live.Remove(objId);
        public MovementData GetMove(int objId) => _live.TryGetValue(objId, out MovementData data) ? data : null;
        public bool IsMoving(int objId) => _live.ContainsKey(objId);
        public void Forget(int objId) => _live.Remove(objId);
        public void ReplayUserGait(int objId) { }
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
}
