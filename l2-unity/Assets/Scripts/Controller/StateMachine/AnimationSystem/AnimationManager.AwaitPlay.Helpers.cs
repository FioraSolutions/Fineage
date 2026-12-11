using System;
using System.Threading.Tasks;
using UnityEngine;
using System.Collections.Generic;

public partial class AnimationManager
{
    /// <summary>
    /// The lease holder gives the track back once its await settled. Only the lease itself is
    /// released: a newer lease that took the track meanwhile is untouched (stale release = no-op).
    /// </summary>
    private void FinishOverrideAwait(TrackLease lease)
    {
        _tracks.Release(lease);
    }

    private async Task WarnIfAwaitStuck(TrackLease lease, string triggerName, float startedAt)
    {
        await Task.Delay(OVERRIDE_AWAIT_WARN_TIMEOUT_MS);

        if (_tracks.TryGetLive(lease.Entity, out TrackLease live) && ReferenceEquals(live, lease))
        {
            // Debug.LogWarning(
                // $"[AnimAwait] STUCK? objectId={objectId} trigger='{triggerName}' expectedFinish='{expectedFinishName}' " +
                // $"elapsed={Time.time - startedAt:F3}s action=waiting_for_OnAnimationFinished");
        }
    }

    /// <summary>
    /// Reports an unplayable phase — the original client authored no take for this body/weapon,
    /// e.g. Mix04/Mix05 without a Dual take — as a concrete <c>LogError</c> naming the skill, phase,
    /// race and expected clip (once per this manager's miss log). No clip is substituted and no await
    /// is registered; the cast channel belongs to the run and only the run's exit releases it.
    /// </summary>
    private void ReportUnplayablePhase(CombatPhaseResolution phase)
    {
        SkillAnimationResolver.LogUnplayablePhase(_skillAnimationMisses, phase);
    }

    /// <summary>
    /// Subscribes this pawn generation's model to finish events once. A respawned pawn (new
    /// generation, new model) subscribes again.
    /// </summary>
    private void EnsureAwaitSubscribed(EntityHandle entity, AnimationModel model)
    {
        if (!_tracks.MarkSubscribed(entity))
            return;

        model.SubscribeToInternalEvents();
        model.OnAnimationFinishedWithId += OnAnimationFinished;
    }

    /// <summary>
    /// The pawn's current handle. A phase for a pawn that is not registered is a caller bug and
    /// throws naming the objectId; the run's single exit reports it as Broken.
    /// </summary>
    private EntityHandle RequireHandle(int objectId, string what)
    {
        if (_tracks.TryGetHandle(objectId, out EntityHandle handle))
            return handle;

        throw new InvalidOperationException(
            "[TrackOwner] " + what + " on unregistered pawn objectId=" + objectId);
    }

    /// <summary>
    /// A newer cast's phase cannot be played (unplayable take) and takes no lease, yet it still
    /// supersedes the phase this pawn was awaiting: end that lease as Preempted. Nothing stays live.
    /// </summary>
    private void PreemptAwaitWithoutSuccessor(int objectId)
    {
        if (_tracks.TryGetHandle(objectId, out EntityHandle entity) &&
            _tracks.TryGetLive(entity, out TrackLease live))
            _tracks.Preempt(live);
    }

    /// <summary>See <see cref="IAnimationManager.HasPendingPhaseAwait"/>.</summary>
    public bool HasPendingPhaseAwait(int objectId)
    {
        return _tracks.HasLive(objectId);
    }
}
