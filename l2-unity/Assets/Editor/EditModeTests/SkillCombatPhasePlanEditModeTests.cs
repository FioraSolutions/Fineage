using System;
using NUnit.Framework;

/// <summary>
/// #2168 (skill-flow step 4c): the final combat state of every swing of a physical skill is resolved once,
/// into the plan, from the caster's body profile (race + weapon), not at play time from the pawn. A swing the
/// body has no combat state for is missing data and throws naming the skill, race, weapon and stem.
/// </summary>
public sealed class SkillCombatPhasePlanEditModeTests
{
    const int ObjectId = 900088;

    [OneTimeSetUp]
    public void LoadAnimTweenTable() => AnimTweenTable.Instance.Initialize();

    static SkillBodyProfile Body(string race, string weapon, Func<string, bool> hasState) =>
        new SkillBodyProfile(new EntityHandle(ObjectId, 1), race, weapon, hasState, _ => null, new SkillAnimationMissLog(new UnityConsoleMissSink()));

    static SkillExecutionPlan Build(int skillId, string[] cycle, Func<SkillBodyProfile> bodyOf) =>
        SkillExecutionPlanResolver.Build(new SkillPlanRequest(
            skillId, 1, SkillPlanKind.Physical, cycle,
            _ => new SkillPlanTiming(0, 0f, SkillPlanPhaseLength.Clips(Array.Empty<float>()), 0f, 1, false, 0, 60000), bodyOf));

    [Test]
    public void Swings_are_resolved_once_into_the_plan_from_the_body_race_and_weapon()
    {
        int reads = 0;
        SkillBodyProfile elfBow = Body("FElf", "bow", s => s.EndsWith("_bow", StringComparison.Ordinal));
        SkillExecutionPlan plan = Build(16, new[] { "SpAtk01", "SpAtk02" }, () => { reads++; return elfBow; });

        Assert.AreEqual(1, reads, "the body is read once per plan, not once per swing or at play time");
        for (int i = 0; i < plan.Phases.Count; i++)
        {
            SkillPlanPhase phase = plan.Phases[i];
            Assert.IsTrue(phase.Combat.HasValue, "phase " + i + " carries its resolved combat state");
            CombatPhaseResolution combat = phase.Combat.Value;
            Assert.AreEqual(CombatPhaseStatus.AnimatorState, combat.Status);
            Assert.AreEqual("FElf", combat.RaceName);
            Assert.AreEqual(16, combat.SkillId, "the miss context names the planned skill, not the pawn's cast data");
            Assert.AreEqual(combat.StateName, phase.FinishEvent, "the awaited finish is the resolved state");
        }

        CollectionAssert.AreEqual(
            new[] { "SpAtk01_bow", "SpAtk02_bow" },
            new[] { plan.Phases[0].FinishEvent, plan.Phases[1].FinishEvent });
    }

    [Test]
    public void A_swing_with_no_combat_state_for_the_body_throws_naming_skill_race_weapon_and_stem()
    {
        var error = Assert.Throws<ArgumentException>(() =>
            Build(77, new[] { "Jump08" }, () => Body("MFighter", "dual", _ => false)));

        StringAssert.Contains("skill=77", error.Message);
        StringAssert.Contains("race=MFighter", error.Message);
        StringAssert.Contains("weapon=dual", error.Message);
        StringAssert.Contains("stem=Jump08", error.Message);
    }

    /// <summary>
    /// The stem IS a combat name (jatk), the resolver recognizes it and returns the phase with status
    /// Unresolved: the body's template has no such state and no 1HS fallback. That is the Unresolved branch of
    /// SkillBodyProfile.ResolveSwing (the Jump08 case above is a name the resolver does not recognize at all, null).
    /// </summary>
    [Test]
    public void A_recognized_jatk_swing_that_resolves_to_unresolved_for_the_body_throws_naming_skill_race_weapon_and_stem()
    {
        CombatPhaseResolution? direct = SkillAnimationResolver.ResolveCombatPhaseForTrigger(
            "jatk01_pole", "MFighter", 78, _ => false, new SkillAnimationMissLog(new UnityConsoleMissSink()), _ => null);
        Assert.IsTrue(direct.HasValue, "precondition: jatk01_pole is recognized as a combat name");
        Assert.AreEqual(CombatPhaseStatus.Unresolved, direct.Value.Status, "precondition: no state for this body");

        var error = Assert.Throws<ArgumentException>(() =>
            Build(78, new[] { "jatk01" }, () => Body("MFighter", "pole", _ => false)));

        StringAssert.Contains("skill=78", error.Message);
        StringAssert.Contains("race=MFighter", error.Message);
        StringAssert.Contains("weapon=pole", error.Message);
        StringAssert.Contains("stem=jatk01", error.Message);
    }

    [Test]
    public void Swings_without_a_body_are_an_error_but_an_authored_empty_plan_needs_none()
    {
        var error = Assert.Throws<ArgumentException>(() => Build(56, new[] { "SpAtk08" }, null));
        StringAssert.Contains("skill=56", error.Message);
        StringAssert.Contains("BodyProfileOf", error.Message);

        int reads = 0;
        SkillExecutionPlan none = Build(56, new[] { "none", "none" }, () => { reads++; return null; });
        Assert.AreEqual(0, none.Phases.Count);
        Assert.AreEqual(0, reads, "no swing, no body read");
    }
}
