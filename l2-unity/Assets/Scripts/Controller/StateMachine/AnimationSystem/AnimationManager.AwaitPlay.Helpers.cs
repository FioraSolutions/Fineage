using System;
using System.Threading.Tasks;
using UnityEngine;
using System.Collections.Generic;

public partial class AnimationManager
{
    private void FinishOverrideAwait(
        int objectId,
        TaskCompletionSource<bool> tcs,
        string expectedFinishName,
        bool completed)
    {
        if (_tcsMap.TryGetValue(objectId, out TaskCompletionSource<bool> live) &&
            ReferenceEquals(live, tcs))
        {
            _tcsMap.Remove(objectId);
        }

        if (!completed)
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
    /// An unplayable phase — the original client authored no take for this body/weapon, e.g.
    /// Mix04/Mix05 without a Dual take — is an explicit failure, not a silent skip: the miss is a
    /// concrete <c>LogError</c> naming the skill, phase, race and expected clip; no clip is
    /// substituted, no await is registered, and the cast channel is released immediately so the cast
    /// cannot stay held and no timeout is ever needed.
    /// </summary>
    private void ReleaseUnplayablePhase(CombatPhaseResolution phase)
    {
        SkillAnimationResolver.LogUnplayablePhase(phase);

        // No take plays and no SMB finish event can arrive for this phase, so nothing else on the
        // normal path would close the cast. Close it now, exactly as a finished cast does, and only
        // when this cast is the held channel (mirrors AbstractAttackEvents.Exit).
        if (AnimChannel.IsHeld(AnimChannel.Kind.Cast))
            MagicSkillPresentation.EndCastChannel();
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
}
