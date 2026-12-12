using NUnit.Framework;

/// <summary>
/// #2178: the phase speeds are computed once with the plan (<see cref="CastPhaseTimingMath"/>), carried by its phases
/// and handed to the animation layer through the run (<see cref="TrackOwnerRegistry.SetRunPhaseSpeeds"/>).
/// </summary>
public class CastPhaseSpeedsPlanEditModeTests
{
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
        var timing = new SkillPlanTiming(1733, 0f, new[] { 0.7f, 0.65f, 0.8f }, 0.4f, 9, true, 0);
        CastPhaseSpeeds speeds = timing.Cast.Speeds;
        Assert.Greater(speeds.Mid, 0f);
        Assert.AreNotEqual(speeds.Mid, speeds.Shot);

        SkillExecutionPlan plan = SkillExecutionPlanResolver.Build(new SkillPlanRequest(
            1, 1, SkillPlanKind.Physical, new[] { "SpAtk08", "SpAtk13", "SpAtk22" }, _ => timing));
        Assert.AreSame(speeds, plan.PhaseSpeeds);
        Assert.AreEqual(speeds.Mid, plan.Phases[0].Speed);
        Assert.AreEqual(speeds.End, plan.Phases[1].Speed);
        Assert.AreEqual(speeds.Shot, plan.Phases[2].Speed);
    }

    [Test]
    public void Run_carries_speeds_only_after_the_runner_hands_them_over_and_only_while_live()
    {
        var registry = new TrackOwnerRegistry();
        EntityHandle pawn = registry.Register(7);
        RunLease first = registry.BeginRun(pawn, 1);
        Assert.IsFalse(registry.TryGetRunPhaseSpeed(7, 0, out _), "nothing until the runner sets them");

        registry.SetRunPhaseSpeeds(first, new CastPhaseSpeeds(1f, 2f, 3f));
        Assert.IsTrue(registry.TryGetRunPhaseSpeed(7, 1, out float end));
        Assert.AreEqual(2f, end);

        RunLease second = registry.BeginRun(pawn, 2);
        Assert.IsFalse(registry.TryGetRunPhaseSpeed(7, 1, out _), "a newer run has not set its own: the old table does not leak");

        registry.SetRunPhaseSpeeds(second, new CastPhaseSpeeds(4f, 5f, 6f));
        Assert.IsTrue(registry.TryGetRunPhaseSpeed(7, 2, out float shot));
        Assert.AreEqual(6f, shot);

        registry.EndRun(second);
        Assert.IsFalse(registry.TryGetRunPhaseSpeed(7, 2, out _), "a finished run has no speeds");
        Assert.IsFalse(registry.TryGetRunPhaseSpeed(99, 0, out _), "an unregistered pawn has none");
    }

    [Test]
    public void Handing_over_no_speeds_is_an_error()
    {
        var registry = new TrackOwnerRegistry();
        RunLease run = registry.BeginRun(registry.Register(7), 1);
        Assert.Throws<System.ArgumentNullException>(() => registry.SetRunPhaseSpeeds(run, null));
    }
}
