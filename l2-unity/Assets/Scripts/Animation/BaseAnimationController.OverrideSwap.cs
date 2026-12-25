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
        if (_animator.isActiveAndEnabled && _animator.IsInTransition(0))
        {
            AnimatorStateInfo next = _animator.GetNextAnimatorStateInfo(0);
            SnapToState(next.fullPathHash, next.normalizedTime);
        }

        AnimatorOverrideControllerRuntime.AssignIfChanged(_animator, built);
        _castPlayable?.SyncControllerFromAnimator();
        RuntimeAnimatorController retired = _retiredController;
        _retiredController = null;
        _overrideController = built;
        // EditMode: DestroyImmediate of the previous runtime override right after the swap left the Animator
        // without its controller ("Animator does not have an AnimatorController", HasState == false), so the
        // social CrossFade was dropped. Keep the previous one alive until the next swap / Initialize / OnDestroy.
        // The remote player's Initialize wrapper (FElf_player_rt) is different: destroying it on the next swap
        // also clears HasState on the social override that replaced it, so it stays alive until Initialize / OnDestroy.
        if (retired != null && retired != built && retired != previous && retired != _runtimeWrap)
            AnimatorOverrideControllerRuntime.ReleaseDisposableRuntimeController(retired);
        if (previous != null && previous != built)
            _retiredController = previous as AnimatorOverrideController;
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
