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

        if (!TryGateSkillFx(owner, castData))
        {
            Destroy(instance.gameObject);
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

        IObjectResolver resolver = App.GameContainer ?? _container;
        if (resolver == null)
            return;

        resolver.InjectGameObject(instance.gameObject);
    }
}
