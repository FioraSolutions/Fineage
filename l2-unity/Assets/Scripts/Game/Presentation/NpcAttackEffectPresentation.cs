using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Plays npcgrp <c>attack_effect</c> when a mob enters combat stance (retail aggro exclamation puff).
/// Anchors via <see cref="NpcgrpAttackEffectPresentationRules.AttachmentPoint"/> / <see cref="L2OverheadAnchor"/>.
/// </summary>
public static class NpcAttackEffectPresentation
{
    static readonly HashSet<string> _missingPrefabLogged = new HashSet<string>();
    static EffectParticle _sharedAggroLifetimeSettings;

    /// <summary>EditMode-only: lifetime settings passed to the last aggro effect <see cref="BaseEffect.Setup"/>.</summary>
    internal static EffectParticle TestAggroLifetimeSettings;

    public static void TryPlayOnEnterCombat(Entity entity)
    {
        if (entity == null || entity.IsDead() || entity is PlayerEntity)
            return;

        int entityId = entity.Identity != null ? entity.Identity.Id : 0;
        if (entityId != 0 && !WorldShortEffectVisibility.ShouldShowOnCaster(entityId))
            return;

        if (!TryResolveAttackEffectClass(entity, out string effectClass))
            return;

        if (!SkillVisualRuntime.TryLoadPrefab(effectClass, out BaseEffect prefab, out string resourcePath))
        {
            LogMissingPrefabOnce(entity, effectClass, resourcePath);
            return;
        }

        if (!NpcDecoAttachment.TryResolve(
                entity,
                NpcDecoAttachPoint.OverHead,
                out Transform parent,
                out Vector3 worldPos))
        {
            Debug.LogError(
                "[NpcAttackEffect] overhead anchor failed objectId=" + entityId +
                " npcId=" + (entity.Identity != null ? entity.Identity.NpcId : 0) +
                " effect=" + effectClass);
            return;
        }

        BaseEffect instance = Object.Instantiate(
            prefab,
            worldPos,
            NpcDecoAttachment.UprightYaw(parent),
            parent);
        instance.transform.localScale = Vector3.one;
        instance.gameObject.name = "NpcAttackEffect_" + effectClass;
        instance.gameObject.SetActive(true);
        instance.BindLifetimeToAuthoredStreams();
        EffectParticle settings = SharedAggroLifetimeSettings();
        TestAggroLifetimeSettings = settings;
        instance.Setup(settings, null, parent);
        instance.Play();
    }

    static EffectParticle SharedAggroLifetimeSettings()
    {
        if (_sharedAggroLifetimeSettings == null)
        {
            _sharedAggroLifetimeSettings = ScriptableObject.CreateInstance<EffectParticle>();
            _sharedAggroLifetimeSettings.defaultLifeTime = 2f;
            _sharedAggroLifetimeSettings.hideTime = 0.5f;
        }

        return _sharedAggroLifetimeSettings;
    }

    static bool TryResolveAttackEffectClass(Entity entity, out string effectClass)
    {
        effectClass = null;
        Npcgrp npcgrp = ResolveNpcgrp(entity);
        if (npcgrp == null)
            return false;

        return NpcgrpAttackEffectPresentationRules.TryParseLineageEffectClass(npcgrp.AttackEffect, out effectClass);
    }

    static Npcgrp ResolveNpcgrp(Entity entity)
    {
        if (entity is MonsterEntity monster && monster.NpcData != null)
            return monster.NpcData.Npcgrp;
        if (entity is NpcEntity npc && npc.NpcData != null)
            return npc.NpcData.Npcgrp;
        return null;
    }

    static void LogMissingPrefabOnce(Entity entity, string effectClass, string resourcePath)
    {
        string key = effectClass + "|" + (resourcePath ?? string.Empty);
        if (!_missingPrefabLogged.Add(key))
            return;

        int npcId = entity?.Identity != null ? entity.Identity.NpcId : 0;
        Debug.LogError(
            "[NpcAttackEffect] missing prefab effect=" + effectClass +
            " npcId=" + npcId +
            (string.IsNullOrEmpty(resourcePath) ? string.Empty : " path=Resources/" + resourcePath));
    }
}