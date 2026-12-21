using System;
using UnityEngine;

/// <summary>
/// Mobius random-idle <c>SocialAction</c> on attackables uses each template's authored
/// <c>social01</c> clip (Mobius <c>Attackable.hasRandomAnimation</c> / retail AnimTween social01),
/// not the per-gesture player catalog. Pawns without a wired monster social clip keep the template
/// placeholder and skip playback without logging — missing roster/controller state remains fail-loud.
/// </summary>
public static class CreatureSocialAnimApply
{
    public const string MonsterSocialTemplateSlotClipName =
        InterludeSocialAnimationCatalog.MonsterSocialPlaceholderClipName;

    public static bool ShouldPlayCreatureSocial(Entity entity, Animator animator)
    {
        if (entity == null || animator == null)
            return false;

        if (entity is MonsterEntity)
            return HasAuthoredMonsterSocialClip(animator);

        return true;
    }

    /// <summary>
    /// True when the animator override (or bare template) exposes a real Interlude social clip,
    /// not the Monster_Basic template placeholder.
    /// </summary>
    public static bool HasAuthoredMonsterSocialClip(Animator animator)
    {
        AnimationClip effective = ResolveEffectiveSocialClip(animator);
        if (effective == null)
            return false;

        if (effective.name.IndexOf("placeholder", StringComparison.OrdinalIgnoreCase) >= 0)
            return false;

        return FullBodySocialAnimationClassification.IsClipName(effective.name);
    }

    public static AnimationClip ResolveEffectiveSocialClip(Animator animator)
    {
        if (animator == null || animator.runtimeAnimatorController == null)
            return null;

        AnimationClip fromSlot = AnimationDataCache.GetOverrideClip(animator, MonsterSocialTemplateSlotClipName);
        if (fromSlot != null)
            return fromSlot;

        AnimationClip[] clips = animator.runtimeAnimatorController.animationClips;
        if (clips == null)
            return null;

        for (int i = 0; i < clips.Length; i++)
        {
            AnimationClip clip = clips[i];
            if (clip == null)
                continue;
            if (string.Equals(clip.name, MonsterSocialTemplateSlotClipName, StringComparison.OrdinalIgnoreCase))
                return clip;
        }

        return null;
    }
}