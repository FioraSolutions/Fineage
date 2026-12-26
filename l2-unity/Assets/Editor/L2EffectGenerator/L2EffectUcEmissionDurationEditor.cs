#if UNITY_EDITOR
using System;
using UnityEngine;

/// <summary>
/// Maps parsed UC emitters to <see cref="L2EffectUcEmissionDuration"/> (editor bake / tests).
/// </summary>
public static class L2EffectUcEmissionDurationEditor
{
    public static L2EffectUcEmissionDuration.EmitterTiming ToEmitterTiming(UcEmitterDefinition emitter)
    {
        if (emitter == null)
        {
            throw new ArgumentNullException(nameof(emitter));
        }

        emitter.ResolveLifetimeRange(out float lifetimeMin, out float lifetimeMax);
        float delay = emitter.HasInitialDelayRange
            ? Mathf.Max(emitter.InitialDelayMin, emitter.InitialDelayMax)
            : 0f;

        return new L2EffectUcEmissionDuration.EmitterTiming
        {
            LifetimeSeconds = Mathf.Max(lifetimeMin, lifetimeMax),
            InitialDelaySeconds = delay,
            MaxParticles = emitter.MaxParticles,
            InitialParticlesPerSecond = emitter.InitialParticlesPerSecond,
            HasInitialParticlesPerSecond = emitter.HasInitialParticlesPerSecond,
            AutomaticInitialSpawning = emitter.HasAutomaticInitialSpawning
                ? emitter.AutomaticInitialSpawning
                : true,
            RespawnDeadParticles = emitter.RespawnDeadParticles,
        };
    }

    public static float ComputeFromUcEmitter(UcEmitterDefinition emitter)
    {
        var timing = ToEmitterTiming(emitter);
        return L2EffectUcEmissionDuration.ComputeEmissionDurationSeconds(in timing);
    }

    public static float ComputeLegacyLifetimePlusDelay(UcEmitterDefinition emitter)
    {
        if (emitter == null)
        {
            return 0f;
        }

        emitter.ResolveLifetimeRange(out float lifetimeMin, out float lifetimeMax);
        float delay = emitter.HasInitialDelayRange
            ? Mathf.Max(emitter.InitialDelayMin, emitter.InitialDelayMax)
            : 0f;
        return Mathf.Max(lifetimeMin, lifetimeMax) + delay;
    }
}
#endif