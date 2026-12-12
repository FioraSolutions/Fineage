using System;
using System.Threading.Tasks;
using UnityEngine;
using System.Collections.Generic;

public partial class AnimationManager
{
    public async Task<PhaseAwaitResult> AsyncPlayAnimationTrigger(RunLease run, string triggerName, int phaseId)
    {
        int objectId = run.Entity.ObjectId;
        float startedAt = Time.time;

        // The phase is resolved once here and handed to the play side, so the state that is played
        // and the finish name awaited below are the same object (#2150).
        CombatPhaseResolution? phase = ResolveCombatPhaseForObject(objectId, triggerName);

        if (phase.HasValue && phase.Value.IsUnplayable)
        {
            // The original client authored no take for this body/weapon (Mix04/Mix05 without a Dual
            // take). The failure is explicit on the same result object (Status=MissingClip, miss
            // logged with skillId / phase / race / expected clip); nothing is played or substituted
            // and no await is registered. Completed only says "this phase is done, advance the
            // chain"; the cast channel is the run's and is released by the run's own exit.
            // Nothing new is awaited, but the phase that was awaited for this pawn is superseded by
            // this newer cast: drop it from the map first, then end it as Preempted, so no completed
            // await stays registered and a finish event cannot land on it.
            _tracks.ClaimWithoutLease(run);
            ReportUnplayablePhase(phase.Value);
            return PhaseAwaitResult.Completed;
        }

        string expectedFinishName = phase.HasValue
            ? phase.Value.StateName
            : GetFinalNameAnim(objectId, triggerName);

        // Acquire publishes the new lease before it ends the previous holder as Preempted.
        TrackLease lease = _tracks.Acquire(run, phaseId, expectedFinishName);
        PhaseAwaitResult result;
        try
        {
            // Subscribe before anything plays, so an immediate finish cannot be missed.
            EnsureAwaitSubscribed(run.Entity, GetModel(objectId));
            PlayerAnimationTrigger(objectId, triggerName, useFinalName: true, preparedCombatPhase: phase);
            result = await lease.Task;
        }
        finally
        {
            // Also when preparation threw: the lease never outlives its phase (the run reports Broken).
            FinishOverrideAwait(lease);
        }
        // Debug.Log(
            // $"[AnimAwait] {result} objectId={objectId} trigger='{triggerName}' " +
            // $"mode=default elapsed={Time.time - startedAt:F3}s now={Time.time:F3}");
        return result;
    }

    /// <summary>
    /// Plays one phase of a <see cref="SkillExecutionPlan"/> and awaits its end. Dispatches on the
    /// playback the plan chose; the slot, clip and finish event come from the plan, not from here.
    /// </summary>
    public Task<PhaseAwaitResult> AsyncPlayPlannedPhase(RunLease run, SkillPlanPhase phase)
    {
        switch (phase.Playback)
        {
            case SkillPlanPlayback.CombatTrigger:
                return AsyncPlayAnimationTrigger(run, phase.Trigger, phase.Index);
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
        float startedAt = Time.time;
        if (string.IsNullOrEmpty(expectedFinishName))
            throw new InvalidOperationException(
                "[SkillRun] cast phase without a finish event trigger=" + triggerName + " clip=" + overrideAnimationName);
        // Acquire publishes the new lease before it ends the previous holder as Preempted.
        TrackLease lease = _tracks.Acquire(run, phaseId, expectedFinishName);
        PhaseAwaitResult result;
        try
        {
        AnimationModel model = GetModel(objectId);
        // Subscribe before anything plays (TryPlayCastPhase can finish at once).
        EnsureAwaitSubscribed(run.Entity, model);
        BaseAnimationController castBody = model.GetController() as BaseAnimationController;
        bool playedOnGraph = false;
        if (castBody != null)
        {
            using (MagicSkillUseTrace.Measure("anim.playable"))
                playedOnGraph = castBody.TryPlayCastPhase(overrideAnimationName, triggerName);
        }

        if (SkillAnimationRunner.Trace)
        {
            BaseAnimationController body = castBody;
            Debug.Log(
                "[SUMMON_ANIM] RaceOverride trigger=" + triggerName +
                " override=" + overrideAnimationName +
                " playedOnGraph=" + playedOnGraph +
                " controller=" + (body != null ? body.GetType().Name : "null") +
                " animator=" + (body != null ? body.GetAnimatorName() : "none") +
                " expectedFinish=" + expectedFinishName);
        }

        if (!playedOnGraph)
        {
            //Root Animator FDarkElf
            string animName = SkillAnimationDatabase.GetAnimationClipName(triggerName, "FDarkElf");
            using (MagicSkillUseTrace.Measure("anim.replaceClip"))
                model.GetController().ReplaceAnimClip(animName, overrideAnimationName);
        }

        // Debug.Log(
            // $"[AnimAwait] START objectId={objectId} trigger='{triggerName}' override='{overrideAnimationName}' " +
            // $"expectedFinish='{expectedFinishName}' mode=override now={Time.time:F3}");

        _ = WarnIfAwaitStuck(lease, triggerName, startedAt);

        if (!playedOnGraph)
        {
            using (MagicSkillUseTrace.Measure("anim.trigger"))
                PlayerAnimationTrigger(objectId, triggerName, false);
        }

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

    public async Task<PhaseAwaitResult> AsyncAwaitOverrideAnimationFinish(RunLease run, string expectedFinishNameOrTrigger, int phaseId)
    {
        int objectId = run.Entity.ObjectId;
        float startedAt = Time.time;
        string sanitizedExpected = SkillAnimationDatabase.ResolveOverrideCompletionEventName(
            string.IsNullOrWhiteSpace(expectedFinishNameOrTrigger)
                ? string.Empty
                : expectedFinishNameOrTrigger.Trim());

        // Acquire publishes the new lease before it ends the previous holder as Preempted.
        TrackLease lease = _tracks.Acquire(run, phaseId, sanitizedExpected);
        PhaseAwaitResult result;
        try
        {
        EnsureAwaitSubscribed(run.Entity, GetModel(objectId));

        // Debug.Log(
            // $"[AnimAwait] START objectId={objectId} expectedFinish='{sanitizedExpected}' mode=await_finish now={Time.time:F3}");

        _ = WarnIfAwaitStuck(lease, "await_finish", startedAt);

        result = await lease.Task;
        }
        finally
        {
            FinishOverrideAwait(lease);
        }

        // Debug.Log(
            // $"[AnimAwait] {result} objectId={objectId} expectedFinish='{sanitizedExpected}' " +
            // $"mode=await_finish elapsed={Time.time - startedAt:F3}s now={Time.time:F3}");
        return result;
    }
}
