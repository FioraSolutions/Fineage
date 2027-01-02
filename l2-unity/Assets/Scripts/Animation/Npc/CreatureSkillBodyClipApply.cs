using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Binds the retail MobSkillAnimgrp body clip onto the creature override before playback. One resolver path for all NPCs/monsters.
/// </summary>
public static class CreatureSkillBodyClipApply
{
    public static bool TryPrepare(Entity entity, string mobSkillSeqName, out string animatorStateName)
    {
        animatorStateName = null;
        if (entity == null || entity.Identity == null)
            return false;
        if (!MobSkillAnimgrpSequenceCatalog.TryAnimatorStateName(mobSkillSeqName, out animatorStateName))
            return false;

        Animator animator = entity.Animator != null
            ? entity.Animator
            : entity.GetComponentInChildren<Animator>(true);
        if (animator == null || animator.runtimeAnimatorController == null)
            return false;
        if (!animator.HasState(0, Animator.StringToHash(animatorStateName)))
            return false;

        if (!CreatureSkillBodyClipResolver.TryLoadMobSkillClip(entity, mobSkillSeqName, out AnimationClip clip)
            || clip == null)
            return false;

        AnimatorOverrideController source = animator.runtimeAnimatorController as AnimatorOverrideController;
        if (source == null)
            return false;

        NetworkAnimationController nac = entity.GetComponent<NetworkAnimationController>();
        AnimatorOverrideController cacheTemplate = ResolveLocomotionCacheTemplate(source, nac);
        if (cacheTemplate == null)
            return false;

        AnimationClip template = CreatureSkillBodyClipResolver.TemplateClipForState(cacheTemplate, animatorStateName);
        if (template == null)
        {
            Debug.LogError(
                "[Skill] creature MobSkillAnimgrp template slot missing npcId=" + entity.Identity.NpcId
                + " seqName=[" + mobSkillSeqName + "] state=[" + animatorStateName + "]"
                + " controller=" + source.name);
            return false;
        }

        if (TryGetBoundSkillClip(source, template, out AnimationClip bound) && bound == clip)
            return true;

        string meshStem = CreatureSkillBodyClipResolver.MeshStem(entity);
        string weaponSuffix = WeaponSuffix(entity);
        if (string.IsNullOrEmpty(meshStem))
            return false;

        AnimatorOverrideController locomotion = AnimatorOverrideControllerRuntime.GetOrBuildNpcLocomotionOverride(
            cacheTemplate,
            meshStem,
            weaponSuffix,
            draft => NpcAnimationClipBinder.PopulateLocomotionOverrides(
                draft, meshStem, weaponSuffix, cacheTemplate));

        if (locomotion == null)
            return false;

        AnimatorOverrideController built = AnimatorOverrideControllerRuntime.BuildMobSkillBodyOverride(
            locomotion, template, clip);

        if (nac != null)
            nac.SwapOverrideController(built);
        else
        {
            if (animator.runtimeAnimatorController is AnimatorOverrideController previous
                && AnimatorOverrideControllerRuntime.IsMarkedDisposable(previous))
                AnimatorOverrideControllerRuntime.ReleaseDisposableRuntimeController(previous);
            animator.runtimeAnimatorController = built;
        }

        return true;
    }

    static AnimatorOverrideController ResolveLocomotionCacheTemplate(
        AnimatorOverrideController current,
        NetworkAnimationController nac)
    {
        if (current == null)
            return null;
        if (!AnimatorOverrideControllerRuntime.IsMobSkillRuntimeController(current)
            && !AnimatorOverrideControllerRuntime.IsMarkedDisposable(current))
            return current;

        if (nac != null && nac.TryGetNpcLocomotionTemplateSource(out AnimatorOverrideController template))
            return template;

        return null;
    }

    static bool TryGetBoundSkillClip(
        AnimatorOverrideController controller,
        AnimationClip templateSlot,
        out AnimationClip clip)
    {
        clip = null;
        if (controller == null || templateSlot == null)
            return false;

        var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>(controller.overridesCount);
        controller.GetOverrides(overrides);
        for (int i = 0; i < overrides.Count; i++)
        {
            if (overrides[i].Key != templateSlot)
                continue;
            clip = overrides[i].Value;
            return clip != null;
        }

        return false;
    }

    static string WeaponSuffix(Entity entity)
    {
        if (entity.Gear != null && !string.IsNullOrEmpty(entity.Gear.WeaponAnim))
            return entity.Gear.WeaponAnim;
        int rhand = entity.Appearance != null ? entity.Appearance.RHand : 0;
        if (rhand <= 0)
            return null;
        CombatStyleProfile style = CombatStyleEntity.ResolveFromItemId(rhand);
        return style.IsResolved ? style.AnimSuffix : null;
    }
}