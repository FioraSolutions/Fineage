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
        {
            Debug.LogError("[SocialAnim] action id=" + socialActionId + " entity is null — cannot prepare social clip.");
            return false;
        }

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

        AnimatorOverrideControllerRuntime.MaterializeAfterInPlaceMutation(animator, oc);
        return true;
    }

    /// <summary>
    /// The ONE animation-controller resolution for every pawn's social gesture: only the
    /// controller registered in the AnimationManager roster
    /// (<see cref="PlayerLocomotionPoseSync.ResolveController"/>), where every spawner
    /// registers the pawn via <c>World.RegisterSpawnAnimation</c> — PlayerSpawner,
    /// UserSpawner, NpcSpawner and MonsterSpawner alike. No root-NetworkAnimationController
    /// shortcut anywhere: that shape exists only on remotes/creatures, the hero's
    /// PlayerAnimationController sits on a child, and two resolutions drifted into the
    /// hero-leg bug (#2190). A pawn missing from the roster is a loud error naming the
    /// action id, entity and objectId — never a silent skip, never a fallback path.
    /// </summary>
    public static IAnimationController ResolveController(Entity entity, int socialActionId)
    {
        if (entity == null)
        {
            Debug.LogError("[SocialAnim] action id=" + socialActionId + " entity is null — cannot resolve animation controller.");
            return null;
        }

        IAnimationController controller = PlayerLocomotionPoseSync.ResolveController(entity);
        if (controller == null)
        {
            Debug.LogError(
                "[SocialAnim] action id=" + socialActionId + " entity=" + entity.name +
                " objectId=" + (entity.Identity != null ? entity.Identity.Id.ToString() : "(no identity)") +
                " has no IAnimationController registered in the AnimationManager roster"
                + " — spawn did not register this pawn's animation.");
            return null;
        }

        if (controller.GetAnimator() == null)
        {
            Debug.LogError(
                "[SocialAnim] action id=" + socialActionId + " entity=" + entity.name +
                " objectId=" + (entity.Identity != null ? entity.Identity.Id.ToString() : "(no identity)") +
                " registered animation controller " + controller.GetType().Name + " has no Animator.");
            return null;
        }

        return controller;
    }

    /// <summary>
    /// The pawn's Animator, resolved through the same roster controller as
    /// <see cref="ResolveController"/> — one resolution, used by the clip override below
    /// and by <c>EntityActionVisual.PlaySocial</c>'s CrossFade.
    /// </summary>
    public static Animator ResolveAnimator(Entity entity, int socialActionId)
    {
        return ResolveController(entity, socialActionId)?.GetAnimator();
    }
}