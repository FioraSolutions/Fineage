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

    public bool TryGetEntityHandle(int objectId, out EntityHandle handle) =>
        _tracks.TryGetHandle(objectId, out handle);

    /// <summary>
    /// Ends the phase this pawn generation holds as Cancelled. A stale handle (despawned pawn, or
    /// an older generation of a respawned one) or an empty track is a no-op.
    /// </summary>
    public bool CancelAnimationTrack(EntityHandle entity, string reason)
    {
        if (!_tracks.TryGetLive(entity, out TrackLease lease))
            return false;

        MagicGaitTrace.EventId(entity.ObjectId, "CancelPendingPhase", "reason=" + reason + " " + lease);
        return _tracks.Cancel(lease);
    }
}
