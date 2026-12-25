using System;
using System.Threading.Tasks;
using UnityEngine;
using System.Collections.Generic;

public partial class AnimationManager
{
    /// <summary>
    /// clip_complete from the model of pawn generation <paramref name="entity"/> (bound at
    /// subscription): a model of an older generation can never finish the new pawn's phase.
    /// </summary>
    private void OnModelAnimationFinished(EntityHandle entity, string name)
    {
        if (_tracks.TryGetLive(entity, out TrackPhase lease))
            TryCompleteAwaitFromPhaseFinish(lease, name, "clip_complete");
    }

#if UNITY_INCLUDE_TESTS
    internal static System.Action<int, string> EditModeMagicPhaseFinished;
#endif

    public void NotifyMagicPhaseFinished(PhaseToken token, string phaseName)
    {
#if UNITY_INCLUDE_TESTS
        EditModeMagicPhaseFinished?.Invoke(token.Entity.ObjectId, phaseName);
#endif
        MagicGaitTrace.EventId(token.Entity.ObjectId, "NotifyMagicPhaseFinished", "phase=" + phaseName + " " + token);
        // Only the exact playback's lease: a duplicate finish of an earlier phase is a no-op.
        if (_tracks.TryGetLive(token, out TrackPhase lease))
            TryCompleteAwaitFromPhaseFinish(lease, phaseName, "smb_phase");
    }

    public PhaseToken CapturePlaybackToken(int objectId)
    {
        return _tracks.TryGetHandle(objectId, out EntityHandle entity) &&
               _tracks.TryGetLive(entity, out TrackPhase lease)
            ? lease.Token
            : default;
    }

    public PhaseToken RecordStateEnter(int objectId, string stateName)
    {
        return _tracks.TryGetHandle(objectId, out EntityHandle entity) ? _tracks.RecordStateEnter(entity, stateName) : default;
    }

    public bool TryGetEntityHandle(int objectId, out EntityHandle handle) =>
        _tracks.TryGetHandle(objectId, out handle);

    /// <summary>
    /// Ends the phase this pawn generation holds as Cancelled. A stale handle (despawned pawn, or
    /// an older generation of a respawned one) or an empty track is a no-op.
    /// </summary>
    public bool CancelAnimationTrack(EntityHandle entity, PhaseAwaitResult cause, string reason)
    {
        MagicGaitTrace.EventId(entity.ObjectId, "CancelAnimationTrack", "cause=" + cause + " reason=" + reason + " " + entity);
        BaseAnimationController body = GetRegisteredController(entity.ObjectId) as BaseAnimationController;
        if (body != null)
        {
            body.BlendOutCastClip(0f);
            body.TearDownCastMotionGraph();
        }

        return _tracks.Cancel(entity, cause);
    }
}
