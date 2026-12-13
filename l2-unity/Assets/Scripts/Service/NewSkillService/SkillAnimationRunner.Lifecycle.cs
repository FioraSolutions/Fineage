using System;
using System.Collections.Generic;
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

    /// <summary>Stun, death, Escape, <c>MagicSkillCanceled</c>, or a despawn of this pawn.</summary>
    Cancelled = 2,

    /// <summary>The chain could not run (no animation manager, an exception in a phase): a defect, logged.</summary>
    Broken = 3,
}

public partial class SkillAnimationRunner
{
    static long _lastRunId;

    /// <summary>Process-unique id of one run, carried by every lease the run takes.</summary>
    private static long NextRunId() => System.Threading.Interlocked.Increment(ref _lastRunId);

    /// <summary>
    /// The cast channel this run plays under. <see cref="MagicSkillPresentation.PresentLocal"/> opens
    /// it on <c>MagicSkillUse</c>, so the run captures the hold that is already there and releases
    /// exactly that one — only once its plan is runnable and it is the pawn's current run
    /// (<see cref="AnimChannel.Capture"/> takes an unclaimed hold, or the one of the run it preempted). A run on a pawn
    /// with no local cast channel (a remote body) captures nothing and releases nothing.
    /// </summary>
    private static AnimChannel.Handle TakeCastHandle(AnimChannel.Kind channel, int objectId, RunLease run)
    {
        return AnimChannel.Capture(channel, objectId, run.RunId, run.PreemptedRunId);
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
        // Until the run is current it owns only the presentation hold its cast opened: a plan that is refused or
        // cannot run releases that and cannot touch the hold of a live run.
        AnimChannel.Handle handle = AnimChannel.Capture(plan.Channel, objectId, runId);
        IReadOnlyList<SkillPlanPhase> phases = plan.Phases;
        RunLease run = null;
        SkillRunEnd end = SkillRunEnd.Broken;
        int phaseIndex = -1;
        string detail = "<not started>";
        try
        {
            // Contract: a plan with no phase (the skill authors only "none") is a Completed no-op that
            // needs no animation manager. A plan with phases and no animation manager cannot run:
            // Broken, explicitly here. Missing skill data never reaches this method (no plan:
            // RunUnplannableLifecycle).
            if (phases.Count == 0)
            {
                detail = "<plan without phases>";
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
            handle = TakeCastHandle(plan.Channel, objectId, run);
            // The plan's phases are the only phase speeds the animation layer reads (#2178).
            animationManager.SetRunPlan(run, plan);

            float chainStartTime = Time.time;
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
                if (Trace)
                {
                    Debug.Log(
                        "[SUMMON_ANIM] phase objectId=" + objectId +
                        " phase=" + phase.Label +
                        " result=" + phaseResult +
                        " t=" + (Time.time - chainStartTime).ToString("F3"));
                }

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
            FinishRun(end, handle, objectId, phaseIndex, detail, ownsTrack, onComplete);
        }
    }

    /// <summary>
    /// A cast whose plan could not be built leaves through the same single exit (<see cref="FinishRun"/>):
    /// Broken, logged with <paramref name="reason"/>, the cast channel hold released, the subscriber told once.
    /// </summary>
    private static Task RunUnplannableLifecycle(int objectId, string reason, Action<SkillRunEnd, bool> onComplete)
    {
        AnimChannel.Handle handle = AnimChannel.Presentation(SkillExecutionPlanResolver.CastChannel, objectId);
        FinishRun(SkillRunEnd.Broken, handle, objectId, -1, "<no plan: " + reason + ">", false, onComplete);
        return Task.CompletedTask;
    }

    private static SkillRunEnd ToRunEnd(PhaseAwaitResult? outsideEnd)
    {
        switch (outsideEnd)
        {
            case PhaseAwaitResult.Cancelled: return SkillRunEnd.Cancelled;
            case PhaseAwaitResult.Preempted: return SkillRunEnd.Preempted;
            default:
                throw new InvalidOperationException("[SkillRun] no outside end to map: " + (outsideEnd?.ToString() ?? "null"));
        }
    }

    /// <summary>
    /// The single exit of a run. Releasing is idempotent by construction —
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

        if (Trace && end != SkillRunEnd.Preempted)
            Trace = false;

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
    /// nothing. The reset itself is <see cref="IAnimationManager.ResetPlayerAnimatorSpeed"/>.
    /// </summary>
    private static void RestorePawnSpeed(
        IAnimationManager animations, int objectId, SkillRunEnd end, bool ownsTrack)
    {
        if (end == SkillRunEnd.Preempted || !ownsTrack)
            return;

        animations.ResetPlayerAnimatorSpeed(objectId);
    }
}
