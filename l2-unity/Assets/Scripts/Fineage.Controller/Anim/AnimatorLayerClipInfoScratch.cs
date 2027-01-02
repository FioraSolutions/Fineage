using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Zero-GC reads of the Animator's current/next clip info via reusable lists (#2974 / #3066).
/// </summary>
public static class AnimatorLayerClipInfoScratch
{
    public static void FillCurrent(Animator animator, int layer, List<AnimatorClipInfo> buffer)
    {
        buffer.Clear();
        if (animator == null)
            return;
        animator.GetCurrentAnimatorClipInfo(layer, buffer);
    }

    public static void FillNext(Animator animator, int layer, List<AnimatorClipInfo> buffer)
    {
        buffer.Clear();
        if (animator == null)
            return;
        animator.GetNextAnimatorClipInfo(layer, buffer);
    }

    public static bool TryGetPrimaryClipName(IReadOnlyList<AnimatorClipInfo> buffer, out string clipName)
    {
        clipName = null;
        if (buffer == null || buffer.Count == 0)
            return false;
        AnimationClip clip = buffer[0].clip;
        if (clip == null)
            return false;
        clipName = clip.name;
        return true;
    }

    /// <summary>
    /// Crossfade-aware dominant clip on layer 0 (notify + gait hot paths).
    /// </summary>
    public static bool TryResolveDominantClipForLayer0(
        Animator animator,
        List<AnimatorClipInfo> buffer,
        out string clipName,
        out bool inTransition)
    {
        clipName = null;
        inTransition = false;
        if (animator == null)
            return false;

        inTransition = animator.IsInTransition(0);
        if (inTransition)
            FillNext(animator, 0, buffer);
        else
            FillCurrent(animator, 0, buffer);

        if (TryGetPrimaryClipName(buffer, out clipName))
            return true;

        if (!inTransition)
            return false;

        inTransition = false;
        FillCurrent(animator, 0, buffer);
        return TryGetPrimaryClipName(buffer, out clipName);
    }
}