using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tracks root <see cref="Animator"/> instances that must stay paused for Interlude petrify / freeze / paralyze
/// (<see cref="AbnormalPoseKind"/> freeze family). <see cref="AnimPlayback.SetAnimatorSpeed"/> consults this gate
/// so locomotion, combat, and gesture code cannot restore playback while the abnormal visual still demands a frozen pose.
/// </summary>
public static class AbnormalAnimFreezeGate
{
    const float SpeedEpsilon = 0.0001f;

    static readonly HashSet<int> FrozenAnimatorInstanceIds = new HashSet<int>();

    public static void SetFrozen(Animator animator, bool frozen)
    {
        if (animator == null)
            return;
        int id = animator.GetInstanceID();
        if (frozen)
            FrozenAnimatorInstanceIds.Add(id);
        else
            FrozenAnimatorInstanceIds.Remove(id);
    }

    public static bool IsFrozen(Animator animator)
    {
        if (animator == null)
            return false;
        return FrozenAnimatorInstanceIds.Contains(animator.GetInstanceID());
    }

    /// <summary>Blocks a non-zero root animator speed for a frozen pawn (0 always allowed).</summary>
    public static float ClampSpeed(Animator animator, float requestedSpeed)
    {
        if (requestedSpeed <= SpeedEpsilon)
            return requestedSpeed;
        if (IsFrozen(animator))
            return 0f;
        return requestedSpeed;
    }

    public static void ClearAnimator(Animator animator) => SetFrozen(animator, false);

    /// <summary>Test / pool hygiene: drop every registration.</summary>
    public static void ClearAll() => FrozenAnimatorInstanceIds.Clear();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnSubsystemRegistration() => FrozenAnimatorInstanceIds.Clear();
}