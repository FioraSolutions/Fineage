using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Skill-flow step 4a (#2164): the cast's launch/end timing is part of the <see cref="SkillExecutionPlan"/>, built once
/// by <see cref="SkillPlanTimingResolver"/> from the server's MagicSkillUse, and is the only input of MagicCastData.
/// Server parity: the hit time is the skillTime Mobius sends (Creature.java:1809-1832, sent at :1943), never re-derived.
/// </summary>
public sealed class SkillPlanTimingEditModeTests
{
    const int ObjectId = 900088;

    static SkillPlanTiming Timing(int serverMs, float flightMs = 0f, float[] clips = null, int target = 0) =>
        new SkillPlanTiming(serverMs, flightMs, clips ?? Array.Empty<float>(), 0f, 1, false, target);

    [Test]
    public void Plan_carries_the_server_hit_time_unchanged()
    {
        SkillPlanTiming timing = Timing(1234, 300f, new[] { 0.4f, 0.6f }, 7);
        SkillExecutionPlan plan = SkillExecutionPlanResolver.Build(
            new SkillPlanRequest(1177, 1, SkillPlanKind.Magic, new[] { "CastEnd_A", "MagicShot_A" }, timing));

        Assert.AreSame(timing, plan.Timing);
        Assert.AreEqual(1234, plan.Timing.ServerCastMs, "MagicSkillUse.hitTime is the one hit-time source");
    }

    [Test]
    public void A_cast_without_timing_cannot_be_planned()
    {
        var missing = Assert.Throws<ArgumentException>(() => SkillExecutionPlanResolver.Build(
            new SkillPlanRequest(1177, 1, SkillPlanKind.Magic, new[] { "CastEnd_A" }, null)));
        StringAssert.Contains("skill=1177", missing.Message);
        StringAssert.Contains("MagicSkillUse.hitTime", missing.Message);
    }

    [Test]
    public void Timing_rejects_a_negative_server_hit_time_and_owns_its_clip_lengths()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Timing(-1));

        var clips = new[] { 0.5f, 0.25f };
        SkillPlanTiming timing = Timing(800, 0f, clips);
        clips[0] = 9f;
        Assert.AreEqual(0.5f, timing.ClipDurations[0], "the plan is immutable: a copy of the clip lengths");
    }

    [Test]
    public void Cast_timing_of_a_skill_without_a_skillgrp_row_names_the_skill_and_the_data_path()
    {
        var root = new GameObject("TimingCaster");
        try
        {
            PlayerEntity caster = root.AddComponent<PlayerEntity>();
            caster.Identity = new EntityIdentity { Id = ObjectId };
            var use = new MagicSkillUseDto();
            use.InitFromNet(ObjectId, ObjectId, 999991, 1, 1500, 0);

            var missing = Assert.Throws<InvalidOperationException>(
                () => SkillPlanTimingResolver.Build(use, caster, null));
            StringAssert.Contains("skill=999991", missing.Message);
            StringAssert.Contains("Data/skillgrp", missing.Message);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void MagicCastData_is_filled_from_the_plan_timing()
    {
        var root = new GameObject("TimingCaster");
        try
        {
            PlayerEntity caster = root.AddComponent<PlayerEntity>();
            caster.Identity = new EntityIdentity { Id = ObjectId };

            caster.ApplyCastTiming(1177, Timing(1500, 500f, new[] { 0.4f, 0.6f }, 7));

            MagicCastData cast = caster.GetMagicCastData();
            Assert.AreEqual(1177, cast.SkillId);
            Assert.AreEqual(1.5f, cast.HitTime, 1e-4f, "server ms → seconds, no client re-scale");
            Assert.AreEqual(0.5f, cast.FlightTime, 1e-4f);
            Assert.AreEqual(7, cast.TargetObjectId);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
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
        Assert.IsNull(typeof(SkillExecutor).GetMethod("ExecuteSkill", all), "second executor entry");
        Assert.IsNull(typeof(SkillExecutor).GetMethod("ExecuteSkillOverride", all), "second executor entry");
        Assert.IsNotNull(typeof(SkillExecutor).GetMethod("ExecuteCast", all));
    }
}
