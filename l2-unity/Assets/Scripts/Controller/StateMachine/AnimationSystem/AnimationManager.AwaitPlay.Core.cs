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

        if (_tcsMap.TryGetValue(objectId, out var oldTcs))
        {
            oldTcs.TrySetResult(PhaseAwaitResult.Preempted);
        }

        if (phase.HasValue && phase.Value.IsUnplayable)
        {
            // The original client authored no take for this body/weapon (Mix04/Mix05 without a Dual
            // take). The failure is explicit on the same result object (Status=MissingClip, miss
            // logged with skillId / phase / race / expected clip), nothing is played or substituted,
            // no await is registered, and the cast channel is released right here. Completed only
            // says "this phase is done": the runner must not abort the chain on it, because any
            // other result skips onComplete and would leave the skill state waiting forever. No
            // timeout is involved, nothing waits for a finish event that cannot arrive.
            ReleaseUnplayablePhase(phase.Value);
            return PhaseAwaitResult.Completed;
        }

        string expectedFinishName = phase.HasValue
            ? phase.Value.StateName
            : GetFinalNameAnim(objectId, triggerName);

        var tcs = new TaskCompletionSource<PhaseAwaitResult>();
        _tcsMap[objectId] = tcs;
        _expectedFinishNameByObjectId[objectId] = expectedFinishName;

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
        if (_tcsMap.TryGetValue(objectId, out var oldTcs))
        {
            // Debug.Log(
                // $"[AnimAwait] SUPERSEDE objectId={objectId} newTrigger='{triggerName}' " +
                // $"override='{overrideAnimationName}' (prev await → Preempted, no WAIT_RETURN)");
            oldTcs.TrySetResult(PhaseAwaitResult.Preempted);
        }

        var tcs = new TaskCompletionSource<PhaseAwaitResult>();
        _tcsMap[objectId] = tcs;
        _expectedFinishNameByObjectId[objectId] = expectedFinishName;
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

        if (_tcsMap.TryGetValue(objectId, out TaskCompletionSource<PhaseAwaitResult> oldTcs))
        {
            oldTcs.TrySetResult(PhaseAwaitResult.Preempted);
        }

        var tcs = new TaskCompletionSource<PhaseAwaitResult>();
        _tcsMap[objectId] = tcs;
        _expectedFinishNameByObjectId[objectId] = sanitizedExpected;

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
