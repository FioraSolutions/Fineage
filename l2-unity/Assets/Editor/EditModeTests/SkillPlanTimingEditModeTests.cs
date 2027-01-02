using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Skill-flow step 4a (#2164): the cast's launch/end timing is part of the <see cref="SkillExecutionPlan"/>, built once
/// by <see cref="SkillPlanTimingResolver"/> from the plan's own phases and the server's MagicSkillUse, and is the only
/// input of MagicCastData. Server parity: the hit time is the skillTime Mobius sends (Creature.java:1809-1832, sent at
/// :1943), never re-derived on the client.
/// </summary>
public sealed class SkillPlanTimingEditModeTests
{
    const int ObjectId = 900088;
    const int OtherId = 900089;
    const int WindStrike = 1177;

    SkillgrpTable _skills;
    GameObject _root;
    PlayerEntity _caster;
    IAnimationManager _savedAnimations;
    IAnimationManager _savedAnimationPackets;

    [OneTimeSetUp]
    public void LoadSkillgrp()
    {
        _skills = new SkillgrpTable();
        _skills.Initialize();
        SkillgrpTable.Bind(_skills);
        Assert.IsNotNull(TablePacketServices.SkillGrps.GetSkill(WindStrike, 1), "precondition: skillgrp row 1177/1 loaded");
    }

    [OneTimeTearDown]
    public void UnbindSkillgrp() => SkillgrpTable.Unbind();

    [SetUp]
    public void NewCaster()
    {
        _savedAnimations = ServicePacketServices.Animations;
        _savedAnimationPackets = AnimationPacketServices.Animations;
        AnimationPacketServices.UnbindGameScope();
        ControllerPacketServices.UnbindGameScope();
        GamePacketServices.UnbindGameScope();
        ServicePacketServices.EditorClearAnimationsBinding();

        _root = new GameObject("TimingCaster");
        _caster = _root.AddComponent<PlayerEntity>();
        _caster.Identity = new EntityIdentity { Id = ObjectId };
    }

    [TearDown]
    public void DestroyCaster()
    {
        if (_savedAnimations != null)
            ServicePacketServices.Bind(animations: _savedAnimations);
        else
            ServicePacketServices.EditorClearAnimationsBinding();
        if (_savedAnimationPackets != null)
            AnimationPacketServices.Bind(animations: _savedAnimationPackets);
        else
            AnimationPacketServices.UnbindGameScope();
        SkillCastPipelinePacketServices.Pipeline.Clear();
        UnityEngine.Object.DestroyImmediate(_root);
    }

    static SkillPlanTiming Timing(int serverMs, float flightMs = 0f, float[] clips = null, int target = 0, float shot = 0f) =>
        new SkillPlanTiming(serverMs, flightMs, SkillPlanPhaseLength.Clips(clips ?? Array.Empty<float>()), shot, 1, false, target, 0);

    static MagicSkillUseDto Use(int skillId, int targetId, int hitTimeMs)
    {
        var use = new MagicSkillUseDto();
        use.InitFromNet(ObjectId, targetId, skillId, 1, hitTimeMs, hitTimeMs, 0, 0, 0, 0, 0, 0, 0);
        return use;
    }

    /// <summary>
    /// DeepSeek round 3 (#2208): one MagicSkillUse opens one hold. A second bind throws (naming skill and caster) and keeps
    /// the first hold; it never silently re-points the cast at the newer channel hold.
    /// </summary>
    [Test]
    public void BindCastHold_on_an_already_bound_use_throws_and_keeps_the_first_hold()
    {
        try
        {
            MagicSkillUseDto use = Use(WindStrike, 0, 900);
            Assert.IsFalse(use.CastHold.HasOwner, "precondition: a fresh use owns no hold");
            AnimChannel.Handle first = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
            use.BindCastHold(first);
            Assert.IsTrue(use.CastHold.HasOwner);

            AnimChannel.Handle second = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
            var failure = Assert.Throws<InvalidOperationException>(() => use.BindCastHold(second));
            StringAssert.Contains("skill=" + WindStrike, failure.Message);
            StringAssert.Contains("objectId=" + ObjectId, failure.Message);
            Assert.IsFalse(AnimChannel.IsCurrent(use.CastHold), "the use still carries the FIRST hold (replaced by the second Begin), not the second");
            Assert.IsTrue(AnimChannel.IsCurrent(second), "the refused bind did not touch the channel");
        }
        finally
        {
            AnimChannel.Clear();
        }
    }

    /// <summary>
    /// DeepSeek round 4 (#2208): PresentLocal checks that the cast has no hold yet BEFORE it opens one, so a duplicate
    /// presentation throws without opening a hold nobody is bound to. The check is the DTO's own (RequireCastHoldUnbound).
    /// </summary>
    [Test]
    public void A_duplicate_presentation_is_refused_before_it_opens_a_hold()
    {
        try
        {
            MagicSkillUseDto use = Use(WindStrike, 0, 900);
            use.RequireCastHoldUnbound();
            AnimChannel.Handle first = AnimChannel.Begin(AnimChannel.Kind.Cast, new EntityHandle(ObjectId, 1));
            use.BindCastHold(first);
            // Bound once: the production guard refuses a second bind of the same use.
            var rebound = Assert.Throws<InvalidOperationException>(() => use.BindCastHold(first));
            StringAssert.Contains("skill=" + WindStrike, rebound.Message);

            // What PresentLocal does first on a second presentation of the same use: refused, and nothing was opened.
            var failure = Assert.Throws<InvalidOperationException>(() => use.RequireCastHoldUnbound());
            StringAssert.Contains("skill=" + WindStrike, failure.Message);
            Assert.IsTrue(AnimChannel.IsCurrent(first), "the refused duplicate opened no new hold: the first is still current");
            Assert.IsTrue(AnimChannel.IsCurrent(use.CastHold), "the use still carries its own hold, which is the current one");
        }
        finally
        {
            AnimChannel.Clear();
        }
    }

    SkillExecutionPlan RealPlan(MagicSkillUseDto use, SkillPlanKind kind, string[] cycle, IAnimationManager animations) =>
        SkillExecutionPlanResolver.Build(new SkillPlanRequest(
            use.SkillId, use.SkillLvl, kind, cycle,
            phases => SkillPlanTimingResolver.Build(use, _caster, animations, phases)));

    [Test]
    public void Plan_carries_the_server_hit_time_and_timing_unchanged()
    {
        SkillPlanTiming timing = Timing(1234, 300f, new[] { 0.4f, 0.6f }, 7, 0.25f);
        SkillExecutionPlan plan = SkillExecutionPlanResolver.Build(
            new SkillPlanRequest(WindStrike, 1, SkillPlanKind.Magic, new[] { "CastEnd_A", "MagicShot_A" }, _ => timing));

        Assert.AreSame(timing, plan.Timing);
        Assert.AreEqual(1234, plan.Timing.ServerCastMs, "MagicSkillUse.hitTime is the one hit-time source");
        Assert.AreEqual(300f, plan.Timing.FlightMs);
        CollectionAssert.AreEqual(new[] { 0.4f, 0.6f }, plan.Timing.ClipDurations);
        Assert.AreEqual(0.25f, plan.Timing.ShotEventSeconds);
        Assert.AreEqual(7, plan.Timing.TargetObjectId);
    }

    [Test]
    public void A_cast_without_timing_cannot_be_planned()
    {
        var missing = Assert.Throws<ArgumentException>(() => SkillExecutionPlanResolver.Build(
            new SkillPlanRequest(WindStrike, 1, SkillPlanKind.Magic, new[] { "CastEnd_A" }, null)));
        StringAssert.Contains("skill=1177", missing.Message);
        StringAssert.Contains("MagicSkillUse.hitTime", missing.Message);
    }

    /// <summary>DeepSeek r1 #1: the timing reads the clips of the plan's phases — the cycle the caller resolved — not a second combo lookup.</summary>
    [Test]
    public void Timing_reads_the_clips_of_the_plan_phases_not_a_second_combo()
    {
        var noManager = Assert.Throws<InvalidOperationException>(() =>
            RealPlan(Use(WindStrike, OtherId, 1500), SkillPlanKind.Magic, new[] { "CastEnd_PlanOnly", "MagicShot_PlanOnly" }, null));

        StringAssert.Contains("skill=1177", noManager.Message);
        StringAssert.Contains("no IAnimationManager", noManager.Message);
        StringAssert.Contains("[CastEnd_PlanOnly,MagicShot_PlanOnly]", noManager.Message,
            "the clip names come from the plan phases, the same cycle the runner plays");
    }

    /// <summary>
    /// DeepSeek r1 #4/#9/#11: a whole plan through the real resolvers (skillgrp row 1177). Flight depends only on
    /// "self or not" (SetupDurationHelper.ResolveMagicFlightTimeMs); the target's position is not an input.
    /// </summary>
    [Test]
    public void Real_plan_of_a_cast_without_body_animation_takes_server_time_and_flight_from_data()
    {
        Skillgrp row = TablePacketServices.SkillGrps.GetSkill(WindStrike, 1);
        string[] none = SkillExecutionPlanResolver.NoBodyAnimationCombo(row.Animation).GetAnimCycle();

        SkillExecutionPlan atOther = RealPlan(Use(WindStrike, OtherId, 1500), SkillPlanKind.Magic, none, null);
        Assert.AreEqual(0, atOther.Phases.Count);
        Assert.AreEqual(1500, atOther.Timing.ServerCastMs);
        Assert.AreEqual(row.CastStyle, atOther.Timing.CastStyle);
        Assert.AreEqual(OtherId, atOther.Timing.TargetObjectId);
        Assert.AreEqual(SkillVisualRuntime.FlightSeconds(WindStrike, 1) * 1000f, atOther.Timing.FlightMs, 1e-3f,
            "a non-self cast flies the authored usk flying time");
        CollectionAssert.IsEmpty(atOther.Timing.ClipDurations);

        SkillExecutionPlan atSelf = RealPlan(Use(WindStrike, ObjectId, 1500), SkillPlanKind.Magic, none, null);
        Assert.AreEqual(0f, atSelf.Timing.FlightMs, "a self cast has nothing flying");
    }

    [Test]
    public void Flight_depends_only_on_self_or_not()
    {
        Assert.AreEqual(0f, SetupDurationHelper.ResolveMagicFlightTimeMs(WindStrike, 1, true));
        Assert.AreEqual(SkillVisualRuntime.FlightSeconds(WindStrike, 1) * 1000f,
            SetupDurationHelper.ResolveMagicFlightTimeMs(WindStrike, 1, false), 1e-3f);
    }

    /// <summary>DeepSeek r1 #5/#10: no NaN/negative timing, no phase without a clip.</summary>
    [Test]
    public void Timing_rejects_invalid_values_and_owns_its_clip_lengths()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Timing(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Timing(800, float.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => Timing(800, -5f));
        Assert.Throws<ArgumentOutOfRangeException>(() => Timing(800, 0f, null, 0, float.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => Timing(800, 0f, null, 0, -0.1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => Timing(800, 0f, new[] { 0.4f, 0f }), "a phase without a clip");
        Assert.Throws<ArgumentOutOfRangeException>(() => Timing(800, 0f, new[] { float.NaN }));

        var clips = new[] { 0.5f, 0.25f };
        SkillPlanTiming timing = Timing(800, 0f, clips);
        clips[0] = 9f;
        Assert.AreEqual(0.5f, timing.ClipDurations[0], "the plan is immutable: a copy of the clip lengths");
    }

    [Test]
    public void A_cast_of_a_skill_without_a_skillgrp_row_never_reaches_the_timing_it_is_refused_at_the_packet()
    {
        // Skill-flow step 6: MagicSkillUseDto.InitFromNet classifies the packet and refuses a skill with no skillgrp row,
        // naming the skill, level and data file, so a cast timing is never built for one.
        var missing = Assert.Throws<InvalidOperationException>(() => Use(999991, ObjectId, 1500));
        StringAssert.Contains("skillId=999991 level=1", missing.Message);
        StringAssert.Contains("Skillgrp_Interlude.txt", missing.Message);
    }

    [Test]
    public void MagicCastData_is_filled_from_the_plan_timing()
    {
        SkillPlanTiming timing = Timing(1500, 500f, new[] { 0.4f, 0.6f }, 7, 0.3f);
        _caster.ApplyCastTiming(WindStrike, timing);

        MagicCastData cast = _caster.GetMagicCastData();
        Assert.AreEqual(WindStrike, cast.SkillId);
        Assert.AreEqual(1.5f, cast.HitTime, 1e-4f, "server ms → seconds, no client re-scale");
        Assert.AreEqual(0.5f, cast.FlightTime, 1e-4f);
        Assert.AreEqual(7, cast.TargetObjectId);
        Assert.AreEqual(0.4f, timing.Cast.DurMid, 1e-4f, "clip 0");
        Assert.AreEqual(0.6f, timing.Cast.DurEnd, 1e-4f, "clip 1");
        Assert.AreEqual(0.3f, cast.shotEventTime, 1e-4f, "shot event of the release clip");
    }

    /// <summary>
    /// DeepSeek r2 #1: body-less cast holds through server hit time, then releases the channel once.
    /// </summary>
    [UnityTest]
    public System.Collections.IEnumerator Cast_without_body_animation_runs_an_empty_plan_and_releases_the_channel_once()
    {
        var manager = new AnimationManager();
        IAnimationManager prevAnim = ControllerPacketServices.Animations;
        ControllerPacketServices.Bind(animations: manager);
        EntityHandle pawn = manager.RegisterController(
            ObjectId,
            new SkillAnimationUnplayablePhaseEditModeTests.FakeAnimationController("TimingCaster"),
            _caster);

        SkillExecutor executor = _root.AddComponent<SkillExecutor>();
        var ends = new List<SkillRunEnd>();
        executor.OnAllAnimationFinished += (_, end, __) => ends.Add(end);
        try
        {
            Skillgrp row = TablePacketServices.SkillGrps.GetSkill(WindStrike, 1);

            MagicSkillUseDto use1 = Use(WindStrike, OtherId, 80);
            SkillExecutionPlan plan = executor.ExecuteCast(
                use1, _caster, SkillPlanKind.Magic,
                SkillExecutionPlanResolver.NoBodyAnimationCombo(row.Animation), null, out Task run);

            Assert.IsNotNull(plan);
            Assert.AreEqual(0, plan.Phases.Count);
            Assert.IsFalse(run.IsCompleted, "presentation hold is asynchronous");
            float budget = 5f;
            while (!run.IsCompleted && budget > 0f)
            {
                budget -= 0.05f;
                yield return null;
            }

            Assert.IsTrue(run.IsCompleted, "presentation hold must finish");
            Assert.IsFalse(run.IsFaulted);
            CollectionAssert.AreEqual(new[] { SkillRunEnd.Completed }, ends, "one exit, once");
            Assert.IsFalse(AnimChannel.IsHeld(AnimChannel.Kind.Cast), "the run released the channel");
            Assert.IsFalse(MagicSkillPresentation.CancelCastChannel(ObjectId, "after-run"), "nothing left for a second release");
            MagicCastData cast = _caster.GetMagicCastData();
            Assert.AreEqual(WindStrike, cast.SkillId);
            Assert.AreEqual(1.5f, cast.HitTime, 1e-4f);
        }
        finally
        {
            manager.UnregisterController(pawn);
            ControllerPacketServices.Bind(animations: prevAnim);
            AnimChannel.Clear();
            CastLease.Clear();
        }
    }

    /// <summary>DeepSeek r2 #5: a missing runner is an explicit error, not a NullReferenceException.</summary>
    [Test]
    public void Executor_without_a_runner_reports_it_and_tells_subscribers_broken()
    {
        SkillExecutor executor = _root.AddComponent<SkillExecutor>();
        typeof(SkillExecutor).GetField("_animRunner", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(executor, null);
        var ends = new List<SkillRunEnd>();
        executor.OnAllAnimationFinished += (_, end, __) => ends.Add(end);

        UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("no SkillAnimationRunner.*skill=1177"));
        Assert.IsNull(executor.ExecuteCast(Use(WindStrike, OtherId, 1500), _caster, SkillPlanKind.Magic,
            new AnimationCombo("t", new[] { "none" }, string.Empty), null, out Task run));
        Assert.IsTrue(run.IsCompleted);
        CollectionAssert.AreEqual(new[] { SkillRunEnd.Broken }, ends);
    }

    /// <summary>
    /// DeepSeek r2 #2: the cast sound's self test is the dev rule — the packet names the caster, OR the resolved target
    /// (packet target, else the caster's own current target when TargetId == 0) is the caster's transform.
    /// </summary>
    [Test]
    public void Cast_sound_self_cast_matches_dev_for_a_missing_packet_target()
    {
        Assert.IsTrue(SkillCastSound.IsSelfCastTarget(_caster, ObjectId, null), "packet names the caster");
        Assert.IsTrue(SkillCastSound.IsSelfCastTarget(_caster, 0, _caster.transform), "TargetId 0 and the caster targets itself");
        Assert.IsFalse(SkillCastSound.IsSelfCastTarget(_caster, 0, null), "TargetId 0, no target");
        Assert.IsFalse(SkillCastSound.IsSelfCastTarget(_caster, OtherId, _root.transform.parent), "another target");
        Assert.IsFalse(SkillCastSound.IsSelfCastTarget(null, ObjectId, null));
    }

    /// <summary>
    /// CI guard against the parallel paths this step removed: casts enter only through SkillExecutor.ExecuteCast,
    /// and MagicCastData is written only from the plan timing (Entity.ApplyCastTiming).
    /// </summary>
    [Test]
    public void No_parallel_cast_or_timing_entry_points_exist()
    {
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        Assert.IsNull(typeof(Entity).GetMethod("SetupTotalCastDuration", all), "cast timing outside the plan");
        Assert.IsNull(typeof(SetupDurationHelper).GetMethod("SetupDurationIfHitTimeNot0", all), "cast timing outside the plan");
        Assert.IsNull(typeof(SetupDurationHelper).GetMethod("BuildOrderedCycleForOverrideTiming", all), "a second cycle for timing");
        Assert.IsNull(typeof(SkillExecutor).GetMethod("ExecuteSkill", all), "second executor entry");
        Assert.IsNull(typeof(SkillExecutor).GetMethod("ExecuteSkillOverride", all), "second executor entry");
        Assert.IsNotNull(typeof(SkillExecutor).GetMethod("ExecuteCast", all));
    }
}
