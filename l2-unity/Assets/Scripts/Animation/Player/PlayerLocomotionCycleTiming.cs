using System;
using UnityEngine;

/// <summary>
/// Shared retail cycle clock for player locomotion loops (<c>wait_*</c>, <c>atkwait_*</c>, <c>walk_*</c>, <c>run_*</c>):
/// official seconds = <c>frame_count / rate</c> from <c>anim-sequences.tsv</c> (via <see cref="AnimNotifyTable"/>).
/// Stationary loops drive the Animator float <see cref="IdleCycleRateParameter"/> (bound to wait/atkwait
/// <c>m_Speed</c>) to <c>unityClipLength / officialSeconds</c> so root <see cref="Animator.speed"/> stays at
/// <see cref="AnimPlayback.GestureRate"/> and crossfade wall-clock is not scaled. Walk/run keep state
/// <c>m_Speed</c> at 1 and use <c>walk_speed</c> / <c>run_speed</c> with the same import scale.
/// </summary>
public static class PlayerLocomotionCycleTiming
{
    /// <summary>Player_Basic / Lobby_Basic wait and atkwait states bind state speed to this float.</summary>
    public const string IdleCycleRateParameter = "speed";
    public static bool IsStationaryLocomotionState(string stateName)
    {
        if (string.IsNullOrEmpty(stateName))
            return false;
        if (string.Equals(stateName, "wait_hit", StringComparison.OrdinalIgnoreCase))
            return false;
        return stateName.StartsWith(PlayerLocomotionPose.WaitFamily + "_", StringComparison.OrdinalIgnoreCase)
            || stateName.StartsWith(PlayerLocomotionPose.AtkWaitFamily + "_", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsMovingLocomotionState(string stateName) =>
        !string.IsNullOrEmpty(stateName)
        && (stateName.StartsWith(PlayerLocomotionPose.WalkFamily + "_", StringComparison.OrdinalIgnoreCase)
            || stateName.StartsWith(PlayerLocomotionPose.RunFamily + "_", StringComparison.OrdinalIgnoreCase));

    /// <summary>Official wall-clock cycle from MeshAnimation sequence metadata (anim-sequences + notify rows).</summary>
    public static bool TryOfficialCycleSeconds(
        string clipName,
        string ownerMeshAnimation,
        out float officialSeconds,
        out string error)
    {
        officialSeconds = 0f;
        error = null;
        if (!AnimNotifySequenceResolver.TryResolve(clipName, ownerMeshAnimation, out string animation, out string sequence, out error))
            return false;
        if (string.IsNullOrEmpty(animation))
        {
            error = "no sequence clock for animation=\"" + (animation ?? "") + "\" sequence=\"" + sequence + "\"";
            return false;
        }

        if (AnimNotifyTable.TryGetSequenceClock(animation, sequence, out int frames, out float rate)
            && rate > 0f
            && frames > 0)
        {
            officialSeconds = frames / rate;
            return true;
        }

        AnimTweenTable animTweens = TablePacketServices.AnimTweens;
        if (animTweens != null
            && animTweens.TryGetSequenceSeconds(animation, sequence, out officialSeconds)
            && officialSeconds > 0f)
        {
            return true;
        }

        error = "no sequence clock for animation=\"" + animation + "\" sequence=\"" + sequence + "\"";
        return false;
    }

    /// <summary>Seconds per authored sequence frame (for loop-seam append), not Unity sample spacing.</summary>
    public static bool TryOfficialFramePeriodSeconds(
        string clipName,
        string ownerMeshAnimation,
        out float framePeriodSeconds)
    {
        framePeriodSeconds = 0f;
        if (!AnimNotifySequenceResolver.TryResolve(
                clipName, ownerMeshAnimation, out string animation, out string sequence, out _)
            || string.IsNullOrEmpty(animation))
            return false;

        if (!AnimNotifyTable.TryGetSequenceClock(animation, sequence, out int frames, out float rate)
            || frames <= 0
            || rate <= 0f)
            return false;

        framePeriodSeconds = 1f / rate;
        return true;
    }

    public static string MeshAnimationFromClipName(string clipName)
    {
        if (string.IsNullOrEmpty(clipName))
            return null;
        int us = clipName.IndexOf('_');
        if (us <= 0)
            return null;
        return clipName.Substring(0, us) + "_anim";
    }

    public static float ImportScaleRate(float unityClipLength, float officialCycleSeconds) =>
        AnimPlayback.PostureAnimatorRate(unityClipLength, officialCycleSeconds);

    public static bool TryStateAnimatorSpeed(Animator animator, string stateName, out float animatorSpeed, out float officialSeconds)
    {
        animatorSpeed = AnimPlayback.GestureRate;
        officialSeconds = 0f;
        if (!TryFindStateClip(animator, stateName, out AnimationClip clip))
            return false;
        string owner = ResolveMeshAnimationHint(animator);
        if (!TryOfficialCycleSeconds(clip.name, owner, out officialSeconds, out _))
            return false;
        animatorSpeed = ImportScaleRate(clip.length, officialSeconds);
        return true;
    }

    /// <summary>Wall-clock seconds for one loop given state speed multiplier, gait float, and root animator speed.</summary>
    public static float EffectiveCycleSeconds(
        float unityClipLength,
        float animatorStateSpeed,
        float speedParameter,
        float rootAnimatorSpeed)
    {
        float product = animatorStateSpeed * speedParameter * rootAnimatorSpeed;
        if (product <= 0.0001f || unityClipLength < 0.01f)
            return 0f;
        return unityClipLength / product;
    }

    public static void ApplyStationaryCycleRate(Animator animator, string stateName)
    {
        if (animator == null || !IsStationaryLocomotionState(stateName))
            return;
        if (animator.IsInTransition(0))
            return;
        if (!TryStateAnimatorSpeed(animator, stateName, out float cycleRate, out _))
            return;
        ApplyIdleCycleRate(animator, cycleRate);
    }

    /// <summary>Restores idle cycle float after leaving wait/atkwait; root speed is unchanged.</summary>
    public static void RestoreIdleCycleRateAfterStationary(Animator animator)
    {
        if (animator == null)
            return;
        ApplyIdleCycleRate(animator, AnimPlayback.GestureRate);
    }

    public static bool TryRefreshIdleCycleRate(Animator animator, string stateName)
    {
        if (animator == null || !IsStationaryLocomotionState(stateName))
            return false;
        if (!TryStateAnimatorSpeed(animator, stateName, out float cycleRate, out _))
            return false;
        ApplyIdleCycleRate(animator, cycleRate);
        return true;
    }

    public static bool TryFindStateClip(Animator animator, string stateName, out AnimationClip clip)
    {
        clip = LocomotionGait.FindClip(animator, stateName);
        return clip != null;
    }

    static void ApplyIdleCycleRate(Animator animator, float cycleRate)
    {
        BaseAnimationController body = animator.GetComponent<BaseAnimationController>();
        if (body == null)
            body = animator.GetComponentInParent<BaseAnimationController>();
        if (body != null)
            body.SetIdleCycleRate(cycleRate);
        else if (AnimatorBoolSet.HasFloat(animator, IdleCycleRateParameter))
            animator.SetFloat(IdleCycleRateParameter, cycleRate);
    }

    static string ResolveMeshAnimationHint(Animator animator)
    {
        if (animator == null)
            return null;
        BaseAnimationController body = animator.GetComponent<BaseAnimationController>();
        if (body == null)
            body = animator.GetComponentInParent<BaseAnimationController>();
        if (body != null)
            return MeshAnimationHint(body.GetAnimatorName());
        RuntimeAnimatorController rac = animator.runtimeAnimatorController;
        return rac != null ? MeshAnimationHint(rac.name) : null;
    }

    static string MeshAnimationHint(string raceOrControllerName)
    {
        if (string.IsNullOrEmpty(raceOrControllerName))
            return null;
        string name = raceOrControllerName;
        while (name.EndsWith(AnimatorOverrideControllerRuntime.SocialRuntimeSuffix, StringComparison.Ordinal))
            name = name.Substring(0, name.Length - AnimatorOverrideControllerRuntime.SocialRuntimeSuffix.Length);
        if (name.EndsWith(".overrideController", StringComparison.OrdinalIgnoreCase))
            name = name.Substring(0, name.Length - ".overrideController".Length);
        return name.EndsWith("_anim", StringComparison.Ordinal) ? name : name + "_anim";
    }
}