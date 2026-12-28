using System;
using System.Threading.Tasks;
using UnityEngine;
using System.Collections.Generic;

public partial class AnimationManager
{
    /// <summary>
    /// A combat phase of the plan: the state was resolved once into the plan from the body profile
    /// (<see cref="SkillPlanPhase.Combat"/>, #2168); it is played and awaited as is, nothing is re-resolved
    /// from the pawn's current race/weapon here.
    /// </summary>
    private async Task<PhaseAwaitResult> AsyncPlayCombatPhase(RunLease run, SkillPlanPhase planned)
    {
        if (!planned.Combat.HasValue)
        {
            throw new InvalidOperationException(
                "[SkillRun] combat phase without a resolved combat state (SkillExecutionPlanResolver) " + planned);
        }

        CombatPhaseResolution phase = planned.Combat.Value;
        if (phase.IsUnplayable)
        {
            // The original client authored no take for this body/weapon (Mix04/Mix05 without a Dual
            // take). The failure is explicit on the plan's resolution (Status=MissingClip, miss logged
            // with skillId / phase / race / expected clip); nothing is played or substituted and no
            // await is registered. Completed only says "this phase is done, advance the chain"; the
            // cast channel is the run's and is released by the run's own exit. The phase that was
            // awaited for this pawn is superseded by this newer cast: drop it from the map first, then
            // end it as Preempted, so no completed await stays registered.
            ReleaseCastOverlayWhenLeavingCastGraph(run.Entity.ObjectId);
            _tracks.SkipPhase(run, planned.Index);
            if (phase.Status != CombatPhaseStatus.RetailEmptySlot)
                ReportUnplayablePhase(phase);
            return PhaseAwaitResult.Completed;
        }

        int objectId = run.Entity.ObjectId;
        if (phase.Status == CombatPhaseStatus.AnimatorState)
            ReleaseCastOverlayWhenLeavingCastGraph(objectId);
        // BeginPhase plays under the run's own track lease (taken once at BeginRun); it publishes the phase before ending any older one.
        TrackPhase lease = _tracks.BeginPhase(run, planned.Index, phase.StateName);
        PhaseAwaitResult result;
        try
        {
            // Subscribe before anything plays, so an immediate finish cannot be missed.
            EnsureAwaitSubscribed(run.Entity, GetModel(objectId));
            PlayerAnimationTrigger(objectId, phase.StateName, useFinalName: false, preparedCombatPhase: phase);
            result = await lease.Task;
        }
        finally
        {
            // Also when preparation threw: the lease never outlives its phase (the run reports Broken).
            FinishOverrideAwait(lease);
        }
        return result;
    }

    /// <summary>
    /// Plays one phase of a <see cref="SkillExecutionPlan"/> and awaits its end. Dispatches on the
    /// playback the plan chose; the slot, clip and finish event come from the plan (validated by the
    /// resolver), not from here.
    /// </summary>
    public Task<PhaseAwaitResult> AsyncPlayPlannedPhase(RunLease run, SkillPlanPhase phase)
    {
        switch (phase.Playback)
        {
            case SkillPlanPlayback.CombatTrigger:
                return AsyncPlayCombatPhase(run, phase);
            case SkillPlanPlayback.CastOverride:
                return AsyncPlayAnimationRaceOverrides(run, phase.Trigger, phase.OverrideClip, phase.FinishEvent, phase.Index);
            default:
                throw new InvalidOperationException("[SkillRun] unknown plan playback " + phase);
        }
    }

    private async Task<PhaseAwaitResult> AsyncPlayAnimationRaceOverrides(
        RunLease run, string triggerName, string overrideAnimationName, string expectedFinishName, int phaseId)
    {
        int objectId = run.Entity.ObjectId;
        // BeginPhase plays under the run's own track lease (taken once at BeginRun); it publishes the phase before ending any older one.
        TrackPhase lease = _tracks.BeginPhase(run, phaseId, expectedFinishName);
        PhaseAwaitResult result;
        try
        {
        AnimationModel model = GetModel(objectId);
        // Subscribe before anything plays (TryPlayCastPhase can finish at once).
        EnsureAwaitSubscribed(run.Entity, model);
        BaseAnimationController castBody = model.GetController() as BaseAnimationController;
        CastClipTryPlayResult playResult = CastClipTryPlayResult.NoGraph;
        if (castBody != null)
        {
            using (MagicSkillUseTrace.Measure("anim.playable"))
                playResult = castBody.TryPlayCastPhase(overrideAnimationName, triggerName);
        }

        // The cast graph is the one playback of an override phase. A body without it (no animator/graph) cannot play the take,
        // and no other body's clip (the old FDarkElf root-animator swap) is played in its place.
        if (playResult != CastClipTryPlayResult.Played)
        {
            string body = model.GetController() != null ? model.GetController().GetAnimatorName() : null;
            string raceHint = castBody != null && castBody.TryGetCharacterRace(out CharacterRaceAnimation race)
                ? race.ToString()
                : body;
            throw new InvalidOperationException(
                "[SkillRun] override phase cannot be played objectId=" + objectId + " phase=" + phaseId +
                " trigger=" + triggerName + " slot=" + overrideAnimationName + " body=" + (body ?? "<none>") +
                " expected=" + SkillAnimationResolver.ExpectedOverridePath(overrideAnimationName, raceHint) +
                " tryPlay=" + playResult);
        }

        // Debug.Log(
            // $"[AnimAwait] START objectId={objectId} trigger='{triggerName}' override='{overrideAnimationName}' " +
            // $"expectedFinish='{expectedFinishName}' mode=override now={Time.time:F3}");


        result = await lease.Task;
        }
        finally
        {
            FinishOverrideAwait(lease);
        }
        // Debug.Log(
            // $"[AnimAwait] {result} objectId={objectId} trigger='{triggerName}' " +
            // $"mode=override elapsed={Time.time - startedAt:F3}s now={Time.time:F3}");
        return result;
    }
}
