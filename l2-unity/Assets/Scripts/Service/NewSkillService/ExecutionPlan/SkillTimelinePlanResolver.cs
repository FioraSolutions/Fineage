using System;

/// <summary>
/// Builds the unified <see cref="SkillTimelinePlan"/> from an immutable <see cref="SkillCastSnapshot"/> and the
/// skillgrp-driven <see cref="SkillExecutionPlan"/> / <see cref="SkillPlanTimingResolver"/> product. No caster-type,
/// weapon-kind or <c>is_magic</c> branches — only plan phases and timing fields.
/// </summary>
public static class SkillTimelinePlanResolver
{
    public static SkillTimelinePlan Build(in SkillCastSnapshot snapshot, SkillExecutionPlan executionPlan)
    {
        if (snapshot == null)
            throw new ArgumentNullException(nameof(snapshot));
        if (executionPlan == null)
            throw new ArgumentNullException(nameof(executionPlan));

        SkillPlanTiming timing = executionPlan.Timing;
        if (timing == null)
        {
            throw new InvalidOperationException(
                "[SkillTimelinePlan] skill=" + executionPlan.SkillId + " level=" + executionPlan.Level +
                " has no plan timing (SkillPlanTimingResolver)");
        }

        bool usesAnimationContact = PlanBooksAnimationContact(executionPlan);

        bool usesProjectile = timing.FlightMs > 0f && !snapshot.IsSelfTarget;
        bool instant = timing.ServerCastMs <= 0 && !usesAnimationContact;

        SkillDeliveryShape shape;
        if (instant)
            shape = SkillDeliveryShape.Instant;
        else if (usesAnimationContact)
            shape = SkillDeliveryShape.AnimationContact;
        else if (usesProjectile)
            shape = SkillDeliveryShape.Projectile;
        else
            shape = SkillDeliveryShape.ServerImpact;

        bool requiresRows = usesAnimationContact || usesProjectile || shape == SkillDeliveryShape.ServerImpact;

        int releaseNotifyMs = ReleaseNotifyMsOf(timing);
        var release = new SkillReleasePlan(timing.ServerCastMs, releaseNotifyMs, timing.FlightMs);
        var delivery = new SkillDeliveryPlan(shape, requiresRows, usesAnimationContact, usesProjectile);
        var timeout = SkillTimeoutPolicy.FromCast(snapshot);

        return new SkillTimelinePlan(executionPlan.SkillId, executionPlan.Level, release, delivery, timeout, executionPlan);
    }

    public static bool PlanBooksAnimationContact(SkillExecutionPlan executionPlan)
    {
        for (int i = 0; i < executionPlan.Phases.Count; i++)
        {
            SkillPlanPhase phase = executionPlan.Phases[i];
            if (phase.Playback == SkillPlanPlayback.CombatTrigger)
                return true;
            if (phase.Combat.HasValue && phase.Combat.Value.IsPlayable)
                return true;
        }
        return false;
    }

    /// <summary>Release wall in ms — shared by the skill timeline plan and cast SFX scheduling.</summary>
    public static int ReleaseNotifyMilliseconds(SkillPlanTiming timing) => ReleaseNotifyMsOf(timing);

    static int ReleaseNotifyMsOf(SkillPlanTiming timing)
    {
        CastPhaseTiming cast = timing.Cast;
        if (cast == null)
            return timing.ServerCastMs;

        if (timing.FlightMs > 0f)
        {
            int fromServer = timing.ServerCastMs - (int)Math.Round(timing.FlightMs);
            return Math.Max(0, fromServer);
        }

        if (cast.AnimationShotAtSeconds > 0f)
            return (int)Math.Round(cast.AnimationShotAtSeconds * 1000f);

        if (cast.ServerTimeToShoot > 0f)
            return (int)Math.Round(cast.ServerTimeToShoot * 1000f);

        return timing.ServerCastMs;
    }
}