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

        BaseAnimationController body = animator.GetComponent<BaseAnimationController>();
        if (body == null)
            body = animator.GetComponentInParent<BaseAnimationController>();
        if (body != null)
            return IsAlreadyPlaying(body.GetVisibleState(layer), stateName);

        return IsAlreadyPlaying(
            new VisibleLayerState(
                animator.GetCurrentAnimatorStateInfo(layer),
                animator.IsInTransition(layer),
                animator.IsInTransition(layer) ? animator.GetNextAnimatorStateInfo(layer) : default),
            stateName);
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
}
