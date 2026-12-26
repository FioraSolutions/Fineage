using System;
using UnityEngine;

/// <summary>
/// Shared UC → emission-window duration for L2 particle emitters (#2941).
/// Manual spawning (<c>AutomaticInitialSpawning == false</c>) drains a finite
/// <c>MaxParticles</c> pool at <c>InitialParticlesPerSecond</c>; automatic spawning
/// ignores IPS for the emission window and uses lifetime + delay instead.
/// </summary>
public static class L2EffectUcEmissionDuration
{
    /// <summary>Matches <see cref="L2EffectGeneratorPrefabBuilder"/> burst threshold.</summary>
    public const float BurstRateThreshold = 100f;

    public struct EmitterTiming
    {
        public float LifetimeSeconds;
        public float InitialDelaySeconds;
        public int MaxParticles;
        public int InitialParticlesPerSecond;
        public bool HasInitialParticlesPerSecond;
        /// <summary>UE2 <c>ParticleEmitter</c> default when omitted from UC.</summary>
        public bool AutomaticInitialSpawning;
        public bool RespawnDeadParticles;
    }

    public static EmitterTiming FromParticleGroupV2(
        float startDelay,
        int maxCount,
        int countPerSecond,
        bool automaticInitialSpawning,
        bool respawnDeadParticles,
        float bakedDurationSeconds)
    {
        return new EmitterTiming
        {
            LifetimeSeconds = Mathf.Max(0f, bakedDurationSeconds - startDelay),
            InitialDelaySeconds = startDelay,
            MaxParticles = maxCount,
            InitialParticlesPerSecond = countPerSecond,
            HasInitialParticlesPerSecond = countPerSecond > 0,
            AutomaticInitialSpawning = automaticInitialSpawning,
            RespawnDeadParticles = respawnDeadParticles,
        };
    }

    public static float ComputeEmissionDurationSeconds(in EmitterTiming timing)
    {
        float delay = Mathf.Max(0f, timing.InitialDelaySeconds);

        if (UsesManualRateEmissionWindow(in timing))
        {
            float spawnSpan = timing.MaxParticles / (float)timing.InitialParticlesPerSecond;
            return delay + spawnSpan;
        }

        float life = Mathf.Max(0f, timing.LifetimeSeconds);
        return delay + life;
    }

    public static bool UsesManualRateEmissionWindow(in EmitterTiming timing)
    {
        if (timing.AutomaticInitialSpawning)
        {
            return false;
        }

        if (!timing.HasInitialParticlesPerSecond ||
            timing.InitialParticlesPerSecond <= 0 ||
            timing.MaxParticles <= 0 ||
            timing.RespawnDeadParticles)
        {
            return false;
        }

        return timing.InitialParticlesPerSecond < BurstRateThreshold;
    }

#if UNITY_EDITOR
    public static float ComputeFromUcEmitter(UcEmitterDefinition emitter)
    {
        if (emitter == null)
        {
            throw new ArgumentNullException(nameof(emitter));
        }

        emitter.ResolveLifetimeRange(out float lifetimeMin, out float lifetimeMax);
        float delay = emitter.HasInitialDelayRange
            ? Mathf.Max(emitter.InitialDelayMin, emitter.InitialDelayMax)
            : 0f;

        var timing = new EmitterTiming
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

        return ComputeEmissionDurationSeconds(in timing);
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
#endif
}