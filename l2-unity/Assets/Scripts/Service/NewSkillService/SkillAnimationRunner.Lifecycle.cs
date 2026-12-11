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
    /// <summary>One phase of a run: what to log and how to play + await it.</summary>
    private readonly struct RunPhase
    {
        public readonly string Label;
        public readonly Func<IAnimationManager, int, Task<PhaseAwaitResult>> Play;

        public RunPhase(string label, Func<IAnimationManager, int, Task<PhaseAwaitResult>> play)
        {
            Label = label;
            Play = play;
        }
    }

    /// <summary>
    /// The cast channel this run plays under. <see cref="MagicSkillPresentation.PresentLocal"/> opens
    /// it on <c>MagicSkillUse</c>, so the run captures the hold that is already there and releases
    /// exactly that one. A run on a pawn with no local cast channel (a remote body) captures nothing
    /// and releases nothing.
    /// </summary>
    private static AnimChannel.Handle TakeCastHandle(int objectId)
    {
        return AnimChannel.Capture(AnimChannel.Kind.Cast, objectId);
    }

    /// <summary>
    /// The one lifecycle of a skill run (<see cref="StartRun"/> and <see cref="StartRunOverride"/>
    /// only build the phase list). Every path — Completed, Preempted, Cancelled, Broken, and an
    /// exception thrown by any phase — leaves through the single <c>finally</c>, so the run's own
    /// channel hold is released exactly once and the caller is told the result exactly once.
    /// </summary>
    private static async Task RunLifecycle(
        List<RunPhase> phases,
        int objectId,
        IAnimationManager animationManager,
        Action<SkillRunEnd> onComplete)
    {
        AnimChannel.Handle handle = TakeCastHandle(objectId);
        SkillRunEnd end = SkillRunEnd.Broken;
        int phaseIndex = -1;
        string detail = "<not started>";
        try
        {
            if (phases == null)
            {
                // No cycle data: the skill has nothing to play (pre-existing contract), not a defect.
                detail = "<no cycle>";
                end = SkillRunEnd.Completed;
                return;
            }

            if (animationManager == null)
            {
                detail = "<no animation manager>";
                end = SkillRunEnd.Broken;
                return;
            }

            float chainStartTime = Time.time;
            for (phaseIndex = 0; phaseIndex < phases.Count; phaseIndex++)
            {
                RunPhase phase = phases[phaseIndex];
                detail = phase.Label;
                PhaseAwaitResult phaseResult = await phase.Play(animationManager, objectId);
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
                    end = phaseResult == PhaseAwaitResult.Cancelled ? SkillRunEnd.Cancelled : SkillRunEnd.Preempted;
                    return;
                }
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
            FinishRun(end, handle, objectId, phaseIndex, detail, onComplete);
        }
    }

    /// <summary>
    /// The single exit of a run. Releasing is idempotent by construction —
    /// <see cref="MagicSkillPresentation.EndCastChannel(in AnimChannel.Handle)"/> releases only while
    /// this hold is current, so a stale handle (preempted, or already dropped by
    /// <see cref="MagicSkillPresentation.CancelCastChannel(int, string)"/>) is a no-op.
    /// </summary>
    private static void FinishRun(
        SkillRunEnd end,
        in AnimChannel.Handle handle,
        int objectId,
        int phaseIndex,
        string detail,
        Action<SkillRunEnd> onComplete)
    {
        bool released = MagicSkillPresentation.EndCastChannel(handle);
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

        onComplete?.Invoke(end);
    }

    /// <summary>
    /// The pawn-state reaction to a run's end, shared by every subscriber: the animator speed is
    /// restored only when this run still owned the pawn at its end. A preempted run must not reset
    /// it — the newer run that took the track has already set the speed for its own cast.
    /// </summary>
    public static void RestorePawnSpeedAfterRun(IAnimationManager animations, int objectId, SkillRunEnd end)
    {
        if (end == SkillRunEnd.Preempted)
            return;

        if (animations == null)
        {
            Debug.LogError("[SkillRun] no animation manager to restore the speed of objectId=" + objectId + " end=" + end);
            return;
        }

        animations.ResetPlayerAnimatorSpeed(objectId);
    }
}
