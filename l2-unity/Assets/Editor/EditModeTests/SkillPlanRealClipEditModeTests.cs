using System;
using NUnit.Framework;

/// <summary>
/// #2172 (DeepSeek r2 point 3 on #2165): the real skill 1177 plan, timed by the production
/// <see cref="SkillPlanTimingResolver.Build"/> over a real <see cref="AnimationManager"/> with the shipped MFighter body
/// registered. Every phase clip of the plan must resolve to a clip of that body (a positive length), which the older
/// timing tests could not show because they used unresolvable clip names or no manager.
/// </summary>
public sealed class SkillPlanRealClipEditModeTests
{
    const int ObjectId = 900091;
    const int WindStrike = 1177;

    [OneTimeSetUp]
    public void BindProductionSkillgrp() => EditModeSkillgrp.Bind();

    [Test]
    public void Skill_1177_plan_resolves_every_phase_clip_on_the_registered_MFighter_body()
    {
        using (var real = new SkillPlanRealTiming(ObjectId))
        {
            MagicSkillUseDto use = real.Use(WindStrike, 4000, 4000);
            SkillExecutionPlan plan = real.Build(
                use, SkillPlanKind.Magic, new[] { "CastMidAnimName", "CastEndAnimName", "MagicShotAnimName" });

            Assert.AreEqual(3, plan.Phases.Count, "tag E: CastMid, CastEnd, MagicShot");
            Assert.AreEqual(plan.Phases.Count, plan.Timing.ClipDurations.Length, "one length per phase");
            for (int i = 0; i < plan.Phases.Count; i++)
            {
                string[] one = real.Manager.GetOverrideClipsDurations(ObjectId, new[] { plan.Phases[i].Clip })
                    ?? Array.Empty<float>();
                Assert.AreEqual(1, one.Length, "phase " + i + " '" + plan.Phases[i].Clip + "': the body returns its length");
                Assert.Greater(one[0], 0f, "phase " + i + " '" + plan.Phases[i].Clip + "' resolves to a clip of MFighter");
                Assert.AreEqual(one[0], plan.Timing.ClipDurations[i], 1e-5f,
                    "phase " + i + ": the plan timing carries the length of the clip the body has");
            }
        }
    }
}
