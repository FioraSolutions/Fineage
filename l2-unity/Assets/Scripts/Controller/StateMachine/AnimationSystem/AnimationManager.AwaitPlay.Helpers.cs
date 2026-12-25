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
    private void FinishOverrideAwait(TrackPhase lease)
    {
        _tracks.Release(lease);
    }

    /// <summary>
    /// The run watchdog (#2226 5b S4), one per-frame step of the pawn (<c>BaseAnimationController</c>'s frame step):
    /// ends the pawn's current run as Expired once its plan deadline passed on <see cref="Clock"/>, the clock the phase
    /// awaits measure on. Releases only the track (<see cref="TrackOwnerRegistry.Expire"/>).
    /// </summary>
    public void ExpireOverdueRun(int objectId)
    {
        if (!_tracks.TryGetHandle(objectId, out EntityHandle entity) || !_tracks.TryGetRun(entity, out RunLease run))
            return;
        if (_tracks.Expire(run, _clock.Now))
            Debug.LogWarning(
                "[SkillRun] watchdog expired " + run + " at " + _clock.Now.ToString("F3") + "s: no phase finish by its deadline " +
                run.DeadlineAt.ToString("F3") + "s (max(server CastTime, plan phase walls)); the track is released, the cast lease is the server's");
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
    /// Subscribes this pawn generation's model to finish events once, and records it only after the
    /// subscription was actually made. A replaced model or a respawned pawn is a new generation and
    /// subscribes again; the old model is unsubscribed when its generation is retired.
    /// </summary>
    private void EnsureAwaitSubscribed(EntityHandle entity, AnimationModel model)
    {
        if (_tracks.IsSubscribed(entity))
            return;

        if (model == null)
            throw new InvalidOperationException("[TrackOwner] no animation model to subscribe for " + entity);

        model.SubscribeToInternalEvents();
        // The handler carries this generation: its finishes can only reach this pawn's leases.
        Action<string, int> handler = (name, _) => OnModelAnimationFinished(entity, name);
        model.OnAnimationFinishedWithId += handler;
        _finishHandlers[model] = handler;
        _tracks.MarkSubscribed(entity);
    }

    /// <summary>The old model of a retired generation stops delivering finish events.</summary>
    protected override void UnsubscribeRetiredModel(AnimationModel model)
    {
        if (_finishHandlers.TryGetValue(model, out Action<string, int> handler))
        {
            model.OnAnimationFinishedWithId -= handler;
            _finishHandlers.Remove(model);
        }
    }

    private readonly Dictionary<AnimationModel, Action<string, int>> _finishHandlers =
        new Dictionary<AnimationModel, Action<string, int>>();

    /// <summary>See <see cref="IAnimationManager.BeginRun"/>.</summary>
    public RunLease BeginRun(int objectId, long runId)
    {
        if (!_tracks.TryGetHandle(objectId, out EntityHandle entity))
            throw new InvalidOperationException("[TrackOwner] run=" + runId + " on unregistered pawn objectId=" + objectId);
        return _tracks.BeginRun(entity, runId);
    }

    /// <summary>See <see cref="IAnimationManager.SetRunPlan"/>.</summary>
    public void SetRunPlan(RunLease run, SkillExecutionPlan plan)
    {
        _tracks.SetRunPlan(run, plan);
        // The watchdog is armed with the plan, on the phase awaits' own clock: max(server CastTime, plan phase walls).
        run.DeadlineAt = _clock.Now + plan.RunDeadlineSeconds;
        OnSkillRunPlanStarted(run, plan);
    }

    /// <summary>See <see cref="IAnimationManager.TryGetLivePhase"/>.</summary>
    public RunPhaseSpeedStatus TryGetLivePhase(int objectId, out SkillPlanPhase phase) =>
        _tracks.TryGetLivePhase(objectId, out phase);

    public RunPhaseSpeedStatus TryGetLivePlanPhaseCount(int objectId, out int phaseCount) =>
        _tracks.TryGetLivePlanPhaseCount(objectId, out phaseCount);

    public RunPhaseSpeedStatus TryGetRunCursorPhase(int objectId, out SkillPlanPhase phase) =>
        _tracks.TryGetRunCursorPhase(objectId, out phase);

    /// <summary>See <see cref="IAnimationManager.TryGetRunStateSpeed"/>.</summary>
    public RunPhaseSpeedStatus TryGetRunStateSpeed(int objectId, int stateIndex, out float speed) =>
        _tracks.TryGetRunStateSpeed(objectId, stateIndex, out speed);

    public RunPhaseSpeedStatus TryGetRunStateWall(int objectId, int stateIndex, out float wallSeconds) =>
        _tracks.TryGetRunStateWall(objectId, stateIndex, out wallSeconds);

    /// <summary>See <see cref="IAnimationManager.EndRun"/>.</summary>
    public void EndRun(RunLease run)
    {
        if (run != null)
            ClearBodyReleaseState(run.Entity.ObjectId, run.RunId);
        _tracks.EndRun(run);
    }

    /// <summary>See <see cref="IAnimationManager.IsTrackOwnedByRun"/>.</summary>
    public bool IsTrackOwnedByRun(RunLease run) => _tracks.IsTrackOwnedBy(run);

    /// <inheritdoc cref="IAnimationManager.HasLiveSkillRun"/>
    public bool HasLiveSkillRun(int objectId) =>
        _tracks.TryGetHandle(objectId, out EntityHandle entity) &&
        _tracks.TryGetRun(entity, out RunLease run) &&
        run.IsLive;
}
