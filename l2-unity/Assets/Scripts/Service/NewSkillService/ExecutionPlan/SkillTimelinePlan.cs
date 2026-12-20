using System;

/// <summary>When the client may release a bolt or mark animation contact, derived from plan timing only.</summary>
public readonly struct SkillReleasePlan
{
    /// <summary>Server hit time (ms) from <see cref="MagicSkillUseDto.HitTime"/> carried by the plan timing.</summary>
    public readonly int ServerHitMs;

    /// <summary>
    /// Animation / notify release wall (ms): the AttackShot moment or server hit−flight, whichever the plan timing computed.
    /// </summary>
    public readonly int ReleaseNotifyMs;

    /// <summary>Projectile flight (ms) from the skill visual catalog through the plan timing; 0 when the captured target is self.</summary>
    public readonly float FlightMs;

    public SkillReleasePlan(int serverHitMs, int releaseNotifyMs, float flightMs)
    {
        if (serverHitMs < 0)
            throw new ArgumentOutOfRangeException(nameof(serverHitMs));
        if (releaseNotifyMs < 0)
            throw new ArgumentOutOfRangeException(nameof(releaseNotifyMs));
        if (float.IsNaN(flightMs) || float.IsInfinity(flightMs) || flightMs < 0f)
            throw new ArgumentOutOfRangeException(nameof(flightMs));
        ServerHitMs = serverHitMs;
        ReleaseNotifyMs = releaseNotifyMs;
        FlightMs = flightMs;
    }

    public int ImpactGateMs => Math.Max(ServerHitMs, ReleaseNotifyMs + (int)Math.Round(FlightMs));
}

/// <summary>Data-driven delivery shape of a cast; no caster-type or weapon-kind branches.</summary>
public enum SkillDeliveryShape
{
    /// <summary>Server hit time is zero and the plan has no combat contact phase.</summary>
    Instant = 0,

    /// <summary>Authoritative rows land at the server hit wall (typical cast-slot skills).</summary>
    ServerImpact = 1,

    /// <summary>At least one combat-trigger phase books a swing contact before rows are shown.</summary>
    AnimationContact = 2,

    /// <summary>Plan timing carries a positive flight time between release and impact.</summary>
    Projectile = 3,
}

public readonly struct SkillDeliveryPlan
{
    public readonly SkillDeliveryShape Shape;
    public readonly bool RequiresAuthoritativeRows;
    public readonly bool UsesAnimationContact;

    /// <summary>True when plan timing carries flight after release (bolt skills, including Mix swings with catalog flight).</summary>
    public readonly bool UsesProjectile;

    public SkillDeliveryPlan(
        SkillDeliveryShape shape, bool requiresAuthoritativeRows, bool usesAnimationContact, bool usesProjectile)
    {
        Shape = shape;
        RequiresAuthoritativeRows = requiresAuthoritativeRows;
        UsesAnimationContact = usesAnimationContact;
        UsesProjectile = usesProjectile;
    }
}

/// <summary>How long the client waits for paired release/row signals before faulting a cast.</summary>
public readonly struct SkillTimeoutPolicy
{
    public readonly int RowsAfterImpactMs;

    public SkillTimeoutPolicy(int rowsAfterImpactMs)
    {
        if (rowsAfterImpactMs < 0)
            throw new ArgumentOutOfRangeException(nameof(rowsAfterImpactMs));
        RowsAfterImpactMs = rowsAfterImpactMs;
    }

    public static SkillTimeoutPolicy FromCast(in SkillCastSnapshot snapshot)
    {
        int castMs = snapshot.ServerCastTimeMs;
        int grace = castMs > 0 ? castMs + 2000 : 5000;
        return new SkillTimeoutPolicy(grace);
    }
}

/// <summary>
/// Unified, immutable timeline contract for every cast: release, delivery and timeout, built from skillgrp-driven
/// <see cref="SkillExecutionPlan"/> timing.
/// </summary>
public sealed class SkillTimelinePlan
{
    public readonly int SkillId;
    public readonly int Level;
    public readonly SkillReleasePlan Release;
    public readonly SkillDeliveryPlan Delivery;
    public readonly SkillTimeoutPolicy Timeout;
    public readonly SkillExecutionPlan ExecutionPlan;
    public readonly SkillPlanTiming Timing;

    public SkillTimelinePlan(
        int skillId,
        int level,
        SkillReleasePlan release,
        SkillDeliveryPlan delivery,
        SkillTimeoutPolicy timeout,
        SkillExecutionPlan executionPlan)
    {
        if (executionPlan == null)
            throw new ArgumentNullException(nameof(executionPlan));
        if (executionPlan.SkillId != skillId || executionPlan.Level != level)
        {
            throw new ArgumentException(
                "[SkillTimelinePlan] execution plan skill=" + executionPlan.SkillId + " level=" + executionPlan.Level +
                " does not match timeline skill=" + skillId + " level=" + level);
        }

        SkillId = skillId;
        Level = level;
        Release = release;
        Delivery = delivery;
        Timeout = timeout;
        ExecutionPlan = executionPlan;
        Timing = executionPlan.Timing;
    }

    public bool IsBroken => ExecutionPlan == null || Timing == null;
}