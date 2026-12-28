using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;
using VContainer.Unity;

public partial class EffectManager
{
    /// <summary>
    /// Plays a composite built by the skill-visual resolver for this cast.
    /// </summary>
    public void PlayResolvedVisual(BaseEffect instance, EffectSettings settings, MagicCastData castData, Transform owner)
    {
        if (instance == null || owner == null)
        {
            Debug.LogError(
                "[SkillVisual] PlayResolvedVisual abort instance=" + (instance != null) +
                " owner=" + (owner != null));
            return;
        }

        int casterId = ResolveCasterEntityId(owner);
        int targetId = castData != null ? castData.TargetObjectId : 0;
        if (!WorldShortEffectVisibility.ShouldShowCastOrProjectile(casterId, targetId))
        {
            instance.gameObject.SetActive(false);
            return;
        }

        if (!TryGateSkillFx(owner, castData))
        {
            instance.gameObject.SetActive(false);
            return;
        }

        InjectSpawned(instance);
        instance.gameObject.SetActive(true);
        instance.Setup(settings, castData, owner);
        instance.Play();
        TrackFxBudget(instance.gameObject, owner, castData);
    }

    void InjectSpawned(BaseEffect instance)
    {
        if (instance == null)
            return;

        if (App.GameContainer == null)
            return;

        App.GameContainer.InjectGameObject(instance.gameObject);
    }
}
