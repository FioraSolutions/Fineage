using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2226 5b S4: the run watchdog. A run whose phase never finishes ends once, as Expired, when its plan deadline
/// (max(server CastTime, plan phase walls)) passes on the animation clock the phase awaits use; only the track is
/// released, the server's cast lease is untouched. The clock is the production abstraction with a deterministic
/// implementation here.
/// </summary>
public sealed class SkillRunWatchdogEditModeTests
{
    const int ObjectId = 900611;
    const int ServerCastTimeMs = 1500;

    sealed class SteppedClock : IAnimationClock
    {
        public float Now { get; private set; }
        public void Advance(float seconds) => Now += seconds;
    }

    SteppedClock _clock;
    AnimationManager _manager;
    IAnimationManager _previousAnimations;
    EntityHandle _pawn;

    [SetUp]
    public void SetUp()
    {
        _clock = new SteppedClock();
        _manager = new AnimationManager(_clock);
        _pawn = _manager.RegisterController(
            ObjectId,
            new SkillAnimationUnplayablePhaseEditModeTests.FakeAnimationController("MFighter"),
            new SkillAnimationUnplayablePhaseEditModeTests.FakeLocomotionActor("1HS"));
        _previousAnimations = AnimationPacketServices.Animations;
        AnimationPacketServices.Bind(animations: _manager);
    }

    [TearDown]
    public void TearDown()
    {
        if (_manager != null)
            _manager.UnregisterController(_pawn);
        _manager = null;
        AnimationPacketServices.Bind(animations: _previousAnimations);
        _previousAnimations = null;
        AnimChannel.Clear();
        CastLease.Clear();
    }

    SkillExecutionPlan Plan() =>
        SkillExecutionPlanResolver.Build(new SkillPlanRequest(
            1177, 1, SkillPlanKind.Magic, new[] { "clip" },
            _ => new SkillPlanTiming(1000, 0f, SkillPlanPhaseLength.Clips(new[] { 0.5f }), 0f, 1, false, 0, ServerCastTimeMs)));

    [Test]
    public void A_run_whose_phase_never_finishes_ends_once_as_expired_at_its_plan_deadline()
    {
        LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(@"\[SkillRun\] watchdog expired run=7 "));
        CastLease.Begin(ObjectId, ServerCastTimeMs);
        SkillExecutionPlan plan = Plan();
        float deadline = plan.RunDeadlineSeconds;
        Assert.GreaterOrEqual(deadline, ServerCastTimeMs / 1000f, "the run is bounded by the server's whole cast at least");

        RunLease run = _manager.BeginRun(ObjectId, runId: 7);
        _manager.SetRunPlan(run, plan);

        _clock.Advance(deadline * 0.99f);
        _manager.ExpireOverdueRun(ObjectId);
        Assert.IsTrue(run.IsLive, "before its deadline the run is untouched");

        _clock.Advance(deadline * 0.02f);
        _manager.ExpireOverdueRun(ObjectId);
        Assert.AreEqual(PhaseAwaitResult.Expired, run.EndedBy, "at the deadline the run ends as Expired");
        Assert.IsTrue(CastLease.IsHeld, "only the track is released: the cast lease stays the server's");

        _clock.Advance(10f);
        _manager.ExpireOverdueRun(ObjectId);
        Assert.AreEqual(PhaseAwaitResult.Expired, run.EndedBy, "it ends once");
    }

    [Test]
    public void The_deadline_is_the_later_of_the_server_cast_and_the_plan_walls()
    {
        SkillExecutionPlan plan = Plan();
        float walls = 0f;
        foreach (SkillPlanPhase phase in plan.Phases)
            walls += plan.Timing.Cast.WallSecondsOf(phase.StateIndex);
        Assert.AreEqual(Mathf.Max(ServerCastTimeMs / 1000f, walls), plan.RunDeadlineSeconds, 1e-5f);
    }

    [Test]
    public void Preempted_run_watchdog_and_stale_token_do_not_release_newer_handle_or_complete_newer_run()
    {
        AnimChannel.Handle oldHandle = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        RunLease oldRun = _manager.BeginRun(ObjectId, runId: 10);
        _manager.SetRunPlan(oldRun, Plan());
        PhaseToken oldToken = _manager.CapturePlaybackToken(ObjectId);

        // Newer skill preempts the old cast and takes a new AnimChannel handle + RunLease.
        AnimChannel.Handle newHandle = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        RunLease newRun = _manager.BeginRun(ObjectId, runId: 11);
        _manager.SetRunPlan(newRun, Plan());

        Assert.AreEqual(PhaseAwaitResult.Preempted, oldRun.EndedBy);
        Assert.IsTrue(newRun.IsLive);

        // Stale phase completion from the preempted clip must NOT complete the newer run.
        _manager.NotifyMagicPhaseFinished(oldToken, "SpAtk06_hand");
        Assert.IsTrue(newRun.IsLive, "stale token must not complete newer run");

        // Releasing the old handle (e.g. from an old watchdog exit) must NOT release the newer handle.
        Assert.IsFalse(AnimChannel.End(oldHandle), "old handle release must be a no-op");
        Assert.IsTrue(AnimChannel.IsHeldBy(AnimChannel.Kind.Cast, ObjectId), "newer handle stays held");
        Assert.IsTrue(AnimChannel.End(newHandle), "newer handle still owned and releasable");
    }

    [Test]
    public void CastClipPlayable_decouples_phase_completion_from_blend_out_and_clears_pending_deactivate_on_preempt()
    {
        string tick = System.IO.File.ReadAllText(
            UnityEngine.Application.dataPath + "/Scripts/Animation/CastClipPlayable.Tick.Core.cs");
        string blend = System.IO.File.ReadAllText(
            UnityEngine.Application.dataPath + "/Scripts/Animation/CastClipPlayable.Blend.cs");
        string core = System.IO.File.ReadAllText(
            UnityEngine.Application.dataPath + "/Scripts/Animation/CastClipPlayable.cs");

        Assert.That(tick, Does.Contain("Stop(blendOut, CastClipExitReason.Completed)"));
        Assert.That(tick, Does.Contain("animations?.NotifyMagicPhaseFinished(completedToken, finishedName)"));
        Assert.That(tick, Does.Contain("CastClipExitReason.Broken"));
        Assert.That(blend, Does.Not.Contain("NotifyMagicPhaseFinished"), "blend-out must be visual-only");
        Assert.That(core, Does.Contain("PreemptActivePlaybackIfNeeded"));
    }

    [Test]
    public void PendingDeath_Cancel_prevents_replaying_death_on_revived_entity_and_matches_by_reference_identity()
    {
        EntityActionPendingDeath.Clear();
        var goA = new GameObject("PendingDeathTest_A");
        var goB = new GameObject("PendingDeathTest_B");
        try
        {
            var entityA = goA.AddComponent<MonsterEntity>();
            var entityB = goB.AddComponent<MonsterEntity>();
            entityA.Identity = new EntityIdentity { Id = 424242 };
            entityB.Identity = new EntityIdentity { Id = 424242 };

            EntityActionPendingDeath.Queue(entityA, alreadyCorpse: false, source: "test-die");
            Assert.IsTrue(EntityActionPendingDeath.HasQueued(entityA));

            // Different Entity instance sharing the same ObjectId must NOT cancel entityA queued death.
            Assert.IsFalse(EntityActionPendingDeath.Cancel(entityB));
            Assert.IsTrue(EntityActionPendingDeath.HasQueued(entityA));

            // Reviving entityA cancels its queued death so Flush / Tick cannot replay death on it.
            Assert.IsTrue(EntityActionPendingDeath.Cancel(entityA));
            Assert.IsFalse(EntityActionPendingDeath.HasQueued(entityA));
            EntityActionPendingDeath.Flush(entityA);
            EntityActionPendingDeath.Tick();
            Assert.IsFalse(entityA.GetDead(), "revived entity must not be marked dead after Cancel + Flush/Tick");
        }
        finally
        {
            EntityActionPendingDeath.Clear();
            Object.DestroyImmediate(goA);
            Object.DestroyImmediate(goB);
        }
    }
}
