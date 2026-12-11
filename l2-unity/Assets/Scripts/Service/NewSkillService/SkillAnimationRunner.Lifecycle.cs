using System;
using UnityEngine;

public partial class SkillAnimationRunner
{
    /// <summary>How a run ended. Only <see cref="RunEnd.Completed"/> means the whole chain played.</summary>
    private enum RunEnd
    {
        /// <summary>Every phase of the chain played.</summary>
        Completed = 0,

        /// <summary>A newer cast/attack of the same pawn took the track.</summary>
        Preempted = 1,

        /// <summary>Stun, death, Escape, <c>MagicSkillCanceled</c>, or a despawn of this pawn.</summary>
        Cancelled = 2,

        /// <summary>The chain could not run as planned (no animation manager, no cycle data): a defect.</summary>
        Broken = 3,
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
    /// The single exit of a run, on every path: Completed, Preempted, Cancelled, Broken. Releasing is
    /// idempotent by construction — <see cref="MagicSkillPresentation.EndCastChannel(in AnimChannel.Handle)"/>
    /// releases only while this hold is current, so a stale handle is a no-op (a newer run keeps its
    /// channel) and a second release of the same handle is a no-op too. An authoritative cancel
    /// (stun, death, Escape, <c>MagicSkillCanceled</c>, despawn) has already dropped the slot through
    /// <see cref="MagicSkillPresentation.CancelCastChannel(int, string)"/>, which also makes this
    /// release a no-op. The caller is told the run is over exactly once here, so no skill state waits
    /// for an exit that never comes.
    /// </summary>
    private static void FinishRun(
        RunEnd end,
        in AnimChannel.Handle handle,
        int objectId,
        int phaseIndex,
        string detail,
        Action onComplete)
    {
        bool released = MagicSkillPresentation.EndCastChannel(handle);
        if (released && end != RunEnd.Completed)
        {
            Debug.Log(
                "[SkillRun] run " + end +
                " objectId=" + objectId +
                " phaseIndex=" + phaseIndex +
                " phase=" + detail +
                " channel=released_by_owner");
        }

        if (end == RunEnd.Broken)
        {
            // An unplanned chain is a defect, never a silent skip: name what was missing.
            Debug.LogError(
                "[SkillRun] run broken objectId=" + objectId +
                " phaseIndex=" + phaseIndex +
                " phase=" + detail +
                " — the chain could not run; the run ends here and its channel hold is released.");
        }

        onComplete?.Invoke();
    }
}
