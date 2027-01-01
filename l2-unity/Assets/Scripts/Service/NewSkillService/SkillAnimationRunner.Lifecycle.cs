using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>How a skill run ended. Only <see cref="Completed"/> means the whole chain played.</summary>
public enum SkillRunEnd
{
    /// <summary>Every phase of the chain played.</summary>
    Completed = 0,

    /// <summary>
    /// A newer cast/attack of the same pawn took the track. A normal result, not an error: the newer
    /// run owns the pawn now, so this run must not touch its pawn state (speed, channel, pose).
    /// </summary>
    Preempted = 1,

    /// <summary>Stun, Escape, <c>MagicSkillCanceled</c>, or a despawn of this pawn (death is <see cref="Dead"/>).</summary>
    Cancelled = 2,

    /// <summary>The chain could not run (no animation manager, an exception in a phase): a defect, logged.</summary>
    Broken = 3,

    /// <summary>The caster died (Die packet): the chain stops, not an error.</summary>
    Dead = 4,

    /// <summary>The run outlived its plan deadline with no phase finish (run watchdog): the track is released, not an error.</summary>
    Expired = 5,

    /// <summary>Locomotion took the body before the chain finished (#2809); delivery may continue via session preempt.</summary>
    Moved = 6,
}

public partial class SkillAnimationRunner
{
    static long _lastRunId;

    /// <summary>EditMode: thread id of the last <see cref="FinishRun"/> (must be Unity's main thread).</summary>
    internal static int EditModeLastFinishRunThreadId;

    /// <summary>Process-unique id of one run, carried by every lease the run takes.</summary>
    private static long NextRunId() => System.Threading.Interlocked.Increment(ref _lastRunId);

    /// <summary>
    /// The cast channel this run plays under: the exact hold its own cast opened (<paramref name="castHold"/>), claimed
    /// only once its plan is runnable and it is the pawn's current run (<see cref="AnimChannel.Claim"/>). A run on a pawn
    /// with no local cast channel (a remote body, default hold) claims nothing and releases nothing.
    /// </summary>
    private static AnimChannel.Handle TakeCastHandle(in AnimChannel.Handle castHold, RunLease run)
    {
        return AnimChannel.Claim(castHold, run.RunId, run.PreemptedRunId);
    }

    /// <summary>
    /// THE one validation of the hold a run adopts (<see cref="RunLifecycle"/> and <see cref="RunUnplannableLifecycle"/>
    /// both adopt through it). <paramref name="castHold"/> is the hold the run's own cast opened, taken from the cast
    /// itself: the plan bound to it (<see cref="SkillExecutionPlan.CastHold"/>) or the cast's MagicSkillUse. Neither can be
    /// handed a hold by the caller, so a newer cast's hold cannot reach an older run. A hold the run cannot prove is its own
    /// cast's is never adopted:
    /// <list type="bullet">
    /// <item>another object or another channel;</item>
    /// <item>a claimed handle (RunId != 0): a cast's own hold is the presentation hold its MagicSkillUse opened, never a
    /// run's claimed handle.</item>
    /// </list>
    /// A hold of the same pawn and channel that a newer cast replaced is the run's own (stale) hold: it is adopted, and
    /// ending it is a no-op because it is no longer current, so the newer cast's hold is untouched. Returns the hold the run
    /// may adopt, or the default handle with <paramref name="rejected"/> naming the mismatch. A rejected hold is never
    /// adopted, so the run's exit never ends it: it stays its owner's.
    /// </summary>
    private static AnimChannel.Handle AdoptCastHold(
        in AnimChannel.Handle castHold, int objectId, AnimChannel.Kind channel, string run, out string rejected)
    {
        string mismatch = null;
        if (castHold.HasOwner && (castHold.ObjectId != objectId || castHold.Kind != channel))
            mismatch = "cast hold of objectId=" + castHold.ObjectId + " kind=" + castHold.Kind +
                " handed to the run of objectId=" + objectId + " channel=" + channel;
        else if (castHold.HasOwner && castHold.RunId != 0)
            mismatch = "claimed handle (runId=" + castHold.RunId + ") of objectId=" + castHold.ObjectId +
                " handed to the run of objectId=" + objectId;

        if (mismatch != null)
        {
            rejected = "[SkillRun] " + mismatch + " " + run +
                " (the run adopts only the hold its own MagicSkillUse opened); the hold is left to its owner";
            return default(AnimChannel.Handle);
        }

        rejected = null;
        return castHold;
    }

    /// <summary>
    /// The one lifecycle of a skill run: executes the phases of its <see cref="SkillExecutionPlan"/>
    /// in order and decides nothing about the skill. Every path — Completed, Preempted, Cancelled, Broken, and an
    /// exception thrown by any phase — leaves through the single <c>finally</c>, so the run's own
    /// channel hold is released exactly once and the caller is told the result exactly once.
    /// </summary>
    private static async Task RunLifecycle(
        SkillExecutionPlan plan,
        int objectId,
        IAnimationManager animationManager,
        Action<SkillRunEnd, bool> onComplete)
    {
        long runId = NextRunId();
        // Nothing is adopted until the hold passed the shared validation (AdoptCastHold): FinishRun ends only what the run
        // adopted, so a rejected (foreign) hold is never released by this run's exit.
        AnimChannel.Handle handle = default(AnimChannel.Handle);
        IReadOnlyList<SkillPlanPhase> phases = plan.Phases;
        RunLease run = null;
        SkillRunEnd end = SkillRunEnd.Broken;
        int phaseIndex = -1;
        string detail = "<not started>";
        try
        {
            // Own hold, unclaimed: a plan that is refused or cannot run releases it if it is still current (no newer cast
            // replaced it, no run claimed it) and nothing else. A hold of another pawn/channel is rejected before anything
            // is adopted (nothing to release in the finally) and the run ends Broken.
            handle = AdoptCastHold(plan.CastHold, objectId, plan.Channel, "skill=" + plan.SkillId, out string foreignHold);
            if (foreignHold != null)
                throw new InvalidOperationException(foreignHold);

            // Body-less cast (skillgrp "none"): hold the cast channel through server hit time (or the authored
            // presentation minimum when hitTime is 0) so the unified cast session and VFX are not torn down in
            // the same frame that created them. Same run lease / cancel / preempt paths as phased casts.
            if (phases.Count == 0)
            {
                // Physical skills whose combo slots are all "none" are an immediate Completed no-op (#2156).
                // Server hit-time presentation hold applies only to body-less magic casts (skillgrp "none").
                int holdMs = plan.Kind == SkillPlanKind.Magic
                    ? SkillExecutionPlanResolver.PresentationRunHoldMs(plan.Timing)
                    : 0;
                if (holdMs <= 0)
                {
                    detail = "<plan without phases>";
                    end = SkillRunEnd.Completed;
                    return;
                }

                if (animationManager != null)
                {
                    bool registered = animationManager.TryGetEntityHandle(objectId, out EntityHandle presentationPawn);
                    plan.RequireRunnableOn(objectId, registered ? presentationPawn : (EntityHandle?)null);
                    // Body-less presentation hold does not play phases: skip the track lease when this pawn is
                    // not on the manager roster (EditMode isolation) while still awaiting server hit time.
                    if (registered)
                    {
                        run = animationManager.BeginRun(objectId, runId);
                        handle = TakeCastHandle(plan.CastHold, run);
                        animationManager.SetRunPlan(run, plan);
                    }
                }

                detail = "<presentation hold " + holdMs + "ms>";
                await AwaitPresentationHoldMs(holdMs, run);
                if (run != null && !run.IsLive)
                {
                    end = ToRunEnd(run.EndedBy);
                    return;
                }

                end = SkillRunEnd.Completed;
                return;
            }

            if (animationManager == null)
            {
                detail = "<no animation manager>";
                end = SkillRunEnd.Broken;
                return;
            }

            // The run is registered once, before its first phase: a cancel or despawn that lands
            // between two phases (no phase lease live) still ends it.
            // A plan plays on the pawn generation it was resolved for, checked before the run takes the track: a
            // stale plan must not preempt a live run of the re-registered pawn (#2168 review).
            plan.RequireRunnableOn(
                objectId, animationManager.TryGetEntityHandle(objectId, out EntityHandle pawn) ? pawn : (EntityHandle?)null);
            run = animationManager.BeginRun(objectId, runId);
            handle = TakeCastHandle(plan.CastHold, run);
            // The plan's phases are the only phase speeds the animation layer reads (#2178).
            animationManager.SetRunPlan(run, plan);

            for (phaseIndex = 0; phaseIndex < phases.Count; phaseIndex++)
            {
                SkillPlanPhase phase = phases[phaseIndex];
                detail = phase.Label;
                if (!run.IsLive)
                {
                    end = ToRunEnd(run.EndedBy);
                    return;
                }
                PhaseAwaitResult phaseResult = await animationManager.AsyncPlayPlannedPhase(run, phase);
                if (phaseResult != PhaseAwaitResult.Completed)
                {
                    end = ToRunEnd(phaseResult);
                    return;
                }
            }

            // A cancel/despawn after the last phase's finish but before this exit still wins.
            if (!run.IsLive)
            {
                end = ToRunEnd(run.EndedBy);
                return;
            }

            detail = "<chain complete>";
            end = SkillRunEnd.Completed;
        }
        catch (Exception exception)
        {
            end = SkillRunEnd.Broken;
            detail = detail + " threw " + exception.GetType().Name + ": " + exception.Message;
            Debug.LogException(exception);
        }
        finally
        {
            // One fact from the track registry: this run was the last to take the pawn's track and the
            // pawn is the same generation. A newer run or a despawn/respawn makes it false.
            // An empty cycle registers no run and owns nothing: it is not responsible for the speed.
            bool ownsTrack = run != null && animationManager.IsTrackOwnedByRun(run);
            if (run != null)
                animationManager.EndRun(run);
            RestorePawnSpeed(animationManager, objectId, end, ownsTrack);
            if (ownsTrack && end == SkillRunEnd.Moved)
                EntityActionSkill.ReleaseRemoteCastPresentationOnMoved(objectId);
            if (ownsTrack && end != SkillRunEnd.Preempted && end != SkillRunEnd.Moved && animationManager != null && plan != null)
                animationManager.CompleteSkillRunPresentation(objectId, plan, end);
            FinishRun(end, handle, objectId, phaseIndex, detail, ownsTrack, onComplete);
        }
    }

    /// <summary>
    /// A cast whose plan could not be built leaves through the same single exit (<see cref="FinishRun"/>):
    /// Broken, logged with <paramref name="reason"/>, the cast channel hold released, the subscriber told once.
    /// </summary>
    private static Task RunUnplannableLifecycle(
        int objectId, string reason, MagicSkillUseDto magic, Action<SkillRunEnd, bool> onComplete)
    {
        // Same validation as a planned run. The hold comes from the cast's own MagicSkillUse (bound once by PresentLocal), so
        // it is this cast's hold; no MagicSkillUse at all means no hold was opened. No plan exists, and the only hold a cast
        // opens is the cast channel's. Only this cast's own hold, and only while it is current: a newer cast's hold, or a
        // foreign one, is never released here.
        AnimChannel.Handle castHold = magic != null ? magic.CastHold : default(AnimChannel.Handle);
        AnimChannel.Handle handle = AdoptCastHold(
            castHold, objectId, AnimChannel.Kind.Cast, "<no plan>", out string foreignHold);
        string detail = foreignHold == null
            ? "<no plan: " + reason + ">"
            : "<no plan: " + reason + "> REJECTED " + foreignHold;
        FinishRun(SkillRunEnd.Broken, handle, objectId, -1, detail, false, onComplete);
        return Task.CompletedTask;
    }

    private static SkillRunEnd ToRunEnd(PhaseAwaitResult? outsideEnd)
    {
        switch (outsideEnd)
        {
            case PhaseAwaitResult.Cancelled: return SkillRunEnd.Cancelled;
            case PhaseAwaitResult.Preempted: return SkillRunEnd.Preempted;
            case PhaseAwaitResult.Dead: return SkillRunEnd.Dead;
            case PhaseAwaitResult.Expired: return SkillRunEnd.Expired;
            case PhaseAwaitResult.Moved: return SkillRunEnd.Moved;
            default:
                throw new InvalidOperationException("[SkillRun] no outside end to map: " + (outsideEnd?.ToString() ?? "null"));
        }
    }

    /// <summary>
    /// The single exit of a run. <paramref name="handle"/> is only ever a hold the run adopted through
    /// <see cref="AdoptCastHold"/> (the default handle when none, or when the caller's was rejected), so ending it can never
    /// release another cast's or another pawn's hold. Releasing is idempotent by construction —
    /// <see cref="MagicSkillPresentation.ReleaseCastChannel(in AnimChannel.Handle)"/> releases only while
    /// this hold is current, so a stale handle (preempted, or already dropped by
    /// <see cref="MagicSkillPresentation.CancelCastChannel(int, string)"/>) is a no-op.
    /// </summary>
    private static void FinishRun(
        SkillRunEnd end,
        in AnimChannel.Handle handle,
        int objectId,
        int phaseIndex,
        string detail,
        bool ownsTrack,
        Action<SkillRunEnd, bool> onComplete)
    {
        EditModeLastFinishRunThreadId = Thread.CurrentThread.ManagedThreadId;
        bool released = MagicSkillPresentation.ReleaseCastChannel(handle);
        if (released && end != SkillRunEnd.Completed)
        {
            Debug.Log(
                "[SkillRun] run " + end +
                " objectId=" + objectId +
                " phaseIndex=" + phaseIndex +
                " phase=" + detail +
                " channel=released_by_owner");
        }

        if (end == SkillRunEnd.Broken)
        {
            // An unplanned chain is a defect, never a silent skip: name what was missing.
            Debug.LogError(
                "[SkillRun] run broken objectId=" + objectId +
                " phaseIndex=" + phaseIndex +
                " phase=" + detail +
                " — the chain could not run; the run ends here and its channel hold is released.");
        }

        // A throwing subscriber is a defect of that subscriber, logged, never a faulted run task and
        // never a skipped release (the release already happened above).
        try
        {
            onComplete?.Invoke(end, ownsTrack);
        }
        catch (Exception exception)
        {
            Debug.LogError(
                "[SkillRun] onComplete subscriber threw objectId=" + objectId + " end=" + end +
                " ownsTrack=" + ownsTrack + ": " + exception.GetType().Name + ": " + exception.Message);
            Debug.LogException(exception);
        }
    }

    /// <summary>
    /// The one restore of the pawn's animator speed after a skill run (#2176): done by the run's own exit, for every
    /// pawn, before the subscribers are told — no subscriber restores it (the attack state used to, so NPC runs never
    /// did). Only a run that still owned the pawn's track at its end restores: Preempted, or a Cancelled/late exit
    /// after a newer run took the track, leaves the newer cast's speed alone. An empty plan registers no run and owns
    /// nothing. The reset itself is <see cref="IAnimationManager.RestoreAnimatorSpeed"/>.
    /// </summary>
    private static void RestorePawnSpeed(
        IAnimationManager animations, int objectId, SkillRunEnd end, bool ownsTrack)
    {
        if (end == SkillRunEnd.Preempted || !ownsTrack)
            return;

        animations.RestoreAnimatorSpeed(objectId);
        // patkspd of the run's SpAtk/jatk phases is reset here only (#2178): the state behaviours' own resets are skipped
        // while the run is live (RunPhaseSpeedLookup.PatkSpeedOwnedByRun writes the plan speed instead).
        animations.SetPAtkSpeed(objectId, 1f);
    }

    static async Task AwaitPresentationHoldMs(int holdMs, RunLease run)
    {
        int deadlineMs = Environment.TickCount + holdMs;
        while (true)
        {
            if (run != null && !run.IsLive)
                return;
            int remaining = deadlineMs - Environment.TickCount;
            if (remaining <= 0)
                return;
            await Task.Delay(Math.Min(50, remaining));
        }
    }
}
