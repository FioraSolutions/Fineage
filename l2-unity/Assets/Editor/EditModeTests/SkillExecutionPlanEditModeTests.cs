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
    /// <summary>MagicSkillUseDto.InitFromNet classifies every cast from the production skillgrp table and refuses to run without it.</summary>
    [OneTimeSetUp]
    public void BindProductionSkillgrp() => EditModeSkillgrp.Bind();

    const int ObjectId = 900077;
    /// <summary>A server cast the synthetic plans carry: a plan with phases needs a positive run deadline.</summary>
    const int ServerCastTimeMs = 60000;
    const int WindStrikeHitTimeMs = 4000;

    /// <summary>A dual-wield MFighter whose template owns every combat state (the plan resolves swings from it, #2168).</summary>
    static SkillBodyProfile DualFighter() =>
        new SkillBodyProfile(new EntityHandle(ObjectId, 1), "MFighter", "dual", _ => true, _ => null, new SkillAnimationMissLog(new UnityConsoleMissSink()));

    SkillPlanRealTiming _real;

    [SetUp]
    public void BuildRealBody() => _real = new SkillPlanRealTiming(ObjectId, "MFighter");

    /// <summary>
    /// #2173: the plan through the production timing (SkillPlanTimingResolver.Build) over the registered MFighter body,
    /// not a fabricated SkillPlanTiming. The synthetic cycle names "clipN" of the slot test stand for the retail cast
    /// tokens CastMid/CastEnd/MagicShot (AnimationCombo tag E, with the file's "AnimName" suffix stripped by
    /// SkillgrpTable.ClearCombo as in production), which the body has.
    /// </summary>
    SkillExecutionPlan Build(int skillId, SkillPlanKind kind, string[] cycle)
    {
        string[] real = cycle;
        if (cycle != null)
        {
            real = new string[cycle.Length];
            for (int i = 0; i < cycle.Length; i++)
                real[i] = RetailCastToken(cycle[i]);
        }
        // Retail hit time of Wind Strike (skillgrp 1177 hit_time=4.0); the cast time keeps the long run deadline.
        MagicSkillUseDto use = Use(skillId, WindStrikeHitTimeMs, ServerCastTimeMs);
        return _real.Build(use, kind, real, DualFighter);
    }

    static readonly string[] RetailCastTokens = { "CastMid", "CastEnd", "MagicShot", "MagicShot" };

    static string RetailCastToken(string name)
    {
        if (name == null || !name.StartsWith("clip", StringComparison.Ordinal))
            return name;
        // "clip" alone names no index: it is not a synthetic clipN and goes to the plan as written.
        if (!int.TryParse(name.Substring(4), out int n))
            return name;
        return RetailCastTokens[Math.Min(n, RetailCastTokens.Length - 1)];
    }

    static MagicSkillUseDto UseWithHold(AnimChannel.Handle hold)
    {
        MagicSkillUseDto use = Use(56, 0, 900);
        use.BindCastHold(hold);
        return use;
    }

    static MagicSkillUseDto Use(int skillId, int targetId, int hitTimeMs)
    {
        var use = new MagicSkillUseDto();
        use.InitFromNet(ObjectId, targetId, skillId, 1, hitTimeMs, hitTimeMs, 0, 0, 0, 0, 0, 0, 0);
        return use;
    }

    [TearDown]
    public void ClearChannels()
    {
        _real?.Dispose();
        AnimChannel.Clear();
        CastLease.Clear();
    }

    /// <summary>
    /// #2226 5b review r1 (R5): a plan with phases whose run deadline is not positive would expire on its first frame, so it is
    /// refused naming the skill and level; a plan with no phases has no run to bound.
    /// </summary>
    [Test]
    public void A_plan_with_phases_and_no_positive_run_deadline_is_refused_naming_skill_and_level()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => SkillExecutionPlan.RequireRunDeadline(77, 3, 2, 0, 0, 0f));
        StringAssert.Contains("skill=77 level=3", ex.Message);
        Assert.Throws<InvalidOperationException>(() => SkillExecutionPlan.RequireRunDeadline(77, 3, 1, 0, 0, float.NaN));

        Assert.AreEqual(0f, SkillExecutionPlan.RequireRunDeadline(77, 3, 0, 0, 0, 0f), 1e-5f,
            "no phases with hitTime 0: channel releases immediately; VFX lifetime is pipeline-owned");
        Assert.AreEqual(1.5f, SkillExecutionPlan.RequireRunDeadline(77, 3, 0, 1500, 1500, 0f), 1e-5f,
            "no phases: presentation hold bounds the body-less run");
        Assert.AreEqual(1.5f, SkillExecutionPlan.RequireRunDeadline(77, 3, 2, 1500, 1500, 0.4f), 1e-5f, "the server cast is the later");
        Assert.AreEqual(2.5f, SkillExecutionPlan.RequireRunDeadline(77, 3, 2, 1500, 1500, 2.5f), 1e-5f, "the phase walls are the later");
    }

    [Test]
    public void Physical_plan_plays_each_authored_SpAtk_phase_as_a_combat_state_of_the_body()
    {
        SkillExecutionPlan plan = Build(1, SkillPlanKind.Physical, new[] { "SpAtk08", "none", " SpAtk13 ", "", "SpAtk22" });

        Assert.AreEqual(1, plan.SkillId);
        Assert.AreEqual(SkillPlanKind.Physical, plan.Kind);
        Assert.AreEqual(AnimChannel.Kind.Cast, plan.Channel);
        CollectionAssert.AreEqual(
            new[] { "SpAtk08_", "SpAtk13_", "SpAtk22_" },
            new[] { plan.Phases[0].Trigger, plan.Phases[1].Trigger, plan.Phases[2].Trigger });
        for (int i = 0; i < plan.Phases.Count; i++)
        {
            Assert.AreEqual(i, plan.Phases[i].Index);
            Assert.AreEqual(SkillPlanPlayback.CombatTrigger, plan.Phases[i].Playback);
            Assert.IsNull(plan.Phases[i].OverrideClip);
            Assert.IsTrue(plan.Phases[i].Combat.HasValue, "the body's combat state is resolved into the plan (#2168)");
            Assert.AreEqual(plan.Phases[i].Combat.Value.StateName, plan.Phases[i].FinishEvent,
                "the combat finish is the body's resolved phase state");
        }
        CollectionAssert.AreEqual(
            new[] { "SpAtk08_dual", "SpAtk13_dual", "SpAtk22_dual" },
            new[] { plan.Phases[0].FinishEvent, plan.Phases[1].FinishEvent, plan.Phases[2].FinishEvent });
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
            Assert.AreEqual(RetailCastTokens[i], phase.OverrideClip, "the cycle entry is played in its slot");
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

        // skill 0 never reaches the plan resolver: the MagicSkillUse itself is refused when its DTO is built
        // (MagicSkillPresentation.Classify), naming the id and the skillgrp path.
        var noId = Assert.Throws<InvalidOperationException>(() => Build(0, SkillPlanKind.Magic, new[] { "clip" }), "no skill id is no plan");
        StringAssert.Contains("skillId=0", noId.Message);
        StringAssert.Contains("Skillgrp_Interlude.txt", noId.Message);
    }

    /// <summary>
    /// Null (and zero-length) cycle = missing data: an explicit error. A cycle whose entries are all
    /// "none" = the skill's authored "no body animation": an empty plan that completes. The two differ.
    /// </summary>
    [Test]
    public void Null_and_zero_length_cycle_are_errors_but_all_none_is_an_authored_empty_plan()
    {
        Assert.Throws<ArgumentException>(() => Build(56, SkillPlanKind.Physical, null));
        Assert.Throws<ArgumentException>(() => Build(56, SkillPlanKind.Physical, new string[0]));
        Assert.Throws<ArgumentException>(() => Build(56, SkillPlanKind.Magic, new string[0]));

        SkillExecutionPlan none = Build(56, SkillPlanKind.Physical, new[] { "none", "", "none" });
        Assert.AreEqual(0, none.Phases.Count, "authored none: nothing to play");
        Assert.AreEqual(0, Build(56, SkillPlanKind.Magic, new[] { "none", "none", "none" }).Phases.Count);
    }

    [Test]
    public void Unknown_plan_kind_and_missing_skill_row_name_what_is_missing()
    {
        var kind = Assert.Throws<InvalidOperationException>(() => Build(56, (SkillPlanKind)99, new[] { "SpAtk08" }));
        StringAssert.Contains("skill=56", kind.Message);
        // A missing skill row is refused by the same production check, at MagicSkillUse construction.
        var row = Assert.Throws<InvalidOperationException>(() => Build(0, SkillPlanKind.Magic, new[] { "clip" }));
        StringAssert.Contains("skillId=0", row.Message);
        StringAssert.Contains("no skillgrp row", row.Message);
        StringAssert.Contains("Skillgrp_Interlude.txt", row.Message);
    }

    static (SkillExecutor Executor, PlayerEntity Entity, GameObject Root, List<SkillRunEnd> Ends) NewExecutor()
    {
        var root = new GameObject("PlanExecutor");
        SkillExecutor executor = root.AddComponent<SkillExecutor>();
        PlayerEntity entity = root.AddComponent<PlayerEntity>();
        entity.Identity = new EntityIdentity { Id = ObjectId };
        var ends = new List<SkillRunEnd>();
        executor.OnAllAnimationFinished += (_, end, __) => ends.Add(end);
        return (executor, entity, root, ends);
    }

    /// <summary>
    /// Through the one production entry point (SkillExecutor.ExecuteCast, magic and physical): a cast
    /// whose plan cannot be built (missing skillgrp row) ends Broken exactly once through the awaited
    /// single exit, releases the cast channel MagicSkillUse opened and throws nothing at the caller.
    /// The executor catches every exception of the resolver (not only ArgumentException); the other
    /// exception type (unknown plan kind) is pinned at the resolver level above, since no production
    /// entry point can produce it.
    /// </summary>
    [Test]
    public void Executor_ends_an_unplannable_cast_broken_once_and_releases_its_channel()
    {
        (SkillExecutor executor, PlayerEntity entity, GameObject root, List<SkillRunEnd> ends) = NewExecutor();
        try
        {
            var combo = new AnimationCombo("tag", new[] { "SpAtk08", "none", "none" }, string.Empty);

            // 1-3. A cast without a skillgrp row (no skill id 0, unknown 999991) no longer reaches the executor: the packet's
            // MagicSkillUseDto.InitFromNet refuses it, naming the skill, level and skillgrp file (skill-flow step 6 review:
            // no unclassifiable MagicSkillUse). The executor's own unplannable exit stays pinned below
            // (Unplannable_cast_ends_broken_once_and_releases_its_channel) and by case 4.
            foreach (int missing in new[] { 0, 999991 })
            {
                var refused = Assert.Throws<InvalidOperationException>(() => Use(missing, 0, 900));
                StringAssert.Contains("skillId=" + missing + " level=1", refused.Message);
                StringAssert.Contains("Skillgrp_Interlude.txt", refused.Message);
            }
            Assert.IsEmpty(ends, "nothing ran");

            // 4. a caller without MagicSkillUse / without a combo: Broken with the reason, never a silent return
            AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
            LogAssert.Expect(LogType.Error, new Regex("\\[SkillRun\\] run broken objectId=" + ObjectId + " .*without MagicSkillUse"));
            Assert.IsNull(executor.ExecuteCast(null, entity, SkillPlanKind.Magic, combo, null, out Task noUse));
            Assert.IsTrue(noUse.IsCompleted);
            CollectionAssert.AreEqual(new[] { SkillRunEnd.Broken }, ends);

            ends.Clear();
            MagicSkillUseDto use4 = Use(1177, 0, 900);
            use4.BindCastHold(AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1)));
            LogAssert.Expect(LogType.Error, new Regex("\\[SkillRun\\] run broken objectId=" + ObjectId + " .*skill=1177.*no AnimationCombo"));
            Assert.IsNull(executor.ExecuteCast(use4, entity, SkillPlanKind.Magic, null, null, out Task noCombo));
            Assert.IsTrue(noCombo.IsCompleted);
            CollectionAssert.AreEqual(new[] { SkillRunEnd.Broken }, ends);
            Assert.IsFalse(AnimChannel.IsHeld(AnimChannel.Kind.Cast), "channel released");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    /// <summary>The runner's own unplannable exit (used by the executor): Broken once, channel released.</summary>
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
        AnimChannel.Handle castHold = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
        LogAssert.Expect(LogType.Error, new Regex("\\[SkillRun\\] run broken objectId=" + ObjectId + " .*skill=56"));

        var ends = new List<SkillRunEnd>();
        Task run = new SkillAnimationRunner().RunUnplannable(ObjectId, reason, UseWithHold(castHold), (end, _) => ends.Add(end));

        Assert.IsTrue(run.IsCompleted);
        CollectionAssert.AreEqual(new[] { SkillRunEnd.Broken }, ends);
        Assert.IsFalse(AnimChannel.IsHeld(AnimChannel.Kind.Cast), "the unplannable cast released its channel");
    }
}
