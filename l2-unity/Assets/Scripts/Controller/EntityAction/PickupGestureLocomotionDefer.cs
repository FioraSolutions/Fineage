using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shared gate for gait sync and locomotion crossfade while the PicItem pickup gesture plays (#2973).
/// </summary>
public static class PickupGestureLocomotionDefer
{
    static readonly Dictionary<int, float> AuthoredLockUntil = new Dictionary<int, float>();

    /// <summary>Records authored PicItem duration so gait reconcile waits for the real clip, not a hardcoded fallback.</summary>
    public static void BeginAuthoredPickup(int objectId, float authoredSeconds)
    {
        if (objectId <= 0)
            return;
        if (authoredSeconds <= 0.001f)
        {
            AuthoredLockUntil.Remove(objectId);
            return;
        }

        AuthoredLockUntil[objectId] = Time.time + authoredSeconds;
    }

    public static bool ShouldDefer(UserEntity user)
    {
        if (user == null)
            return false;

        if (user.Identity != null && AuthoredLockUntil.TryGetValue(user.Identity.Id, out float until))
        {
            if (Time.time < until)
                return true;
            AuthoredLockUntil.Remove(user.Identity.Id);
        }

        NetworkAnimationController nac = user.GetAnimatorController();
        if (nac is BaseAnimationController motionBody &&
            motionBody.IsGestureActive(ItemDropPresentationIds.PickupAnimationState))
            return true;

        Animator animator = nac != null ? nac.GetAnimator() : null;
        return PickupGestureAnimationClassification.IsBlockingLocomotion(animator);
    }
}