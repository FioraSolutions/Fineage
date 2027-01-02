using System;
using UnityEngine;

public static partial class PlayerLocomotionCrossFade
{
    public static bool IsLocomotionStateName(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return false;
        }

        return name.StartsWith("walk", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("run", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("wait", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("atkwait", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsAlreadyPlaying(Animator animator, string stateName, int layer = 0)
    {
        if (animator == null || string.IsNullOrEmpty(stateName))
        {
            return false;
        }

        bool stateMatches;
        BaseAnimationController body = animator.GetComponent<BaseAnimationController>();
        if (body == null)
            body = animator.GetComponentInParent<BaseAnimationController>();
        if (body != null)
            stateMatches = IsAlreadyPlaying(body.GetVisibleState(layer), stateName);
        else
        {
            stateMatches = IsAlreadyPlaying(
                new VisibleLayerState(
                    animator.GetCurrentAnimatorStateInfo(layer),
                    animator.IsInTransition(layer),
                    animator.IsInTransition(layer) ? animator.GetNextAnimatorStateInfo(layer) : default),
                stateName);
        }

        if (!stateMatches)
            return false;

        return LocomotionClipMatchesStateWeaponSuffix(animator, stateName, layer);
    }

    public static bool IsAlreadyPlaying(VisibleLayerState visible, string stateName)
    {
        if (string.IsNullOrEmpty(stateName))
            return false;

        if (visible.Current.IsName(stateName))
        {
            if (visible.InTransition && !visible.Next.IsName(stateName))
                return false;
            return true;
        }

        if (visible.InTransition && visible.Next.IsName(stateName))
            return true;

        return false;
    }

    /// <summary>
    /// Retail <c>LoopIfNeeded</c> compares the wanted locomotion name to the clip actually playing, not only the
    /// Animator state hash — <c>wait_1HS</c> can be active while <c>wait_Hand</c> still blends on layer 0 (#2136 / #2146).
    /// </summary>
    internal static bool LocomotionClipMatchesStateWeaponSuffix(Animator animator, string stateName, int layer = 0)
    {
        if (animator == null || string.IsNullOrEmpty(stateName) || !IsLocomotionStateName(stateName))
            return true;

        if (!TryParseLocomotionStateSuffix(stateName, out string family, out string stateSuffix))
            return true;

        string clipName = PlayerLocomotionPoseSync.ClipNameFromAnimator(animator, layer);
        string playingSuffix = PlayerLocomotionPose.PlayingWeaponSuffix(clipName, family);
        if (playingSuffix == null)
            return true;

        return string.Equals(playingSuffix, stateSuffix, StringComparison.OrdinalIgnoreCase);
    }

    static bool TryParseLocomotionStateSuffix(string stateName, out string family, out string weaponSuffix)
    {
        family = null;
        weaponSuffix = null;
        if (string.IsNullOrEmpty(stateName))
            return false;

        foreach (string candidate in new[] { AtkWaitFamilyToken, WaitFamilyToken, WalkFamilyToken, RunFamilyToken })
        {
            string prefix = candidate + "_";
            if (!stateName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                continue;
            family = candidate;
            weaponSuffix = stateName.Substring(prefix.Length);
            return weaponSuffix.Length > 0;
        }

        return false;
    }

    const string AtkWaitFamilyToken = "atkwait";
    const string WaitFamilyToken = "wait";
    const string WalkFamilyToken = "walk";
    const string RunFamilyToken = "run";
}
