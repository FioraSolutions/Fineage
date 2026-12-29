using System;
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

        if (AnimationDataCache.GetOverrideClip(animator, clip.name) == clip)
            return true;

        AnimatorOverrideController source = animator.runtimeAnimatorController as AnimatorOverrideController;
        if (source == null)
            return false;

        AnimationClip template = CreatureSkillBodyClipResolver.TemplateClipForState(source, animatorStateName);
        if (template == null)
        {
            Debug.LogError(
                "[Skill] creature MobSkillAnimgrp template slot missing npcId=" + entity.Identity.NpcId
                + " seqName=[" + mobSkillSeqName + "] state=[" + animatorStateName + "]"
                + " controller=" + source.name);
            return false;
        }

        AnimatorOverrideController built = AnimatorOverrideControllerRuntime.GetOrBuildNpcLocomotionOverride(
            source,
            CreatureSkillBodyClipResolver.MeshStem(entity),
            WeaponSuffix(entity),
            draft =>
            {
                NpcAnimationClipBinder.PopulateLocomotionOverrides(
                    draft,
                    CreatureSkillBodyClipResolver.MeshStem(entity),
                    WeaponSuffix(entity),
                    source);
                draft[template] = clip;
            });

        if (built == null)
            return false;

        NetworkAnimationController nac = entity.GetComponent<NetworkAnimationController>();
        if (nac != null)
            nac.SwapOverrideController(built);
        else
            animator.runtimeAnimatorController = built;

        return true;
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