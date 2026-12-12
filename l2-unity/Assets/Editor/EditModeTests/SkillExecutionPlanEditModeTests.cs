using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Skill-flow step 3: one immutable <see cref="SkillExecutionPlan"/> per cast, built only by
/// <see cref="SkillExecutionPlanResolver"/> from the skill's data; the runner executes it.
/// </summary>
public sealed class SkillExecutionPlanEditModeTests
{
    const int ObjectId = 900077;

    static SkillExecutionPlan Build(int skillId, SkillPlanKind kind, string[] cycle, double hitMs = 1080) =>
        SkillExecutionPlanResolver.Build(new SkillPlanRequest(skillId, 1, kind, cycle, hitMs));

    [TearDown]
    public void ClearChannels()
    {
        AnimChannel.Clear();
        CastMoveLock.Clear();
    }

    [Test]
    public void Physical_plan_plays_each_authored_SpAtk_phase_as_a_combat_state_of_the_body()
    {
        SkillExecutionPlan plan = Build(1, SkillPlanKind.Physical, new[] { "SpAtk08", "none", " SpAtk13 ", "", "SpAtk22" });

        Assert.AreEqual(1, plan.SkillId);
        Assert.AreEqual(SkillPlanKind.Physical, plan.Kind);
        Assert.AreEqual(1.08f, plan.HitSeconds, 1e-4f);
        Assert.AreEqual(AnimChannel.Kind.Cast, plan.Channel);
        CollectionAssert.AreEqual(
            new[] { "SpAtk08_", "SpAtk13_", "SpAtk22_" },
            new[] { plan.Phases[0].Trigger, plan.Phases[1].Trigger, plan.Phases[2].Trigger });
        for (int i = 0; i < plan.Phases.Count; i++)
        {
            Assert.AreEqual(i, plan.Phases[i].Index);
            Assert.AreEqual(SkillPlanPlayback.CombatTrigger, plan.Phases[i].Playback);
            Assert.IsNull(plan.Phases[i].OverrideClip);
            Assert.IsNull(plan.Phases[i].FinishEvent, "the combat finish is the body's resolved phase state");
        }
    }

    /// <summary>The cast slots per clip count (parity with the old runner's BuildTriggerPlan, now in the resolver).</summary>
    [TestCase(1, new[] { "CastEnd" })]
    [TestCase(2, new[] { "CastEnd2P", "MagicShot2P" })]
    [TestCase(3, new[] { "CastMid", "CastEnd", "MagicShot" })]
    [TestCase(4, new[] { "CastMid", "CastEnd", "MagicShot", "MagicShot" })]
    public void Magic_plan_puts_each_clip_in_its_cast_slot_and_awaits_that_slots_finish_event(int clips, string[] slots)
    {
        var cycle = new List<string>();
        for (int i = 0; i < clips; i++)
            cycle.Add("clip" + i);
        cycle.Insert(1, "none");

        SkillExecutionPlan plan = Build(1177, SkillPlanKind.Magic, cycle.ToArray());

        Assert.AreEqual(clips, plan.Phases.Count);
        for (int i = 0; i < clips; i++)
        {
            SkillPlanPhase phase = plan.Phases[i];
            Assert.AreEqual(SkillPlanPlayback.CastOverride, phase.Playback);
            Assert.AreEqual(slots[i], phase.Trigger);
            Assert.AreEqual("clip" + i, phase.OverrideClip);
            Assert.AreEqual(SkillAnimationDatabase.ResolveOverrideCompletionEventName(slots[i]), phase.FinishEvent);
            Assert.IsFalse(string.IsNullOrEmpty(phase.FinishEvent));
        }
    }

    [Test]
    public void Plan_is_immutable()
    {
        SkillExecutionPlan plan = Build(1, SkillPlanKind.Physical, new[] { "SpAtk08" });
        var phases = (ICollection<SkillPlanPhase>)plan.Phases;
        Assert.IsTrue(phases.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => phases.Add(default));
    }

    /// <summary>
    /// Missing skill data is an explicit error naming the skill and the data path. Before step 3 the
    /// runner turned a null cycle into an empty, Completed run: a cast with no AnimationCombo
    /// silently "succeeded" with no animation (SkillAnimationRunner.Lifecycle.cs on dev 161d018086:
    /// "no cycle data … is an empty cycle — a Completed no-op").
    /// </summary>
    [Test]
    public void Missing_cycle_is_an_explicit_error_with_skill_id_and_data_path()
    {
        var error = Assert.Throws<ArgumentException>(() => Build(56, SkillPlanKind.Physical, null));
        StringAssert.Contains("skill=56", error.Message);
        StringAssert.Contains("AnimationCombo", error.Message);

        Assert.Throws<ArgumentException>(() => Build(0, SkillPlanKind.Magic, new[] { "clip" }), "no skill id is no plan");
    }

    /// <summary>
    /// An unplannable cast ends Broken (not Completed) through the run's single exit: logged with the
    /// resolver's message, its cast channel released, the subscriber told once.
    /// </summary>
    [Test]
    public void Unplannable_cast_ends_broken_once_and_releases_its_channel()
    {
        string reason = null;
        try
        {
            Build(56, SkillPlanKind.Physical, null);
        }
        catch (ArgumentException missing)
        {
            reason = missing.Message;
        }

        Assert.IsNotNull(reason, "precondition: the cycle is missing");
        AnimChannel.Begin(AnimChannel.Kind.Cast, ObjectId);
        LogAssert.Expect(LogType.Error, new Regex("\\[SkillRun\\] run broken objectId=" + ObjectId + " .*skill=56"));

        var ends = new List<SkillRunEnd>();
        Task run = new SkillAnimationRunner().RunUnplannable(ObjectId, reason, (end, _) => ends.Add(end));

        Assert.IsTrue(run.IsCompleted);
        CollectionAssert.AreEqual(new[] { SkillRunEnd.Broken }, ends);
        Assert.IsFalse(AnimChannel.IsHeld(AnimChannel.Kind.Cast), "the unplannable cast released its channel");
    }
}
