using UnityEngine;

/// <summary>
/// Shared cast-bound playback window for skill VFX (#3052). Extends per-emitter emission only when server
/// <see cref="MagicCastData.HitTime"/> is shorter than the authored delay + time to the first particle.
/// Does not scale start delays and does not apply the hitTime=0 presentation hold (3000 ms).
/// </summary>
public static class CastEmitterPlaybackWindow
{
    const float MinWindowSeconds = 0.01f;

    /// <summary>
    /// Per emitter: max(server hit, startDelay + timeForFirstParticles). Unchanged when server hit already exceeds that.
    /// </summary>
    public static float ResolveEmitterPlaybackWindowSeconds(
        float serverHitSeconds,
        in L2EffectUcEmissionDuration.EmitterTiming timing)
    {
        float delay = Mathf.Max(0f, timing.InitialDelaySeconds);
        float firstAt = delay + TimeForFirstParticleSeconds(in timing);
        float minimumEnd = firstAt;
        if (serverHitSeconds <= 0f)
        {
            return Mathf.Max(MinWindowSeconds, minimumEnd);
        }

        return Mathf.Max(serverHitSeconds, minimumEnd);
    }

    /// <summary>
    /// Composite / settings lifetime: max(server hit, largest per-emitter minimum end on the prefab).
    /// </summary>
    public static float ResolveCompositePresentationSeconds(float serverHitSeconds, float maxEmitterMinimumEndSeconds)
    {
        if (serverHitSeconds <= 0f)
        {
            return maxEmitterMinimumEndSeconds > 0f ? maxEmitterMinimumEndSeconds : 0f;
        }

        if (maxEmitterMinimumEndSeconds <= 0f)
        {
            return serverHitSeconds;
        }

        return Mathf.Max(serverHitSeconds, maxEmitterMinimumEndSeconds);
    }

    public static bool PresentationExtendsPastServerHit(float serverHitSeconds, float presentationSeconds)
    {
        if (serverHitSeconds <= 0f || presentationSeconds <= 0f)
        {
            return false;
        }

        return presentationSeconds > serverHitSeconds + 1e-4f;
    }

    /// <summary>Max per-emitter cast-bound playback window across all groups on a prefab root.</summary>
    public static float MaxCastBoundEmitterWindowSeconds(float serverHitSeconds, Component prefabRoot)
    {
        if (prefabRoot == null)
        {
            return 0f;
        }

        float maxEnd = 0f;
        ParticleGroupV2[] groups = prefabRoot.GetComponentsInChildren<ParticleGroupV2>(true);
        for (int i = 0; i < groups.Length; i++)
        {
            ParticleGroupV2 group = groups[i];
            if (group == null || group.IsHostOwnedEmission)
            {
                continue;
            }

            maxEnd = Mathf.Max(maxEnd, group.ComputeCastBoundPlaybackWindowSeconds(serverHitSeconds));
        }

        return maxEnd;
    }

    static float TimeForFirstParticleSeconds(in L2EffectUcEmissionDuration.EmitterTiming timing)
    {
        if (L2EffectUcEmissionDuration.UsesManualRateEmissionWindow(in timing))
        {
            return 1f / timing.InitialParticlesPerSecond;
        }

        return MinWindowSeconds;
    }
}