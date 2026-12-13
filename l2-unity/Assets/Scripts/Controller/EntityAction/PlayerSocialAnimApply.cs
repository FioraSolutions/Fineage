using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Swaps the race override clip behind Player_Basic <c>social01</c> before a social gesture plays.
/// </summary>
public static class PlayerSocialAnimApply
{
    const string SocialState = InterludeSocialAnimationCatalog.SocialAnimatorStateName;

    public static bool TryPrepareSocialClip(Entity entity, int socialActionId, out string stateToPlay)
    {
        stateToPlay = SocialState;
        if (entity == null)
            return false;

        if (!InterludeSocialAnimationCatalog.TryGetClipStem(socialActionId, out string clipStem))
            return false;

        CharacterRaceAnimation race = entity.RaceId;
        if (!InterludeSocialAnimationCatalog.TryLoadClip(race, clipStem, out AnimationClip clip))
        {
            Debug.LogError(
                "[SocialAnim] action id=" + socialActionId + " race=" + race +
                " gender=" + InterludeSocialAnimationCatalog.GenderLabel(race) +
                " missing clip stem '" + clipStem + "' under " +
                InterludeSocialAnimationCatalog.ClipResourcesFolder(race) +
                " expected *" + InterludeSocialAnimationCatalog.ExpectedClipFileSubstring(race, clipStem) + "*");
            return false;
        }

        Animator animator = ResolveAnimator(entity, socialActionId);
        if (animator == null)
            return false;

        AnimatorOverrideController oc = animator.runtimeAnimatorController as AnimatorOverrideController;
        if (oc == null)
        {
            Debug.LogError(
                "[SocialAnim] action id=" + socialActionId + " race=" + race +
                " entity=" + entity.name +
                " runtime controller is not an AnimatorOverrideController: " +
                (animator.runtimeAnimatorController != null
                    ? animator.runtimeAnimatorController.name
                    : "(null)"));
            return false;
        }

        var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>(oc.overridesCount);
        oc.GetOverrides(overrides);
        bool bound = false;
        for (int i = 0; i < overrides.Count; i++)
        {
            AnimationClip original = overrides[i].Key;
            if (original == null)
                continue;
            string on = original.name;
            string vn = overrides[i].Value != null ? overrides[i].Value.name : null;
            if (on.IndexOf(SocialState, StringComparison.OrdinalIgnoreCase) < 0
                && on.IndexOf(InterludeSocialAnimationCatalog.PlaceholderClipNameFragment,
                    StringComparison.OrdinalIgnoreCase) < 0
                && (string.IsNullOrEmpty(vn)
                    || (vn.IndexOf(SocialState, StringComparison.OrdinalIgnoreCase) < 0
                        && vn.IndexOf(InterludeSocialAnimationCatalog.PlaceholderClipNameFragment,
                            StringComparison.OrdinalIgnoreCase) < 0)))
                continue;

            oc[original] = clip;
            bound = true;
            break;
        }

        if (!bound)
        {
            Debug.LogError(
                "[SocialAnim] action id=" + socialActionId + " race=" + race +
                " could not find social01 override slot on animator.");
            return false;
        }

        return true;
    }

    /// <summary>
    /// One Animator resolution for every pawn: the controller registered in the
    /// AnimationManager roster (PlayerSpawner and UserSpawner both register there via
    /// World.RegisterSpawnAnimation). The typed root NetworkAnimationController shortcut
    /// only exists on remotes — the hero's controller sits on a child — so it must not be
    /// the resolution path, and a missing Animator is an error naming the pawn, never a
    /// silent skip.
    /// </summary>

    public static Animator ResolveAnimator(Entity entity, int socialActionId)
    {
        if (entity == null)
        {
            Debug.LogError("[SocialAnim] action id=" + socialActionId + " entity is null — cannot resolve Animator.");
            return null;
        }

        Animator animator = entity.GetAnimatorControllerAnimator();
        if (animator != null)
            return animator;

        animator = PlayerLocomotionPoseSync.ResolveController(entity)?.GetAnimator();
        if (animator != null)
            return animator;

        Debug.LogError(
            "[SocialAnim] action id=" + socialActionId + " entity=" + entity.name +
            " objectId=" + (entity.Identity != null ? entity.Identity.Id.ToString() : "(no identity)") +
            " has no Animator: no NetworkAnimationController on the root and no IAnimationController "
            + "registered in the AnimationManager roster — spawn did not register this pawn's animation.");
        return null;
    }
}