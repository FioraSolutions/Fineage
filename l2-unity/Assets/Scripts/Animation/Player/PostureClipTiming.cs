using System;
using UnityEngine;

/// <summary>
/// #2423: playback speed of the Player_Basic posture states (<c>sit</c>, <c>sit_wait</c>, <c>stand</c>) so each
/// clip plays for its retail wall-clock length. Imported clips sit on their own timeline (usually 24 fps, some
/// races differ), so the speed is clip.length / AnimTween (frames - 1) / 30 of the clip actually bound to the
/// state in this race's override controller — not a fixed rate and not the notify FrameCount / Rate.
/// </summary>
public static class PostureClipTiming
{
    /// <summary>Sequence stem prefix each posture state's clip carries (Sit_, SitWait_, Stand_).</summary>
    public static string SequencePrefixForState(string stateName)
    {
        if (string.Equals(stateName, "sit", StringComparison.OrdinalIgnoreCase))
            return "Sit_";
        if (string.Equals(stateName, "sit_wait", StringComparison.OrdinalIgnoreCase)
            || string.Equals(stateName, "sitwait", StringComparison.OrdinalIgnoreCase))
            return "SitWait_";
        if (string.Equals(stateName, "stand", StringComparison.OrdinalIgnoreCase))
            return "Stand_";
        return null;
    }

    public static bool IsPostureState(string stateName) => SequencePrefixForState(stateName) != null;

    /// <summary>Clip bound to the posture state: its AnimTween sequence starts with the state's stem.</summary>
    public static bool TryFindStateClip(Animator animator, string stateName, out AnimationClip clip)
    {
        clip = null;
        string prefix = SequencePrefixForState(stateName);
        if (animator == null || prefix == null || animator.runtimeAnimatorController == null)
            return false;

        AnimationClip[] clips = animator.runtimeAnimatorController.animationClips;
        for (int i = 0; i < clips.Length; i++)
        {
            AnimationClip c = clips[i];
            if (c == null)
                continue;
            string sequence;
            try
            {
                sequence = InterludeAnimClipNameParse.AnimTweenSequenceFromClipName(c.name);
            }
            catch (InvalidOperationException)
            {
                continue;
            }

            if (sequence.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                clip = c;
                return true;
            }
        }

        return false;
    }

    /// <summary>Retail seconds of the clip: AnimTween (frames - 1) / 30 for the clip's own race package.</summary>
    public static bool TryOfficialSeconds(AnimationClip clip, out float seconds)
    {
        seconds = 0f;
        if (clip == null)
            return false;
        string sequence;
        try
        {
            sequence = InterludeAnimClipNameParse.AnimTweenSequenceFromClipName(clip.name);
        }
        catch (InvalidOperationException)
        {
            return false;
        }

        int us = sequence.IndexOf('_');
        if (us < 0 || us >= sequence.Length - 1)
            return false;
        string meshAnim = sequence.Substring(us + 1) + "_anim";
        return AnimTweenTable.Instance.TryGetSequenceSeconds(meshAnim, sequence, out seconds);
    }

    public static bool TryStateSpeed(Animator animator, string stateName, out float speed, out float officialSeconds)
    {
        speed = AnimPlayback.GestureRate;
        officialSeconds = 0f;
        if (!TryFindStateClip(animator, stateName, out AnimationClip clip))
            return false;
        if (!TryOfficialSeconds(clip, out officialSeconds))
            return false;
        speed = AnimPlayback.PostureAnimatorRate(clip.length, officialSeconds);
        return true;
    }

    /// <summary>
    /// Sets Animator.speed for the posture state that is current, or that the animator is transitioning into.
    /// Called by <see cref="PlayerStatePostureRate"/> on every posture state, so the automatic sit → sit_wait
    /// switch (and remote players, who never go through AnimationManager.PlayExactAnimatorState) get their own rate.
    /// </summary>
    public static void ApplyForState(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        if (animator == null)
            return;

        if (animator.IsInTransition(layerIndex))
        {
            AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(layerIndex);
            if (next.fullPathHash != stateInfo.fullPathHash)
            {
                // Outgoing posture state: the incoming one owns the speed unless it is not a posture state.
                if (!IsNextPosture(animator, layerIndex))
                    RestoreRootAnimatorSpeed(animator);
                return;
            }
        }

        string stateName = StateNameOf(stateInfo);
        if (stateName != null && TryStateSpeed(animator, stateName, out float speed, out _))
            ApplyRootAnimatorSpeed(animator, speed);
    }

    static void ApplyRootAnimatorSpeed(Animator animator, float speed)
    {
        BaseAnimationController body = animator != null ? animator.GetComponent<BaseAnimationController>() : null;
        if (body == null && animator != null)
            body = animator.GetComponentInParent<BaseAnimationController>();
        if (body != null)
            body.SetAnimatorSpeed(speed);
        else
            AnimPlayback.SetAnimatorSpeed(animator, speed);
    }

    static void RestoreRootAnimatorSpeed(Animator animator)
    {
        ApplyRootAnimatorSpeed(animator, AnimPlayback.GestureRate);
    }

    static readonly int SitHash = Animator.StringToHash("sit");
    static readonly int SitWaitHash = Animator.StringToHash("sit_wait");
    static readonly int StandHash = Animator.StringToHash("stand");

    static string StateNameOf(AnimatorStateInfo info)
    {
        if (info.shortNameHash == SitHash) return "sit";
        if (info.shortNameHash == SitWaitHash) return "sit_wait";
        if (info.shortNameHash == StandHash) return "stand";
        return null;
    }

    static bool IsPostureHash(int shortNameHash) =>
        shortNameHash == SitHash || shortNameHash == SitWaitHash || shortNameHash == StandHash;

    static bool IsNextPosture(Animator animator, int layerIndex) =>
        IsPostureHash(animator.GetNextAnimatorStateInfo(layerIndex).shortNameHash);

    /// <summary>True when the animator is currently playing or transitioning into sit / sit_wait / stand.</summary>
    public static bool IsAnimatorInPostureState(Animator animator, int layerIndex = 0)
    {
        if (animator == null)
            return false;
        if (IsPostureHash(animator.GetCurrentAnimatorStateInfo(layerIndex).shortNameHash))
            return true;
        return animator.IsInTransition(layerIndex) && IsNextPosture(animator, layerIndex);
    }

    /// <summary>Leaving a posture state for a non-posture state (wait, locomotion, cast…) restores speed 1.</summary>
    public static void RestoreIfLeavingPosture(Animator animator, int layerIndex)
    {
        if (animator == null)
            return;
        if (animator.IsInTransition(layerIndex) && IsNextPosture(animator, layerIndex))
            return;
        if (!animator.IsInTransition(layerIndex))
        {
            int h = animator.GetCurrentAnimatorStateInfo(layerIndex).shortNameHash;
            if (h == SitHash || h == SitWaitHash || h == StandHash)
                return;
        }

        RestoreRootAnimatorSpeed(animator);
    }
}
