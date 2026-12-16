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
}
