using UnityEngine;

/// <summary>
/// Single authority for full-body SocialAction / SpWait clips and animator states that must not
/// overlap walk/run locomotion (#2501, PR review: one classifier for state + clip + transition).
/// </summary>
public static class FullBodySocialAnimationClassification
{
    static readonly string[] KnownAnimatorStateNames =
    {
        InterludeSocialAnimationCatalog.SocialAnimatorStateName,
        "social",
        "spwait",
        "spwait01",
        "spwait02",
    };

    public static bool IsKnownAnimatorStateName(string stateName)
    {
        if (string.IsNullOrEmpty(stateName))
            return false;
        for (int i = 0; i < KnownAnimatorStateNames.Length; i++)
        {
            if (string.Equals(stateName, KnownAnimatorStateNames[i], System.StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public static bool IsClipName(string clipName)
    {
        if (string.IsNullOrEmpty(clipName))
            return false;
        if (clipName.IndexOf("Social_", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return true;
        if (clipName.IndexOf("spwait", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return true;
        if (clipName.IndexOf(".ao_social", System.StringComparison.OrdinalIgnoreCase) >= 0)
            return true;
        return false;
    }

    public static bool IsAnimatorStateInfo(AnimatorStateInfo stateInfo)
    {
        if (stateInfo.fullPathHash == 0)
            return false;
        for (int i = 0; i < KnownAnimatorStateNames.Length; i++)
        {
            if (stateInfo.IsName(KnownAnimatorStateNames[i]))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Animator is in (or blending through) a full-body social/SpWait pose — states and weighted clips.
    /// </summary>
    public static bool IsBlockingLocomotion(Animator animator, int layer = 0)
    {
        if (animator == null)
            return false;

        AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(layer);
        if (IsAnimatorStateInfo(current))
            return true;

        if (ClipInfosContainFullBodySocial(animator.GetCurrentAnimatorClipInfo(layer)))
            return true;

        if (!animator.IsInTransition(layer))
            return false;

        AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(layer);
        if (IsAnimatorStateInfo(next))
            return true;

        return ClipInfosContainFullBodySocial(animator.GetNextAnimatorClipInfo(layer));
    }

    static bool ClipInfosContainFullBodySocial(AnimatorClipInfo[] clips)
    {
        if (clips == null)
            return false;
        for (int i = 0; i < clips.Length; i++)
        {
            AnimationClip clip = clips[i].clip;
            if (clip != null && IsClipName(clip.name))
                return true;
        }
        return false;
    }
}