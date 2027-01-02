using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// CrossFade policy for Monster_Basic states.
/// <list type="bullet">
/// <item>Locomotion (wait/walk/run/atkwait) — skip when already playing.</item>
/// <item>Attack one-shots (atk / spatk) — always restart from 0.</item>
/// <item>Death — terminal: CrossFade once, never rewind (predict + Die must not restart the corpse).</item>
/// </list>
/// </summary>
public static class MonsterCrossFade
{
    static readonly HashSet<long> LoggedMissingStates = new HashSet<long>();
    static bool _loggedMissingAtkWaitFallback;

    public static bool TryPlay(
        IAnimationController controller,
        string stateName,
        MonsterAnimState family,
        float? fixedDuration = null)
    {
        if (controller == null || string.IsNullOrEmpty(stateName))
            return false;

        if (TryQueueWhenAnimatorDisabled(controller, stateName, fixedDuration))
            return false;

        bool alreadyPlaying = PlayerLocomotionCrossFade.IsAlreadyPlaying(controller, stateName);
        if (alreadyPlaying)
        {
            // Terminal death + looping locomotion: leave the current state alone.
            if (family == MonsterAnimState.Death || !MonsterAnim.IsOneShot(family))
                return false;
        }

        float duration = fixedDuration ?? LocomotionCrossFadeSettings.ResolveDuration(stateName, controller);
        if (duration <= 0f)
        {
            controller.SnapToState(Animator.StringToHash(stateName), 0f);
            return true;
        }

        if (!TryHasState(controller, stateName, out bool fallbackAtkWaitToWait))
        {
            if (fallbackAtkWaitToWait)
                return TryPlay(controller, MonsterAnim.Wait, MonsterAnimState.Wait, fixedDuration);
            return false;
        }

        if (MonsterAnim.IsOneShot(family))
        {
            controller.CrossFadeRestartInFixedTime(stateName, duration);
            return true;
        }

        controller.CrossFadeInFixedTime(stateName, duration);
        return true;
    }

    /// <summary>
    /// Unknown / legacy names (e.g. damageaction) — CrossFade by raw state name, no skip.
    /// </summary>
    public static bool TryPlayRaw(
        IAnimationController controller,
        string stateName,
        float? fixedDuration = null)
    {
        if (controller == null || string.IsNullOrEmpty(stateName))
            return false;

        if (TryQueueWhenAnimatorDisabled(controller, stateName, fixedDuration))
            return false;

        if (!TryHasState(controller, stateName, out bool fallbackAtkWaitToWait))
        {
            if (fallbackAtkWaitToWait)
                return TryPlayRaw(controller, MonsterAnim.Wait, fixedDuration);
            return false;
        }

        float duration = fixedDuration ?? LocomotionCrossFadeSettings.ResolveDuration(stateName, controller);
        controller.CrossFadeInFixedTime(stateName, duration);
        return true;
    }

    static bool TryQueueWhenAnimatorDisabled(
        IAnimationController controller,
        string stateName,
        float? fixedDuration)
    {
        Animator animator = controller.GetAnimator();
        if (animator == null || animator.isActiveAndEnabled || animator.runtimeAnimatorController == null)
            return false;

        if (controller is NetworkAnimationController net)
            net.QueueDeferredCreatureCrossfade(stateName, fixedDuration);
        return true;
    }

    static bool TryHasState(IAnimationController controller, string stateName, out bool fallbackAtkWaitToWait)
    {
        fallbackAtkWaitToWait = false;
        Animator animator = controller.GetAnimator();
        if (animator == null || string.IsNullOrEmpty(stateName) || animator.runtimeAnimatorController == null)
            return false;

        int hash = Animator.StringToHash(stateName);
        if (animator.HasState(0, hash))
            return true;

        if (string.Equals(stateName, MonsterAnim.AtkWait, StringComparison.OrdinalIgnoreCase)
            && animator.HasState(0, Animator.StringToHash(MonsterAnim.Wait)))
        {
            if (!_loggedMissingAtkWaitFallback)
            {
                _loggedMissingAtkWaitFallback = true;
                Debug.LogError(
                    "[Animation] creature animator missing atkwait — falling back to wait controller="
                    + animator.runtimeAnimatorController.name
                    + " go="
                    + animator.gameObject.name);
            }

            fallbackAtkWaitToWait = true;
            return false;
        }

        LogMissingStateOnce(animator, stateName);
        return false;
    }

    static void LogMissingStateOnce(Animator animator, string stateName)
    {
        long key = ((long)animator.GetInstanceID() << 32) | (uint)stateName.GetHashCode();
        if (!LoggedMissingStates.Add(key))
            return;

        Debug.LogError(
            "[Animation] creature animator missing state=["
            + stateName
            + "] controller="
            + (animator.runtimeAnimatorController != null ? animator.runtimeAnimatorController.name : "null")
            + " go="
            + animator.gameObject.name);
    }
}