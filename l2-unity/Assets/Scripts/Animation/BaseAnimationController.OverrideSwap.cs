using UnityEngine;

public partial class BaseAnimationController
{
    /// <summary>
    /// The ONE way to swap a pawn's runtime <see cref="AnimatorOverrideController"/> (social gesture clip,
    /// NPC locomotion/weapon override). Assigns it to the Animator, rebuilds the motion graph's controller
    /// playable on it (the graph renders the pawn and otherwise keeps the controller it was bound with),
    /// records it as the owned <see cref="_overrideController"/> so <c>OnDestroy</c> releases the last runtime
    /// controller, and releases the previous runtime controller only after the graph no longer references it.
    /// </summary>
    public void SwapOverrideController(AnimatorOverrideController built)
    {
        if (built == null || !TryGetAnimator())
            return;

        RuntimeAnimatorController previous = _animator.runtimeAnimatorController;
        if (previous == built)
            return;

        // A CrossFade issued while the base layer is mid-transition (e.g. social01 during walk -> wait) does not
        // start. Finish the running transition on its destination first, then swap and let the caller CrossFade.
        if (AnimatorNonTriggerParameters.CanSample(_animator) && _animator.IsInTransition(0))
        {
            AnimatorStateInfo next = _animator.GetNextAnimatorStateInfo(0);
            SnapToState(next.fullPathHash, next.normalizedTime);
        }

        bool graphAlive = IsGraphAlive;
        bool active = _animator.isActiveAndEnabled;

        if (graphAlive && active)
        {
            if (!MotionSnapshot.TryCapture(_animator, this, out MotionSnapshot snapshot))
            {
                Debug.LogError(
                    "[MotionPipeline] SwapOverrideController: MotionSnapshot capture failed on " + name
                    + " objectId=" + ObjectId + " — override swap aborted.");
                return;
            }

            AnimatorNonTriggerParameters.Snapshot parameterSnapshot = AnimatorNonTriggerParameters.Capture(_animator);
            AnimatorOverrideControllerRuntime.AssignIfChanged(_animator, built);
            AnimatorNonTriggerParameters.Restore(_animator, parameterSnapshot, _objectId);
            snapshot.ApplyTo(_animator);
            _castPlayable.SyncControllerFromAnimator(snapshot);
            CommitOverrideControllerSwap(built, previous);
            return;
        }

        if (!graphAlive && !active)
        {
            AnimatorOverrideControllerRuntime.AssignIfChanged(_animator, built);
            CommitOverrideControllerSwap(built, previous);
            return;
        }

        if (!graphAlive && active)
        {
            bool canSample = AnimatorNonTriggerParameters.CanSample(_animator);
            AnimatorNonTriggerParameters.Snapshot parameterSnapshot = default;
            if (canSample)
                parameterSnapshot = AnimatorNonTriggerParameters.Capture(_animator);
            MotionSnapshot motionSnapshot = default;
            bool capturedMotion = canSample
                && MotionSnapshot.TryCapture(_animator, this, out motionSnapshot);
            AnimatorOverrideControllerRuntime.AssignIfChanged(_animator, built);
            if (canSample)
                AnimatorNonTriggerParameters.Restore(_animator, parameterSnapshot, _objectId);
            if (capturedMotion)
                motionSnapshot.ApplyTo(_animator);
            CommitOverrideControllerSwap(built, previous);
            return;
        }

        // graphAlive && !active — stale graph from the previous pool life.
        Debug.LogError(
            "[MotionPipeline] SwapOverrideController: stale cast graph on inactive pawn " + name
            + " objectId=" + ObjectId + " — disposing graph before override swap.");
        _castPlayable.Dispose();
        _castPlayable = null;
        AnimatorOverrideControllerRuntime.AssignIfChanged(_animator, built);
        CommitOverrideControllerSwap(built, previous);
    }

    void CommitOverrideControllerSwap(AnimatorOverrideController built, RuntimeAnimatorController previous)
    {
        RuntimeAnimatorController retired = _retiredController;
        _retiredController = null;
        _overrideController = built;
        if (retired != null && retired != built && retired != previous && retired != _runtimeWrap)
            AnimatorOverrideControllerRuntime.ReleaseDisposableRuntimeController(retired);
        if (previous != null && previous != built)
            _retiredController = previous as AnimatorOverrideController;
    }

    /// <summary>Npc/monster locomotion cache key source — the spawn override, not a disposable skill/social runtime copy.</summary>
    public bool TryGetNpcLocomotionTemplateSource(out AnimatorOverrideController template)
    {
        template = null;
        if (_originalRaceAnimatorController is AnimatorOverrideController original)
        {
            template = original;
            return true;
        }

        if (_animator != null
            && _animator.runtimeAnimatorController is AnimatorOverrideController current
            && !AnimatorOverrideControllerRuntime.IsMarkedDisposable(current))
        {
            template = current;
            return true;
        }

        return false;
    }

    /// <summary>True when the cast <see cref="PlayableGraph"/> is built and its controller playable is valid.</summary>
    public bool IsGraphAlive => _castPlayable != null && _castPlayable.IsGraphAlive;

    /// <summary>Pool return / despawn: drop the cast graph so the next life does not inherit a stale playable.</summary>
    public void DisposeMotionGraphForPool()
    {
        _castPlayable?.Dispose();
        _castPlayable = null;
        _spawnMissingGraphLogged = false;
    }

    AnimatorOverrideController _retiredController;
    AnimatorOverrideController _runtimeWrap;

    void ReleaseRetiredController()
    {
        AnimatorOverrideController retired = _retiredController;
        _retiredController = null;
        if (retired != null && retired != _overrideController)
            AnimatorOverrideControllerRuntime.ReleaseDisposableRuntimeController(retired);

        AnimatorOverrideController wrap = _runtimeWrap;
        _runtimeWrap = null;
        if (wrap != null && wrap != _overrideController && wrap != retired)
            AnimatorOverrideControllerRuntime.ReleaseDisposableRuntimeController(wrap);
    }

#if UNITY_INCLUDE_TESTS
    internal CastClipPlayable EditModeCastPlayable => _castPlayable;
    internal AnimatorOverrideController EditModeOverrideController => _overrideController;
#endif
}