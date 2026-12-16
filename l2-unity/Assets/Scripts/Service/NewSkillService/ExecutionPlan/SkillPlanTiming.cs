using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The launch/end timing of one cast (skill-flow step 4). Part of the <see cref="SkillExecutionPlan"/>; the only
/// input of <see cref="MagicCastData"/> (through <see cref="Entity.ApplyCastTiming"/>).
/// <para>
/// <see cref="ServerCastMs"/> is the one hit-time source: the MagicSkillUse skillTime the server computed —
/// Mobius Creature.java:1809 (hitTime + coolTime), :1811-1822 (calcAtkSpd scaling unless static, x0.7 for magic with
/// SPS/BSPS), :1827-1832 (clamp 550 magic / 500 physical), sent at :1943. The client never re-derives the speed scale
/// from skillgrp: it does not hold the server's stats, and a second formula would drift from the server.
/// </para>
/// </summary>
public sealed class SkillPlanTiming
{
    /// <summary>MagicSkillUse hit time (ms) as sent by the server. 0 = an instant skill.</summary>
    public readonly int ServerCastMs;

    /// <summary>
    /// MagicSkillUse.CastTime (ms): the server's whole cast (Mobius skillTime = hit + cool, Creature.java:1809-1815), the
    /// same value the cast lease runs on. 0 = the server sent no cast time. Bounds the run (<see cref="SkillExecutionPlan.RunDeadlineSeconds"/>).
    /// </summary>
    public readonly int ServerCastTimeMs;

    /// <summary>Projectile flight (ms) from the skill visual catalog; 0 when the cast target is the caster.</summary>
    public readonly float FlightMs;

    /// <summary>Clip lengths (s) of the skill's ordered cast cycle on the caster's body, in play order.</summary>
    public readonly IReadOnlyList<float> ClipDurations;

    /// <summary>Time (s) of the AttackShot event in the release clip; 0 = release at the end of the last clip.</summary>
    public readonly float ShotEventSeconds;

    public readonly int CastStyle;
    public readonly bool MixCombo;
    public readonly int TargetObjectId;

    /// <summary>
    /// The client timing derived from this server timing, computed once with the plan: the speed of every cast phase,
    /// the phase walls and the AttackShot moment (<see cref="CastPhaseTimingMath"/>).
    /// </summary>
    public readonly CastPhaseTiming Cast;

    public SkillPlanTiming(
        int serverCastMs, float flightMs, float[] clipDurations, float shotEventSeconds,
        int castStyle, bool mixCombo, int targetObjectId, int serverCastTimeMs)
        : this(serverCastMs, flightMs, Plain(clipDurations), shotEventSeconds, castStyle, mixCombo,
               targetObjectId, serverCastTimeMs)
    {
    }

    static SkillPlanPhaseLength[] Plain(float[] clipDurations)
    {
        var lengths = new SkillPlanPhaseLength[clipDurations.Length];
        for (int i = 0; i < lengths.Length; i++)
            lengths[i] = SkillPlanPhaseLength.Clip(clipDurations[i]);
        return lengths;
    }

    /// <summary>
    /// Plan timing from explicit phase lengths: a clip length (always > 0) or a LineageWarrior.int slot that is not
    /// set (<see cref="SkillPlanPhaseLength.RetailEmptySlot"/>, retail length 0). No flag decides whether 0 is allowed.
    /// </summary>
    public SkillPlanTiming(
        int serverCastMs, float flightMs, SkillPlanPhaseLength[] phaseLengths, float shotEventSeconds,
        int castStyle, bool mixCombo, int targetObjectId, int serverCastTimeMs)
    {
        if (serverCastTimeMs < 0)
            throw new ArgumentOutOfRangeException(nameof(serverCastTimeMs), serverCastTimeMs,
                "MagicSkillUse.CastTime must be >= 0 (server skillTime, Creature.java:1809-1815)");
        if (serverCastMs < 0)
            throw new ArgumentOutOfRangeException(nameof(serverCastMs), serverCastMs,
                "MagicSkillUse.hitTime must be >= 0 (server skillTime, Creature.java:1809-1832)");
        if (float.IsNaN(flightMs) || float.IsInfinity(flightMs) || flightMs < 0f)
            throw new ArgumentOutOfRangeException(nameof(flightMs), flightMs,
                "flight time must be a finite value >= 0 (skill visual catalog FlyingTime)");
        if (float.IsNaN(shotEventSeconds) || float.IsInfinity(shotEventSeconds) || shotEventSeconds < 0f)
            throw new ArgumentOutOfRangeException(nameof(shotEventSeconds), shotEventSeconds,
                "shot event time must be a finite value >= 0 (clip AttackShot / OnAnimationShoot)");
        if (phaseLengths == null)
            throw new ArgumentNullException(nameof(phaseLengths));
        float[] clipDurations = new float[phaseLengths.Length];
        for (int i = 0; i < phaseLengths.Length; i++)
        {
            // A retail-empty LineageWarrior.int slot plays nothing and has length 0 (engine.dll 0x104ed3fa -> 0x104ed47b).
            if (phaseLengths[i].IsRetailEmptySlot)
            {
                clipDurations[i] = 0f;
                continue;
            }
            float d = phaseLengths[i].Seconds;
            clipDurations[i] = d;
            if (float.IsNaN(d) || float.IsInfinity(d) || d <= 0f)
                throw new ArgumentOutOfRangeException(nameof(clipDurations), d,
                    "clip " + i + " length must be a finite value > 0 (a phase without a clip cannot be timed)");
        }

        ServerCastMs = serverCastMs;
        ServerCastTimeMs = serverCastTimeMs;
        FlightMs = flightMs;
        ClipDurations = Array.AsReadOnly((float[])clipDurations.Clone());
        ShotEventSeconds = shotEventSeconds;
        CastStyle = castStyle;
        MixCombo = mixCombo;
        TargetObjectId = targetObjectId;
        Cast = CastPhaseTimingMath.Compute(serverCastMs, flightMs, ClipDurations, shotEventSeconds, castStyle, mixCombo);
    }

    public override string ToString() =>
        "serverMs=" + ServerCastMs + " flightMs=" + FlightMs.ToString("F0") +
        " clips=[" + string.Join(",", ClipDurations) + "] shotEvt=" + ShotEventSeconds.ToString("F3") +
        " style=" + CastStyle + " mix=" + MixCombo + " target=" + TargetObjectId;
}

/// <summary>
/// The one builder of <see cref="SkillPlanTiming"/>. Replaces the four copies that used to set up the cast timing
/// (READY_TO_ACT, APPLY_SELF, EntityActionSkill magic/self/physical). Missing inputs throw with the skill id and the
/// data path; the executor turns that into a Broken run.
/// </summary>
public static class SkillPlanTimingResolver
{
    /// <summary>
    /// The timing of <paramref name="phases"/> (the plan's own phases: one cycle for phases and timing).
    /// </summary>
    public static SkillPlanTiming Build(
        MagicSkillUseDto magic, Entity caster, IAnimationManager animations, IReadOnlyList<SkillPlanPhase> phases)
    {
        if (magic == null)
            throw new ArgumentNullException(nameof(magic), "no MagicSkillUse for the cast timing");
        if (phases == null)
            throw new ArgumentNullException(nameof(phases), "cast timing skill=" + magic.SkillId + ": no plan phases");
        if (caster == null || caster.Identity == null)
            throw new InvalidOperationException(
                "cast timing skill=" + magic.SkillId + " lv=" + magic.SkillLvl + ": caster has no identity");

        Skillgrp grp = magic.SkillGrp;
        if (grp == null)
            throw new InvalidOperationException(
                "cast timing skill=" + magic.SkillId + " lv=" + magic.SkillLvl +
                ": no skillgrp row (Data/skillgrp: skill_id/skill_level)");

        int objectId = caster.Identity.Id;
        // The skill a missing-clip report names during timing comes from this cast's MagicSkillUse, not from the pawn's
        // MagicCastData, which is only written later by ApplyCastTiming (#2178: Enter was a second SkillId writer for this).
        SkillAnimationResolver.SetActiveSkill(magic.SkillId);
        string[] clips = new string[phases.Count];
        for (int i = 0; i < clips.Length; i++)
            clips[i] = phases[i].Clip;

        float[] durations = Array.Empty<float>();
        float shotEvent = 0f;
        if (clips.Length > 0)
        {
            if (animations == null)
                throw new InvalidOperationException(
                    "cast timing skill=" + magic.SkillId + " lv=" + magic.SkillLvl + " objectId=" + objectId +
                    ": no IAnimationManager to read the clip lengths of [" + string.Join(",", clips) + "]");
            durations = animations.GetOverrideClipsDurations(objectId, clips);
            if (durations == null || durations.Length != clips.Length)
                throw new InvalidOperationException(
                    "cast timing skill=" + magic.SkillId + " objectId=" + objectId +
                    ": IAnimationManager.GetOverrideClipsDurations returned " +
                    (durations == null ? "null" : durations.Length + " lengths") + " for [" + string.Join(",", clips) + "]");
            for (int i = 0; i < durations.Length; i++)
            {
                if (!(durations[i] > 0f) && !IsRetailEmptyPhase(animations, objectId, phases[i]))
                    throw new InvalidOperationException(
                        "cast timing skill=" + magic.SkillId + " lv=" + magic.SkillLvl + " objectId=" + objectId +
                        ": no clip for phase " + i + " '" + clips[i] +
                        "' on this body (AnimationManager.ResolveTimingClip: override slot / SpAtk state clip)");
            }

            shotEvent = SetupDurationHelper.ResolveShotEventTime(animations, objectId, clips);
        }

        // Flight: the usk flying time is for a bolt between two pawns. The only target decision is "self or not".
        bool selfCast = magic.TargetId == objectId;
        float flightMs = SetupDurationHelper.ResolveMagicFlightTimeMs(magic.SkillId, magic.SkillLvl, selfCast);

        var lengths = new SkillPlanPhaseLength[durations.Length];
        for (int i = 0; i < durations.Length; i++)
            lengths[i] = !(durations[i] > 0f) && IsRetailEmptyPhase(animations, objectId, phases[i])
                ? SkillPlanPhaseLength.RetailEmptySlot
                : SkillPlanPhaseLength.Clip(durations[i]);
        return new SkillPlanTiming(
            magic.HitTime, flightMs, lengths, shotEvent, grp.CastStyle, IsMixCombo(grp), magic.TargetId, magic.CastTime);
    }

    /// <summary>
    /// A phase that plays nothing because its LineageWarrior.int slot is not set (RetailEmptySlot): a combat swing
    /// carries it on the phase; a magic cast slot (CastOverride) names the SpAtk stem, resolved on the caster's body.
    /// </summary>
    public static bool IsRetailEmptyPhase(IAnimationManager animations, int objectId, SkillPlanPhase phase)
    {
        if (phase.Combat.HasValue)
            return phase.Combat.Value.Status == CombatPhaseStatus.RetailEmptySlot;
        if (phase.Playback != SkillPlanPlayback.CastOverride || string.IsNullOrEmpty(phase.Clip) ||
            phase.Clip.IndexOf("SpAtk", StringComparison.OrdinalIgnoreCase) != 0)
            return false;
        SkillBodyProfile body = animations.BodyProfileOf(objectId);
        string stem = phase.Clip.TrimEnd('_');
        CombatPhaseResolution resolved = body.ResolveSwing(0, phase.Index, stem + "_");
        return resolved.Status == CombatPhaseStatus.RetailEmptySlot;
    }

    static bool IsMixCombo(Skillgrp grp) =>
        !string.IsNullOrEmpty(grp.Animation) &&
        grp.Animation.IndexOf("Mix", StringComparison.OrdinalIgnoreCase) >= 0;
}

/// <summary>
/// Length of one plan phase: the clip length, or a LineageWarrior.int SpAtk slot that is not set. Retail plays nothing
/// for an unset slot and gives the phase length 0 (engine.dll timing 0x104ed3f0: FindSeq 0x104ed3fa, null ->
/// 0x104ed47b stores length 0).
/// </summary>
public readonly struct SkillPlanPhaseLength
{
    public readonly float Seconds;
    public readonly bool IsRetailEmptySlot;

    SkillPlanPhaseLength(float seconds, bool retailEmptySlot)
    {
        Seconds = seconds;
        IsRetailEmptySlot = retailEmptySlot;
    }

    public static SkillPlanPhaseLength Clip(float seconds) => new SkillPlanPhaseLength(seconds, false);

    public static SkillPlanPhaseLength RetailEmptySlot => new SkillPlanPhaseLength(0f, true);
}
