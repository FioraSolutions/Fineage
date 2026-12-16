using NUnit.Framework;

/// <summary>
/// #2178: the phase speeds are computed once with the plan (<see cref="CastPhaseTimingMath"/>), carried by its phases
/// and handed to the animation layer through the run (<see cref="TrackOwnerRegistry.SetRunPlan"/>).
/// </summary>
public class CastPhaseSpeedsPlanEditModeTests
{
    /// <summary>The plan resolves SpAtk phases through the LineageWarrior → AnimTween catalog, which throws when it is not loaded.</summary>
    [OneTimeSetUp]
    public void LoadAnimCatalog()
    {
        AnimTweenTable.Instance.Initialize();
        InterludeAnimResourceTakeTable.EnsureLoaded();
        LineageWarriorAnimAlias.EnsureLoaded();
    }

    [Test]
    public void Speed_of_a_state_is_mid_end_then_shot()
    {
        var speeds = new CastPhaseSpeeds(1f, 2f, 3f);
        Assert.AreEqual(1f, speeds.ForState(0));
        Assert.AreEqual(2f, speeds.ForState(1));
        Assert.AreEqual(3f, speeds.ForState(2));
        Assert.AreEqual(3f, speeds.ForState(5), "every later swing is the shot");
    }

    [TestCase("CastMid", 0)]
    [TestCase("CastEnd", 1)]
    [TestCase("CastEnd2P", 1)]
    [TestCase("MagicShot", 2)]
    [TestCase("MagicShot2P", 2)]
    public void Cast_slot_names_map_to_their_state(string slot, int state)
    {
        Assert.AreEqual(state, CastPhaseSpeeds.StateIndexOfSlot(slot));
    }

    [Test]
    public void Timing_derives_the_speeds_once_and_the_plan_phases_carry_them()
    {
        var timing = new SkillPlanTiming(1733, 0f, SkillPlanPhaseLength.Clips(new[] { 0.7f, 0.65f, 0.8f }), 0.4f, 9, true, 0, 0);
        CastPhaseSpeeds speeds = timing.Cast.Speeds;
        Assert.Greater(speeds.Mid, 0f);
        Assert.AreNotEqual(speeds.Mid, speeds.Shot);

        SkillExecutionPlan plan = SkillExecutionPlanResolver.Build(new SkillPlanRequest(
            1, 1, SkillPlanKind.Physical, new[] { "SpAtk08", "SpAtk13", "SpAtk22" }, _ => timing, DualFighter));
        Assert.AreSame(speeds, plan.PhaseSpeeds);
        Assert.AreEqual(2, plan.Phases[2].StateIndex);
        Assert.AreEqual(speeds.Mid, plan.Phases[0].Speed);
        Assert.AreEqual(speeds.End, plan.Phases[1].Speed);
        Assert.AreEqual(speeds.Shot, plan.Phases[2].Speed);
    }

    static SkillPlanPhase Cast(int index, string slot) =>
        new SkillPlanPhase(index, SkillPlanPlayback.CastOverride, slot, "clip", "finish", "clip");

    static SkillPlanPhase Swing(int index, string name) =>
        new SkillPlanPhase(index, SkillPlanPlayback.CombatTrigger, name + "_", null, null, name);

    /// <summary>
    /// #2178 review: the phase index for speeds has ONE source — the plan's. A swing counts among the swings, not among
    /// all phases, so a plan that mixes cast slots and swings starts its swings at Mid.
    /// </summary>
    [Test]
    public void Swings_take_their_state_by_ordinal_among_swings_in_a_mixed_plan()
    {
        SkillPlanPhase[] mixed =
        {
            Cast(0, "CastMid"), Swing(1, "SpAtk08"), Swing(2, "SpAtk13"), Swing(3, "SpAtk22"),
        };
        Assert.AreEqual(0, CastPhaseSpeeds.StateIndexOf(mixed, 0), "CastMid");
        Assert.AreEqual(0, CastPhaseSpeeds.StateIndexOf(mixed, 1), "first swing is Mid, not the plan index 1 (End)");
        Assert.AreEqual(1, CastPhaseSpeeds.StateIndexOf(mixed, 2));
        Assert.AreEqual(2, CastPhaseSpeeds.StateIndexOf(mixed, 3));

        SkillPlanPhase[] castOnly = { Cast(0, "CastEnd2P"), Cast(1, "MagicShot2P") };
        Assert.AreEqual(1, CastPhaseSpeeds.StateIndexOf(castOnly, 0));
        Assert.AreEqual(2, CastPhaseSpeeds.StateIndexOf(castOnly, 1));
    }

    static SkillExecutionPlan TimedPlan() =>
        SkillExecutionPlanResolver.Build(new SkillPlanRequest(
            1, 1, SkillPlanKind.Physical, new[] { "SpAtk08", "SpAtk13", "SpAtk22" },
            _ => new SkillPlanTiming(1733, 0f, SkillPlanPhaseLength.Clips(new[] { 0.7f, 0.65f, 0.8f }), 0.4f, 9, true, 0, 60000), DualFighter));

    static SkillBodyProfile DualFighter() =>
        new SkillBodyProfile(new EntityHandle(7, 1), "MFighter", "dual", _ => true, _ => null, new SkillAnimationMissLog(new UnityConsoleMissSink()));

    [Test]
    public void Run_reports_why_a_speed_is_missing_and_serves_the_live_phase_from_its_plan()
    {
        var registry = new TrackOwnerRegistry();
        SkillExecutionPlan plan = TimedPlan();
        Assert.AreEqual(RunPhaseSpeedStatus.NoLiveRun, registry.TryGetRunStateSpeed(7, 0, out _), "unregistered pawn");

        EntityHandle pawn = registry.Register(7);
        Assert.AreEqual(RunPhaseSpeedStatus.NoLiveRun, registry.TryGetRunStateSpeed(7, 0, out _), "no run yet");

        RunLease first = registry.BeginRun(pawn, 1);
        Assert.AreEqual(RunPhaseSpeedStatus.RunWithoutPlan, registry.TryGetRunStateSpeed(7, 0, out _),
            "a live run the runner has not handed its plan to");

        registry.SetRunPlan(first, plan);
        Assert.AreEqual(RunPhaseSpeedStatus.Found, registry.TryGetRunStateSpeed(7, 1, out float end));
        Assert.AreEqual(plan.PhaseSpeeds.End, end);
        Assert.AreEqual(RunPhaseSpeedStatus.NoLivePhase, registry.TryGetLivePhase(7, out _), "a plan, but no phase lease yet");

        registry.BeginPhase(first, 1, "SpAtk13_x");
        Assert.AreEqual(RunPhaseSpeedStatus.Found, registry.TryGetLivePhase(7, out SkillPlanPhase live));
        Assert.AreEqual(1, live.Index);
        Assert.AreEqual(1, live.StateIndex);
        Assert.AreEqual(plan.PhaseSpeeds.End, live.Speed);

        RunLease second = registry.BeginRun(pawn, 2);
        Assert.AreEqual(RunPhaseSpeedStatus.RunWithoutPlan, registry.TryGetRunStateSpeed(7, 1, out _),
            "a newer run has no plan yet: the old run's table does not leak");

        registry.EndRun(second);
        Assert.AreEqual(RunPhaseSpeedStatus.NoLiveRun, registry.TryGetRunStateSpeed(7, 2, out _), "a finished run has none");
    }

    /// <summary>
    /// #2178: from the plan hand-over until the run ends, the run always has a current phase for patkspd: phase 0 before
    /// the first phase starts, then the last phase begun, also after that phase's lease was released (between phases).
    /// RED without the cursor: between phases TryGetRunCursorPhase would report NoLivePhase.
    /// </summary>
    [Test]
    public void A_live_run_always_has_a_current_phase_for_its_speed_between_phases()
    {
        var registry = new TrackOwnerRegistry();
        SkillExecutionPlan plan = TimedPlan();
        EntityHandle pawn = registry.Register(7);
        RunLease run = registry.BeginRun(pawn, 1);
        Assert.AreEqual(RunPhaseSpeedStatus.RunWithoutPlan, registry.TryGetRunCursorPhase(7, out _),
            "before the plan hand-over there is no phase to take a speed from");

        registry.SetRunPlan(run, plan);
        Assert.AreEqual(RunPhaseSpeedStatus.Found, registry.TryGetRunCursorPhase(7, out SkillPlanPhase beforeFirst));
        Assert.AreEqual(0, beforeFirst.Index, "the plan is handed over: the cursor is on phase 0 before it starts");

        TrackPhase p0 = registry.BeginPhase(run, 0, "SpAtk08_x");
        TrackPhase p1 = registry.BeginPhase(run, 1, "SpAtk13_x");
        Assert.AreEqual(RunPhaseSpeedStatus.Found, registry.TryGetRunCursorPhase(7, out SkillPlanPhase cur));
        Assert.AreEqual(1, cur.Index);

        registry.Release(p1);
        Assert.AreEqual(RunPhaseSpeedStatus.NoLivePhase, registry.TryGetLivePhase(7, out _), "phase 1 lease released");
        Assert.AreEqual(RunPhaseSpeedStatus.Found, registry.TryGetRunCursorPhase(7, out SkillPlanPhase held),
            "between phases the cursor still holds the last phase");
        Assert.AreEqual(1, held.Index);
        Assert.AreEqual(plan.Phases[1].Speed, held.Speed);

        registry.BeginPhase(run, 2, "SpAtk22_x");
        Assert.AreEqual(RunPhaseSpeedStatus.Found, registry.TryGetRunCursorPhase(7, out SkillPlanPhase next));
        Assert.AreEqual(2, next.Index, "the next phase moves the cursor");

        registry.EndRun(run);
        Assert.AreEqual(RunPhaseSpeedStatus.NoLiveRun, registry.TryGetRunCursorPhase(7, out _), "the run ended");
    }

    /// <summary>#2178 review (non-blocking): a second hand-over of the plan to one run is a caller bug.</summary>
    [Test]
    public void A_run_takes_its_plan_exactly_once()
    {
        var registry = new TrackOwnerRegistry();
        RunLease run = registry.BeginRun(registry.Register(7), 1);
        SkillExecutionPlan plan = TimedPlan();
        registry.SetRunPlan(run, plan);
        var again = Assert.Throws<System.InvalidOperationException>(() => registry.SetRunPlan(run, plan));
        StringAssert.Contains("already has its plan", again.Message);
        Assert.Throws<System.ArgumentNullException>(() => registry.SetRunPlan(registry.BeginRun(registry.Register(8), 2), null));
    }
}
