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

    const string AtkWaitFallbackLogState = "atkwait_fallback";

    public static bool TryPlay(
        IAnimationController controller,
        string stateName,
        MonsterAnimState family,
        float? fixedDuration = null)
    {
        if (controller == null || string.IsNullOrEmpty(stateName))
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
            if (!AnimatorReady(controller))
                return false;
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

    static bool AnimatorReady(IAnimationController controller)
    {
        Animator animator = controller.GetAnimator();
        return animator != null
               && animator.isActiveAndEnabled
               && animator.runtimeAnimatorController != null;
    }

    static bool TryHasState(IAnimationController controller, string stateName, out bool fallbackAtkWaitToWait)
    {
        fallbackAtkWaitToWait = false;
        Animator animator = controller.GetAnimator();
        if (animator == null || string.IsNullOrEmpty(stateName) || animator.runtimeAnimatorController == null)
            return false;
        if (!animator.isActiveAndEnabled)
            return false;

        RuntimeAnimatorController rac = animator.runtimeAnimatorController;
        int hash = Animator.StringToHash(stateName);
        if (animator.HasState(0, hash))
            return true;

        if (string.Equals(stateName, MonsterAnim.AtkWait, StringComparison.OrdinalIgnoreCase)
            && animator.HasState(0, Animator.StringToHash(MonsterAnim.Wait)))
        {
            LogMissingStateOnce(rac, AtkWaitFallbackLogState, animator,
                "[Animation] creature animator missing atkwait — falling back to wait controller="
                + rac.name
                + " go="
                + animator.gameObject.name);
            fallbackAtkWaitToWait = true;
            return false;
        }

        LogMissingStateOnce(rac, stateName, animator, null);
        return false;
    }

    static void LogMissingStateOnce(
        RuntimeAnimatorController rac,
        string stateName,
        Animator animator,
        string customMessage)
    {
        long key = MissingStateLogKey(rac, stateName);
        if (!LoggedMissingStates.Add(key))
            return;

        if (!string.IsNullOrEmpty(customMessage))
        {
            Debug.LogError(customMessage);
            return;
        }

        Debug.LogError(
            "[Animation] creature animator missing state=["
            + stateName
            + "] controller="
            + (rac != null ? rac.name : "null")
            + " go="
            + animator.gameObject.name);
    }

    static long MissingStateLogKey(RuntimeAnimatorController rac, string stateName)
    {
        int ctrlId = rac != null ? rac.GetInstanceID() : 0;
        unchecked
        {
            return ((long)ctrlId << 32) | (uint)stateName.GetHashCode();
        }
    }
}