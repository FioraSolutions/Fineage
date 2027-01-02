using System;
using System.Collections.Generic;
using UnityEngine;

public partial class BaseAnimationController : AnimationEventsBase, IAnimationController
{
    public CastClipTryPlayResult TryPlayCastPhase(string overrideAnimName, string phaseTriggerName)
    {
        EnsureCastPlayable();
        if (_castPlayable == null)
        {
            return CastClipTryPlayResult.NoGraph;
        }

        return _castPlayable.TryPlay(overrideAnimName, phaseTriggerName);
    }

    public bool TryPlayOneShot(AnimationClip clip)
    {
        if (_castPlayable == null)
        {
            if (TryGetAnimator() && (_animator.avatar == null || !_animator.avatar.isValid))
                MotionGraphAvatar.Ensure(_animator);
            BindCastPlayableWhenActive();
        }

        return _castPlayable != null && _castPlayable.PlayOneShot(clip);
    }

    public void EvaluateMotionGraph(float seconds)
    {
        _castPlayable?.Evaluate(seconds);
        StepRunWatchdog();
    }

    public bool TryPlaySpAtkCombat(AnimationClip clip, string phaseStateName)
    {
        EnsureCastPlayable();
        return _castPlayable != null && _castPlayable.TryPlaySpAtkCombat(clip, phaseStateName);
    }

    public void BlendOutCastClip(float seconds)
    {
        _castPlayable?.Stop(seconds);
    }

    public void BlendOutCastClip(float seconds, CastClipExitReason reason)
    {
        _castPlayable?.Stop(seconds, reason);
    }

    public void SetRunSpeed(float value)
    {
        if (!TryGetAnimator())
            return;
        // Debug.Log("SetRun speed test " + value);
        DriveFloat("run_speed", value);
    }

    public void SetWalkSpeed(float value)
    {
        if (!TryGetAnimator())
            return;
        // Debug.Log("SetWalk speed test " + value);
        DriveFloat("walk_speed", value);
    }

    public void SetIdleCycleRate(float value)
    {
        if (!TryGetAnimator())
            return;
        DriveFloat(PlayerLocomotionCycleTiming.IdleCycleRateParameter, value);
    }
}
