using UnityEngine;
using System;


[System.Serializable]
public sealed class StationaryPart : CompositePart
{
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
        ParticleGroupV2[] groups = instance.GetComponentsInChildren<ParticleGroupV2>(true);
        for (int i = 0; i < groups.Length; i++)
        {
            ParticleGroupV2 group = groups[i];
            if (group == null || group.IsHostOwnedEmission)
            {
                continue;
            }

            float window = group.ComputeCastBoundPlaybackWindowSeconds(serverHit);
            group.SetEmissionWindow(window, EmitterStopMode.Drain);
        }
    }
}