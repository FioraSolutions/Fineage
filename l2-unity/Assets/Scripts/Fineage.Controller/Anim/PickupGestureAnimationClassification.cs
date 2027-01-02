using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Single authority for PicItem / pickup gesture states and clips that must not be
/// interrupted by gait reconcile or locomotion crossfade (#2973).
/// </summary>
public static class PickupGestureAnimationClassification
{
    static readonly List<AnimatorClipInfo> ClipScratchCurrent = new List<AnimatorClipInfo>(4);
    static readonly List<AnimatorClipInfo> ClipScratchNext = new List<AnimatorClipInfo>(4);
    public static bool IsKnownAnimatorStateName(string stateName)
    {
        if (string.IsNullOrEmpty(stateName))
            return false;
        return string.Equals(stateName, ItemDropPresentationIds.PickupAnimationState,
            System.StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsClipName(string clipName)
    {
        if (string.IsNullOrEmpty(clipName))
            return false;
        if (clipName.IndexOf("PicItem", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return true;
        if (clipName.IndexOf("pickup", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return true;
        if (clipName.IndexOf(".ao_pickup", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return true;
        return false;
    }

    public static bool IsAnimatorStateInfo(AnimatorStateInfo stateInfo)
    {
        if (stateInfo.fullPathHash == 0)
            return false;
        return stateInfo.IsName(ItemDropPresentationIds.PickupAnimationState);
    }

    /// <summary>
    /// Animator is in (or blending through) the pickup gesture — locomotion must defer.
    /// </summary>
    public static bool IsBlockingLocomotion(Animator animator, int layer = 0)
    {
        if (animator == null)
            return false;

        AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(layer);
        if (IsAnimatorStateInfo(current))
            return true;

        AnimatorLayerClipInfoScratch.FillCurrent(animator, layer, ClipScratchCurrent);
        if (ClipInfosContainPickup(ClipScratchCurrent))
            return true;

        if (!animator.IsInTransition(layer))
            return false;

        AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(layer);
        if (IsAnimatorStateInfo(next))
            return true;

        AnimatorLayerClipInfoScratch.FillNext(animator, layer, ClipScratchNext);
        return ClipInfosContainPickup(ClipScratchNext);
    }

    static bool ClipInfosContainPickup(IReadOnlyList<AnimatorClipInfo> clips)
    {
        if (clips == null)
            return false;
        for (int i = 0; i < clips.Count; i++)
        {
            AnimationClip clip = clips[i].clip;
            if (clip != null && IsClipName(clip.name))
                return true;
        }
        return false;
    }
}