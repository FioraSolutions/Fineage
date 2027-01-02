using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Rider body clip for strider / wyvern mounts (Interlude Strider_* / Wyvern_* race overrides).</summary>
public static class PlayerMountRideAnim
{
    public const string AnimatorStateName = PlayerStriderAnim.State;

    public static void ApplyRidingBodyClip(Entity rider, byte mountKind)
    {
        if (rider == null)
            return;

        if (!InterludeMountKind.IsRiding(mountKind))
            return;

        Animator body = FindBodyAnimator(rider);
        if (body == null)
        {
            Debug.LogError(
                "[MountRideAnim] No Animator on rider objectId="
                + (rider.Identity != null ? rider.Identity.Id : 0)
                + " name='" + rider.name + "'.");
            return;
        }

        string slot = InterludeMountKind.IsFlyingMount(mountKind) ? "Wyvern" : "Strider";
        AnimationClip rideClip;
        try
        {
            rideClip = SkillAnimationDatabase.LoadRaceOverrideClip(slot, rider.RaceId.ToString());
        }
        catch (Exception ex)
        {
            Debug.LogError(
                "[MountRideAnim] Missing riding clip slot=" + slot
                + " raceId=" + rider.RaceId
                + " objectId=" + (rider.Identity != null ? rider.Identity.Id : 0)
                + ": " + ex.Message);
            return;
        }

        if (rideClip == null)
        {
            Debug.LogError(
                "[MountRideAnim] Riding clip null slot=" + slot
                + " raceId=" + rider.RaceId
                + " objectId=" + (rider.Identity != null ? rider.Identity.Id : 0) + ".");
            return;
        }

        RuntimeAnimatorController rac = body.runtimeAnimatorController;
        var overrideController = rac as AnimatorOverrideController;
        if (overrideController == null)
        {
            Debug.LogError(
                "[MountRideAnim] Rider Animator has no AnimatorOverrideController objectId="
                + (rider.Identity != null ? rider.Identity.Id : 0) + ".");
            return;
        }

        AnimationClip templateSlot = FindStriderStateTemplateClip(overrideController);
        if (templateSlot == null)
        {
            Debug.LogError(
                "[MountRideAnim] strider animator slot not found on rider objectId="
                + (rider.Identity != null ? rider.Identity.Id : 0) + ".");
            return;
        }

        AnimatorOverrideController built = AnimatorOverrideControllerRuntime.CloneFromTemplate(
            overrideController,
            overrideController.name + "_mount_rt");
        built[templateSlot] = rideClip;
        AnimatorOverrideControllerRuntime.FinalizeOverridesAndMaterialize(built);
        AnimatorOverrideControllerRuntime.AssignIfChanged(body, built);
    }

    public static void ReleaseRidingBodyClip(Entity rider)
    {
        if (rider == null)
            return;

        Animator body = FindBodyAnimator(rider);
        if (body == null)
            return;

        RuntimeAnimatorController rac = body.runtimeAnimatorController;
        if (rac == null)
            return;

        if (!AnimatorOverrideControllerRuntime.IsMarkedDisposable(rac))
            return;

        AnimatorOverrideController disposable = (AnimatorOverrideController)rac;
        if (disposable.name == null || !disposable.name.EndsWith("_mount_rt", StringComparison.Ordinal))
            return;

        AnimatorOverrideController restored = AnimatorOverrideControllerRuntime.CloneFromTemplate(
            disposable,
            disposable.name.Substring(0, disposable.name.Length - "_mount_rt".Length));
        AnimatorOverrideControllerRuntime.FinalizeOverridesAndMaterialize(restored);
        AnimatorOverrideControllerRuntime.ReleaseDisposableRuntimeController(disposable);
        AnimatorOverrideControllerRuntime.AssignIfChanged(body, restored);
    }

    static Animator FindBodyAnimator(Entity rider)
    {
        NetworkAnimationController network = rider.GetComponentInChildren<NetworkAnimationController>(true);
        if (network != null)
        {
            Animator fromNetwork = network.GetComponent<Animator>();
            if (fromNetwork != null)
                return fromNetwork;
        }

        PlayerAnimationController playerAnim = rider.GetComponentInChildren<PlayerAnimationController>(true);
        if (playerAnim != null)
        {
            Animator fromPlayer = playerAnim.GetComponent<Animator>();
            if (fromPlayer != null)
                return fromPlayer;
        }

        return rider.GetComponentInChildren<Animator>(true);
    }

    static AnimationClip FindStriderStateTemplateClip(AnimatorOverrideController overrideController)
    {
        var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>(overrideController.overridesCount);
        overrideController.GetOverrides(pairs);
        for (int i = 0; i < pairs.Count; i++)
        {
            AnimationClip key = pairs[i].Key;
            if (key == null)
                continue;
            if (key.name.IndexOf("Strider", StringComparison.OrdinalIgnoreCase) >= 0)
                return key;
        }

        AnimationClip[] clips = overrideController.animationClips;
        for (int i = 0; i < clips.Length; i++)
        {
            AnimationClip clip = clips[i];
            if (clip != null && clip.name.IndexOf("Strider", StringComparison.OrdinalIgnoreCase) >= 0)
                return clip;
        }

        return null;
    }
}