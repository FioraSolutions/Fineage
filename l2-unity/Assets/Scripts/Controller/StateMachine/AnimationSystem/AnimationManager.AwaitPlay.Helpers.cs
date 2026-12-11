using System;
using System.Threading.Tasks;
using UnityEngine;
using System.Collections.Generic;

public partial class AnimationManager
{
    private void FinishOverrideAwait(
        int objectId,
        TaskCompletionSource<PhaseAwaitResult> tcs,
        string expectedFinishName,
        PhaseAwaitResult result)
    {
        if (_tcsMap.TryGetValue(objectId, out TaskCompletionSource<PhaseAwaitResult> live) &&
            ReferenceEquals(live, tcs))
        {
            _tcsMap.Remove(objectId);
        }

        if (result != PhaseAwaitResult.Completed)
        {
            return;
        }

        if (_expectedFinishNameByObjectId.TryGetValue(objectId, out string exp) &&
            string.Equals(exp, expectedFinishName, StringComparison.Ordinal))
        {
            _expectedFinishNameByObjectId.Remove(objectId);
        }
    }

    private async Task WarnIfAwaitStuck(int objectId, string triggerName, string expectedFinishName, float startedAt)
    {
        await Task.Delay(OVERRIDE_AWAIT_WARN_TIMEOUT_MS);

        if (_expectedFinishNameByObjectId.TryGetValue(objectId, out string currentExpected) &&
            string.Equals(currentExpected, expectedFinishName, StringComparison.Ordinal))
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

    protected override void ForgetAwaitState(int objectId)
    {
        _expectedFinishNameByObjectId.Remove(objectId);
        _awaitSubscribedObjectIds.Remove(objectId);
    }

    private void EnsureAwaitSubscribed(int objectId, AnimationModel model)
    {
        if (_awaitSubscribedObjectIds.Contains(objectId))
        {
            return;
        }

        model.SubscribeToInternalEvents();
        model.OnAnimationFinishedWithId += OnAnimationFinished;
        _awaitSubscribedObjectIds.Add(objectId);
    }

    /// <summary>
    /// A phase await whose continuation never runs inline on the thread that completes it: the run
    /// that waited resumes after the map is in its final state, not in the middle of a tick, a
    /// cancel or a swap.
    /// </summary>
    private static TaskCompletionSource<PhaseAwaitResult> NewPhaseAwait()
    {
        return new TaskCompletionSource<PhaseAwaitResult>(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    /// <summary>
    /// Registers <paramref name="tcs"/> as the await of <paramref name="objectId"/> together with its
    /// expected finish name, and returns the await it replaced (null when none). The caller ends the
    /// replaced await as Preempted only after this returns, so the new await is already published.
    /// </summary>
    private TaskCompletionSource<PhaseAwaitResult> PublishAwait(
        int objectId,
        TaskCompletionSource<PhaseAwaitResult> tcs,
        string expectedFinishName)
    {
        _tcsMap.TryGetValue(objectId, out TaskCompletionSource<PhaseAwaitResult> previous);
        _tcsMap[objectId] = tcs;
        _expectedFinishNameByObjectId[objectId] = expectedFinishName;
        return previous;
    }

    /// <summary>
    /// A newer cast's phase cannot be played (unplayable take) and registers no await, yet it still
    /// supersedes the phase this pawn was awaiting: remove that await and its expected name, then end
    /// it as Preempted. Nothing stays registered.
    /// </summary>
    private void PreemptAwaitWithoutSuccessor(int objectId)
    {
        if (!_tcsMap.TryGetValue(objectId, out TaskCompletionSource<PhaseAwaitResult> previous))
            return;

        _tcsMap.Remove(objectId);
        _expectedFinishNameByObjectId.Remove(objectId);
        previous.TrySetResult(PhaseAwaitResult.Preempted);
    }

    /// <summary>See <see cref="IAnimationManager.HasPendingPhaseAwait"/>.</summary>
    public bool HasPendingPhaseAwait(int objectId)
    {
        return _tcsMap.ContainsKey(objectId);
    }
}
