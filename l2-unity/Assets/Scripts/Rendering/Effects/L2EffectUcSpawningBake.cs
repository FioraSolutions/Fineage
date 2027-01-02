using UnityEngine;

/// <summary>
/// UC → baked <see cref="ParticleGroupV2"/> spawn flags (#2906).
/// When <c>AutomaticInitialSpawning</c> is true, UE2 spreads <c>MaxParticles</c> across one
/// lifetime at a rate of <c>MaxParticles / LifetimeMax</c> (not a one-frame burst at authored IPS).
/// </summary>
public static class L2EffectUcSpawningBake
{
    public static bool ResolveAutomaticInitialSpawning(bool hasFlag, bool value) =>
        hasFlag ? value : true;

    public static bool ResolveIsBurstSpawning(
        bool hasInitialParticlesPerSecond,
        float initialParticlesPerSecond,
        bool automaticInitialSpawning)
    {
        if (!hasInitialParticlesPerSecond ||
            initialParticlesPerSecond < L2EffectUcEmissionDuration.BurstRateThreshold)
        {
            return false;
        }

        return !automaticInitialSpawning;
    }

    /// <summary>
    /// Baked emission rate for the prefab (not recomputed at runtime from AIS default).
    /// </summary>
    public static float ResolveBakedCountPerSecond(
        bool hasInitialParticlesPerSecond,
        float initialParticlesPerSecond,
        bool automaticInitialSpawning,
        int maxParticles,
        float lifetimeMaxSeconds)
    {
        if (automaticInitialSpawning &&
            maxParticles > 1 &&
            lifetimeMaxSeconds > 0f)
        {
            return maxParticles / lifetimeMaxSeconds;
        }

        if (hasInitialParticlesPerSecond && initialParticlesPerSecond > 0f)
        {
            return initialParticlesPerSecond;
        }

        return 0f;
    }
}