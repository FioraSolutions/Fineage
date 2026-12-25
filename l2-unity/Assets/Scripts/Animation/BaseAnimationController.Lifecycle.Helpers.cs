using System;
using System.Collections.Generic;
using UnityEngine;

public partial class BaseAnimationController : AnimationEventsBase, IAnimationController
{
    public bool TryPlayCastPhase(string overrideAnimName, string phaseTriggerName)
    {
        EnsureCastPlayable();
        if (_castPlayable == null)
        {
            return false;
        }

        return _castPlayable.TryPlay(overrideAnimName, phaseTriggerName);
    }

    public bool TryPlayOneShot(AnimationClip clip)
    {
        EnsureCastPlayable();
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

    /// <summary>
    /// Destroys the cast <see cref="UnityEngine.Playables.PlayableGraph"/> (cancel, despawn, session end). The next cast rebuilds it.
    /// </summary>
    public void TearDownCastMotionGraph()
    {
        if (_castPlayable == null)
            return;

        _castPlayable.Dispose();
        _castPlayable = null;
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
}
