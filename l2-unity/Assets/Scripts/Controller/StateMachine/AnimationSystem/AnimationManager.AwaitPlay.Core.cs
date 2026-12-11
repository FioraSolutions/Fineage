using System;
using System.Threading.Tasks;
using UnityEngine;
using System.Collections.Generic;

public partial class AnimationManager
{
    public async Task<PhaseAwaitResult> AsyncPlayAnimationTrigger(int objectId, string triggerName)
    {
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
            PreemptAwaitWithoutSuccessor(objectId);
            ReportUnplayablePhase(phase.Value);
            return PhaseAwaitResult.Completed;
        }

        string expectedFinishName = phase.HasValue
            ? phase.Value.StateName
            : GetFinalNameAnim(objectId, triggerName);

        var tcs = NewPhaseAwait();
        // Publish the new await first, then end the superseded one: its continuation (possibly
        // inline) already sees the newer await registered, never a half-swapped map.
        TaskCompletionSource<PhaseAwaitResult> superseded = PublishAwait(objectId, tcs, expectedFinishName);
        superseded?.TrySetResult(PhaseAwaitResult.Preempted);

        AnimationModel model = GetModel(objectId);

        EnsureAwaitSubscribed(objectId, model);

        // Debug.Log($"[AnimAwait] START objectId={objectId} trigger='{triggerName}' mode=default now={Time.time:F3}");
        PlayerAnimationTrigger(objectId, triggerName, useFinalName: true, preparedCombatPhase: phase);

        PhaseAwaitResult result = await tcs.Task;
        FinishOverrideAwait(objectId, tcs, expectedFinishName, result);
        // Debug.Log(
            // $"[AnimAwait] {result} objectId={objectId} trigger='{triggerName}' " +
            // $"mode=default elapsed={Time.time - startedAt:F3}s now={Time.time:F3}");
        return result;
    }

    public async Task<PhaseAwaitResult> AsyncPlayAnimationRaceOverrides(int objectId, string triggerName , string overrideAnimationName)
    {
        float startedAt = Time.time;
        string expectedFinishName = SkillAnimationDatabase.ResolveOverrideCompletionEventName(triggerName);
        var tcs = NewPhaseAwait();
        // Publish the new await first, then end the superseded one: its continuation (possibly
        // inline) already sees the newer await registered, never a half-swapped map.
        TaskCompletionSource<PhaseAwaitResult> superseded = PublishAwait(objectId, tcs, expectedFinishName);
        superseded?.TrySetResult(PhaseAwaitResult.Preempted);
        AnimationModel model = GetModel(objectId);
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

        EnsureAwaitSubscribed(objectId, model);

        // Debug.Log(
            // $"[AnimAwait] START objectId={objectId} trigger='{triggerName}' override='{overrideAnimationName}' " +
            // $"expectedFinish='{expectedFinishName}' mode=override now={Time.time:F3}");

        _ = WarnIfAwaitStuck(objectId, triggerName, expectedFinishName, startedAt);

        if (!playedOnGraph)
        {
            using (MagicSkillUseTrace.Measure("anim.trigger"))
                PlayerAnimationTrigger(objectId, triggerName, false);
        }

        PhaseAwaitResult result = await tcs.Task;
        FinishOverrideAwait(objectId, tcs, expectedFinishName, result);
        // Debug.Log(
            // $"[AnimAwait] {result} objectId={objectId} trigger='{triggerName}' " +
            // $"mode=override elapsed={Time.time - startedAt:F3}s now={Time.time:F3}");
        return result;
    }

    public async Task<PhaseAwaitResult> AsyncAwaitOverrideAnimationFinish(int objectId, string expectedFinishNameOrTrigger)
    {
        float startedAt = Time.time;
        string sanitizedExpected = SkillAnimationDatabase.ResolveOverrideCompletionEventName(
            string.IsNullOrWhiteSpace(expectedFinishNameOrTrigger)
                ? string.Empty
                : expectedFinishNameOrTrigger.Trim());

        var tcs = NewPhaseAwait();
        // Publish the new await first, then end the superseded one: its continuation (possibly
        // inline) already sees the newer await registered, never a half-swapped map.
        TaskCompletionSource<PhaseAwaitResult> superseded = PublishAwait(objectId, tcs, sanitizedExpected);
        superseded?.TrySetResult(PhaseAwaitResult.Preempted);

        AnimationModel model = GetModel(objectId);
        EnsureAwaitSubscribed(objectId, model);

        // Debug.Log(
            // $"[AnimAwait] START objectId={objectId} expectedFinish='{sanitizedExpected}' mode=await_finish now={Time.time:F3}");

        _ = WarnIfAwaitStuck(objectId, "await_finish", sanitizedExpected, startedAt);

        PhaseAwaitResult result = await tcs.Task;
        FinishOverrideAwait(objectId, tcs, sanitizedExpected, result);

        // Debug.Log(
            // $"[AnimAwait] {result} objectId={objectId} expectedFinish='{sanitizedExpected}' " +
            // $"mode=await_finish elapsed={Time.time - startedAt:F3}s now={Time.time:F3}");
        return result;
    }
}
