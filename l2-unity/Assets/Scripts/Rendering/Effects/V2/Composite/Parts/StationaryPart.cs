using UnityEngine;
using System;


[System.Serializable]
public sealed class StationaryPart : CompositePart
{
    bool _outlivesForAuthoredCastTail;

    public override bool OutlivesComposite => _outlivesForAuthoredCastTail;

    public override void ConfigurePlayback(
        BaseEffect instance,
        EffectSettings settings,
        MagicCastData castData,
        EffectResolveContext context)
    {
        if (instance == null)
        {
            return;
        }

        float serverHit = castData != null ? Mathf.Max(0f, castData.HitTime) : 0f;
        if (serverHit <= 0f)
        {
            ConfigureLegacyPlayback(instance, settings, castData);
            return;
        }

        if (CastEmitterPlaybackWindow.CastPresentationNeedsAuthoredTail(serverHit, instance))
        {
            _outlivesForAuthoredCastTail = true;
            instance.BindLifetimeToAuthoredStreams();
            ParticleEmitterV2.BindAuthoredTiming(instance);
            return;
        }

        ParticleGroupV2[] groups = instance.GetComponentsInChildren<ParticleGroupV2>(true);
        for (int i = 0; i < groups.Length; i++)
        {
            ParticleGroupV2 group = groups[i];
            if (group == null || group.IsHostOwnedEmission || group.HasFixedDuration)
            {
                continue;
            }

            float window = group.ComputeCastBoundPlaybackWindowSeconds(serverHit);
            group.SetEmissionWindow(window, EmitterStopMode.Drain);
        }
    }

    static void ConfigureLegacyPlayback(BaseEffect instance, EffectSettings settings, MagicCastData castData)
    {
        float window;
        if (settings != null && settings.useConfigLifetime)
        {
            window = ParticleEmitterV2.MaxAuthoredDuration(instance, 0.01f);
        }
        else
        {
            window = EffectCastDurationResolver.Resolve(
                0.01f,
                false,
                settings,
                castData,
                out _,
                out _);
        }

        ParticleEmitterV2.SetEmissionWindow(instance, window, EmitterStopMode.Drain, skipFixedDuration: true);
    }
}