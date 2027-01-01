using UnityEngine;

/// <summary>
/// Shared gate for gait sync and locomotion crossfade while the PicItem pickup gesture plays (#2973).
/// </summary>
public static class PickupGestureLocomotionDefer
{
    public static bool ShouldDefer(UserEntity user)
    {
        if (user == null)
            return false;

        NetworkAnimationController nac = user.GetAnimatorController();
        if (nac is BaseAnimationController motionBody &&
            motionBody.IsGestureActive(ItemDropPresentationIds.PickupAnimationState))
            return true;

        Animator animator = nac != null ? nac.GetAnimator() : null;
        return PickupGestureAnimationClassification.IsBlockingLocomotion(animator);
    }
}