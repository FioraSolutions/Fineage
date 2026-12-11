using System;
using System.Threading.Tasks;
using UnityEngine;
using System.Collections.Generic;

public partial class AnimationManager
{
    public void OnAnimationFinished(string name, int objectId)
    {
        TryCompleteAwaitFromPhaseFinish(objectId, name, "clip_complete");
    }

    public void NotifyMagicPhaseFinished(int objectId, string phaseName)
    {
        MagicGaitTrace.EventId(objectId, "NotifyMagicPhaseFinished", "phase=" + phaseName);
        TryCompleteAwaitFromPhaseFinish(objectId, phaseName, "smb_phase");
    }

    /// <summary>
    /// Ends the phase this pawn is awaiting as <see cref="PhaseAwaitResult.Cancelled"/>: the cast is
    /// over for another reason (stun, death, Escape, <c>MagicSkillCanceled</c>), so the runner leaves
    /// its chain instead of waiting for a clip finish that will never arrive. Per pawn, addressed by
    /// the run's owner objectId — a cancel for one entity never touches another's await.
    /// </summary>
    public void CancelPendingPhase(int objectId, string reason)
    {
        if (!_tcsMap.TryGetValue(objectId, out TaskCompletionSource<PhaseAwaitResult> tcs))
            return;

        _tcsMap.Remove(objectId);
        _expectedFinishNameByObjectId.Remove(objectId);
        MagicGaitTrace.EventId(objectId, "CancelPendingPhase", "reason=" + reason);
        tcs.TrySetResult(PhaseAwaitResult.Cancelled);
    }
}
