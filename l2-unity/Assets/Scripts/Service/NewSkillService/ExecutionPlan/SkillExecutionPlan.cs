using System;
using System.Collections.Generic;

/// <summary>What kind of skill a plan was built for. Data, not a branch: the resolver reads it once.</summary>
public enum SkillPlanKind
{
    /// <summary>skillgrp SpAtk phases played as combat states of the body (melee/bow physical skills).</summary>
    Physical = 0,

    /// <summary>skillgrp cast clips played through the race cast override slots (magic, summons, self buffs).</summary>
    Magic = 1,
}

/// <summary>How a phase is played. Chosen by the resolver; the manager only dispatches on it.</summary>
public enum SkillPlanPlayback
{
    /// <summary>Combat state of the body (<c>SpAtkNN_</c> + the body's weapon suffix).</summary>
    CombatTrigger = 0,

    /// <summary>Cast override slot (<c>CastMid/CastEnd/MagicShot/…2P</c>) with the skill's clip.</summary>
    CastOverride = 1,
}

/// <summary>One phase of a <see cref="SkillExecutionPlan"/>. Immutable.</summary>
public readonly struct SkillPlanPhase
{
    /// <summary>0-based position in the plan; also the phase id of its track lease.</summary>
    public readonly int Index;
    public readonly SkillPlanPlayback Playback;

    /// <summary>
    /// CombatTrigger: the SpAtk stem with its trailing underscore (<c>SpAtk08_</c>); the body appends
    /// its weapon suffix. CastOverride: the cast slot trigger (<c>CastEnd</c>, <c>MagicShot2P</c>…).
    /// </summary>
    public readonly string Trigger;

    /// <summary>CastOverride: the skill clip played in the slot. CombatTrigger: null.</summary>
    public readonly string OverrideClip;

    /// <summary>
    /// CastOverride: the finish event the phase awaits (<see cref="SkillAnimationDatabase.ResolveOverrideCompletionEventName"/>
    /// of the slot trigger). CombatTrigger: the state of <see cref="Combat"/> — the body's combat phase resolved
    /// once into the plan from the body profile (#2168).
    /// </summary>
    public readonly string FinishEvent;

    /// <summary>
    /// The skillgrp cycle entry this phase plays; the one name the plan timing reads its clip length and shot event
    /// from (<see cref="SkillPlanTimingResolver"/>), so timing and phases come from the same cycle.
    /// CastOverride: the clip played in the slot (<c>CastEnd_MMagic</c>) — same as <see cref="OverrideClip"/>.
    /// CombatTrigger: the SpAtk STEM of the phase (<c>SpAtk08</c>, no weapon suffix, no trailing underscore), not the
    /// final clip: the body's race/weapon state is <see cref="Combat"/>.
    /// Timing of a CombatTrigger phase therefore uses the stem's timing clip
    /// (<c>AnimationManager.ResolveTimingClip</c>), exactly as the cycle-based timing did before step 4.
    /// </summary>
    public readonly string Clip;

    /// <summary>
    /// The animator/clip speed of this phase (#2178): taken from the plan's cast timing (<see cref="SkillPlanTiming.Cast"/>)
    /// by <see cref="StateIndex"/>. 0 until the resolver has the timing.
    /// </summary>
    public readonly float Speed;

    /// <summary>
    /// Which of the plan's three speeds this phase takes (0 Mid, 1 End, 2 Shot): a cast slot by its name, a combat swing
    /// by its ordinal among the plan's combat swings (<see cref="CastPhaseSpeeds.StateIndexOf"/>). The one source of the
    /// phase index for speeds — readers never count swings themselves.
    /// </summary>
    public readonly int StateIndex;

    /// <summary>
    /// CombatTrigger: the final combat phase of this body (state, clip, status), resolved once by the plan resolver
    /// from <see cref="SkillBodyProfile"/> (race + weapon) — the play side plays exactly this and never re-resolves
    /// it from the pawn. CastOverride: null.
    /// </summary>
    public readonly CombatPhaseResolution? Combat;

    public SkillPlanPhase(
        int index, SkillPlanPlayback playback, string trigger, string overrideClip, string finishEvent, string clip,
        int stateIndex = 0, float speed = 0f, CombatPhaseResolution? combat = null)
    {
        Combat = combat;
        StateIndex = stateIndex;
        Speed = speed;
        Clip = clip;
        Index = index;
        Playback = playback;
        Trigger = trigger;
        OverrideClip = overrideClip;
        FinishEvent = finishEvent;
    }

    /// <summary>The same phase with its resolved state index and speed.</summary>
    public SkillPlanPhase WithState(int stateIndex, float speed) =>
        new SkillPlanPhase(Index, Playback, Trigger, OverrideClip, FinishEvent, Clip, stateIndex, speed, Combat);

    /// <summary>The same combat phase with the body's resolved combat state; its finish event is that state.</summary>
    public SkillPlanPhase WithCombat(CombatPhaseResolution combat) =>
        new SkillPlanPhase(Index, Playback, Trigger, OverrideClip, combat.StateName, Clip, StateIndex, Speed, combat);

    public string Label => Playback == SkillPlanPlayback.CastOverride ? Trigger + "/" + OverrideClip : Trigger;

    public override string ToString() =>
        "#" + Index + " " + Playback + " " + Label + (FinishEvent != null ? " finish=" + FinishEvent : string.Empty);
}

/// <summary>
/// The one immutable execution plan of a skill cast (#2156 skill-flow step 3). Built only by
/// <see cref="SkillExecutionPlanResolver"/> from the skill's data; <see cref="SkillAnimationRunner"/>
/// only executes it (through the track registry of step 2) and decides nothing about the skill.
/// </summary>
public sealed class SkillExecutionPlan
{
    public readonly int SkillId;
    public readonly int Level;
    public readonly SkillPlanKind Kind;

    /// <summary>Phases in play order. Empty = the skill authors no body animation ("none"): a Completed no-op.</summary>
    public readonly IReadOnlyList<SkillPlanPhase> Phases;

    /// <summary>The animation channel the run holds and releases (the cast channel opened by MagicSkillUse).</summary>
    public readonly AnimChannel.Kind Channel;

    /// <summary>Launch/end timing built from this plan's phases: the server's hit time + the lengths of the phase clips. The only input of MagicCastData.</summary>
    public readonly SkillPlanTiming Timing;

    /// <summary>
    /// The body the combat phases were resolved from (#2168): null when the plan has no combat phase. Its
    /// <see cref="SkillBodyProfile.Pawn"/> is the pawn generation the plan belongs to.
    /// </summary>
    public readonly SkillBodyProfile Body;

    /// <summary>
    /// The hold the cast this plan was built for opened (<see cref="MagicSkillUseDto.CastHold"/>), bound once by
    /// <see cref="SkillExecutor"/> right after the plan is built (<see cref="WithCastHold"/>). The run of this plan may
    /// only adopt this hold (<see cref="SkillAnimationRunner"/>): a hold of a newer cast of the same pawn is a different
    /// generation and is refused. <see cref="Bound"/> is false for a plan that was never bound (never run in production).
    /// </summary>
    public readonly AnimChannel.Handle CastHold;

    /// <summary>True once <see cref="WithCastHold"/> bound this plan to its cast's hold.</summary>
    public readonly bool Bound;

    /// <summary>This plan, bound to the hold its cast opened. Binding twice is a caller bug.</summary>
    public SkillExecutionPlan WithCastHold(in AnimChannel.Handle castHold)
    {
        if (Bound)
            throw new InvalidOperationException(
                "[SkillPlan] skill=" + SkillId + " plan is already bound to its cast hold (one bind per plan)");
        return new SkillExecutionPlan(SkillId, Level, Kind, ToArray(Phases), Channel, Timing, Body, castHold, true);
    }

    static SkillPlanPhase[] ToArray(IReadOnlyList<SkillPlanPhase> phases)
    {
        var copy = new SkillPlanPhase[phases.Count];
        for (int i = 0; i < copy.Length; i++)
            copy[i] = phases[i];
        return copy;
    }

    internal SkillExecutionPlan(
        int skillId, int level, SkillPlanKind kind, SkillPlanPhase[] phases, AnimChannel.Kind channel,
        SkillPlanTiming timing, SkillBodyProfile body = null, AnimChannel.Handle castHold = default, bool bound = false)
    {
        CastHold = castHold;
        Bound = bound;
        Body = body;
        Timing = timing;
        SkillId = skillId;
        Level = level;
        Kind = kind;
        Phases = Array.AsReadOnly(phases);
        Channel = channel;
        // A plan whose run could never outlive its first frame is refused here, at the one place plans are built.
        RequireRunDeadline(skillId, level, phases.Length, timing.ServerCastTimeMs, timing.ServerCastMs, WallSeconds());
    }

    /// <summary>The speed of every cast state of this plan (the table the run hands to the animation layer).</summary>
    public CastPhaseSpeeds PhaseSpeeds => Timing.Cast.Speeds;

    /// <summary>
    /// How long a run of this plan may last (#2226 5b S4, run watchdog): the later of the server's whole cast
    /// (<see cref="SkillPlanTiming.ServerCastTimeMs"/>, MagicSkillUse.CastTime = Mobius skillTime, Creature.java:1809-1815)
    /// and the plan's own phase walls (<see cref="CastPhaseTiming.WallSecondsOf"/> of every phase). No grace constant.
    /// </summary>
    public float RunDeadlineSeconds
    {
        get
        {
            return RequireRunDeadline(SkillId, Level, Phases.Count, Timing.ServerCastTimeMs, Timing.ServerCastMs, WallSeconds());
        }
    }

    float WallSeconds()
    {
        float walls = 0f;
        foreach (SkillPlanPhase phase in Phases)
            walls += Timing.Cast.WallSecondsOf(phase.StateIndex);
        return walls;
    }

    /// <summary>
    /// The one rule of the run deadline: the later of the server cast and the phase walls. A plan with phases must end up with a
    /// positive deadline — 0 would expire its run on the first frame — so it is refused naming the skill and level; a plan
    /// without phases still bounds the presentation run for at least <see cref="SkillExecutionPlanResolver.PresentationRunHoldMs"/>.
    /// </summary>
    public static float RequireRunDeadline(int skillId, int level, int phaseCount, int serverCastTimeMs, int serverCastMs, float wallsSeconds)
    {
        float presentationSeconds = phaseCount == 0 && serverCastMs > 0 ? serverCastMs / 1000f : 0f;
        float deadline = Math.Max(Math.Max(serverCastTimeMs / 1000f, wallsSeconds), presentationSeconds);
        if (phaseCount > 0 && !(deadline > 0f))
            throw new InvalidOperationException(
                "[SkillPlan] skill=" + skillId + " level=" + level + " has " + phaseCount + " phase(s) but a run deadline of "
                + deadline + "s (MagicSkillUse.CastTime=" + serverCastTimeMs + "ms, phase walls=" + wallsSeconds + "s): the run would expire on its first frame");
        return deadline;
    }

    /// <summary>
    /// True when <see cref="SkillCastPipeline"/> must resolve a registered animation body for this plan
    /// (<see cref="Body"/> or a combat phase). Empty body-less presentation plans return false.
    /// </summary>
    public bool RequiresRegisteredAnimationBody()
    {
        if (Body != null)
            return true;
        for (int i = 0; i < Phases.Count; i++)
        {
            if (Phases[i].Playback == SkillPlanPlayback.CombatTrigger)
                return true;
        }

        return false;
    }

    /// <summary>
    /// The one rule that binds a plan to its pawn generation (#2168 review): the combat states of a plan were
    /// resolved from one registered pawn, so it plays on that generation only. Another generation (the pawn was
    /// re-registered) or no registered pawn is refused with the skill, objectId and both generations — the stale
    /// phase is never played. A plan without combat phases carries no pawn data and is not bound.
    /// </summary>
    public void RequireRunnableOn(int objectId, EntityHandle? current)
    {
        if (Body == null)
            return;

        if (!current.HasValue)
        {
            throw new InvalidOperationException(
                "[SkillRun] stale plan refused: skill=" + SkillId + " objectId=" + objectId +
                " planPawn=" + Body.Pawn.ObjectId + " planGeneration=" + Body.Pawn.Generation +
                " currentPawn=<pawn not registered> currentGeneration=<pawn not registered>");
        }

        if (!Body.Pawn.Equals(current.Value))
        {
            throw new InvalidOperationException(
                "[SkillRun] stale plan refused: skill=" + SkillId + " objectId=" + objectId +
                " planPawn=" + Body.Pawn.ObjectId + " planGeneration=" + Body.Pawn.Generation +
                " currentPawn=" + current.Value.ObjectId + " currentGeneration=" + current.Value.Generation +
                " (the plan's combat states were resolved for another pawn generation)");
        }
    }

    public override string ToString() =>
        "skill=" + SkillId + " lv=" + Level + " kind=" + Kind +
        " channel=" + Channel + " phases=[" + string.Join(", ", Phases) + "]";
}
