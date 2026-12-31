using UnityEngine;

/// <summary>
/// Shared cast-bound playback for skill VFX (#3052). Extends per-emitter emission only when server
/// <see cref="MagicCastData.HitTime"/> is shorter than the authored delay + time to the first particle.
/// Presentation lifetime includes particle drain after emission stops. Does not scale start delays.
/// </summary>
public static class CastEmitterPlaybackWindow
{
    const float MinWindowSeconds = 0.01f;

    /// <summary>
    /// Emission stops at max(server hit, startDelay + timeForFirstParticles). Unchanged when server hit already exceeds that.
    /// </summary>
    public static float ResolveEmitterEmissionStopSeconds(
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

    /// <summary>Alias used by tests and call sites that name the emission stop window.</summary>
    public static float ResolveEmitterPlaybackWindowSeconds(
        float serverHitSeconds,
        in L2EffectUcEmissionDuration.EmitterTiming timing) =>
        ResolveEmitterEmissionStopSeconds(serverHitSeconds, in timing);

    /// <summary>Total presentation from cast start: emission stop + authored particle lifetime (drain after hit).</summary>
    public static float ResolveEmitterPresentationSeconds(
        float serverHitSeconds,
        in L2EffectUcEmissionDuration.EmitterTiming timing,
        float authoredParticleLifeSeconds)
    {
        float emissionStop = ResolveEmitterEmissionStopSeconds(serverHitSeconds, in timing);
        float particleLife = Mathf.Max(MinWindowSeconds, authoredParticleLifeSeconds);
        return emissionStop + particleLife;
    }

    /// <summary>
    /// Composite / settings lifetime: largest per-emitter presentation on the prefab, or server hit when no emitters apply.
    /// </summary>
    public static float ResolveCompositePresentationSeconds(float serverHitSeconds, float maxEmitterPresentationSeconds)
    {
        if (serverHitSeconds <= 0f)
        {
            return maxEmitterPresentationSeconds > 0f ? maxEmitterPresentationSeconds : 0f;
        }

        if (maxEmitterPresentationSeconds <= 0f)
        {
            return serverHitSeconds;
        }

        return Mathf.Max(serverHitSeconds, maxEmitterPresentationSeconds);
    }

    public static bool PresentationExtendsPastServerHit(float serverHitSeconds, float presentationSeconds)
    {
        if (serverHitSeconds <= 0f || presentationSeconds <= 0f)
        {
            return false;
        }

        return presentationSeconds > serverHitSeconds + 1e-4f;
    }

    /// <summary>Max per-emitter presentation (emission + particle drain) across a prefab root.</summary>
    public static float MaxCastPresentationSeconds(float serverHitSeconds, Component prefabRoot)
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
            if (group == null || group.IsHostOwnedEmission || group.HasFixedDuration)
            {
                continue;
            }

            maxEnd = Mathf.Max(maxEnd, group.ComputeCastPresentationSeconds(serverHitSeconds));
        }

        return maxEnd;
    }

    /// <summary>Backward-compatible name for presentation seconds across emitters.</summary>
    public static float MaxCastBoundEmitterWindowSeconds(float serverHitSeconds, Component prefabRoot) =>
        MaxCastPresentationSeconds(serverHitSeconds, prefabRoot);

    /// <summary>
    /// Longest authored cast timeline on a prefab, including <see cref="ParticleGroupV2.HasFixedDuration"/>
    /// emitters excluded from <see cref="MaxCastPresentationSeconds"/> (#3057).
    /// </summary>
    public static float MaxAuthoredCastPresentationSeconds(Component prefabRoot)
    {
        if (prefabRoot == null)
        {
            Debug.LogError("[CastEmitterPlayback] MaxAuthoredCastPresentationSeconds: prefabRoot is null");
            return 0f;
        }

        float maxEnd = 0f;
        bool sawEmitter = false;
        ParticleGroupV2[] groups = prefabRoot.GetComponentsInChildren<ParticleGroupV2>(true);
        for (int i = 0; i < groups.Length; i++)
        {
            ParticleGroupV2 group = groups[i];
            if (group == null || group.IsHostOwnedEmission)
            {
                continue;
            }

            sawEmitter = true;
            maxEnd = Mathf.Max(maxEnd, group.ComputeAuthoredCastPresentationEndSeconds());
        }

        if (!sawEmitter)
        {
            Debug.LogError(
                "[CastEmitterPlayback] MaxAuthoredCastPresentationSeconds: prefab '" +
                prefabRoot.name + "' has no ParticleGroupV2 emitters");
        }

        return maxEnd;
    }

    /// <summary>
    /// True when UC-authored cast FX (e.g. bard *_ta fixed-duration sword) must outlive the #3052 cast-bound window.
    /// </summary>
    public static bool CastPresentationNeedsAuthoredTail(float serverHitSeconds, Component prefabRoot)
    {
        if (prefabRoot == null || serverHitSeconds <= 0f)
        {
            return false;
        }

        float authoredEnd = MaxAuthoredCastPresentationSeconds(prefabRoot);
        float castBoundPresentation = MaxCastPresentationSeconds(serverHitSeconds, prefabRoot);
        if (authoredEnd <= serverHitSeconds + 1e-4f || authoredEnd <= castBoundPresentation + 1e-4f)
        {
            return false;
        }

        // #3052 cast-bound emitters already extend past the server hit (Aura Flare casting burn_ca).
        // Authored tail is only for prefabs whose long UC timeline lives in fixed-duration groups (#3057).
        if (castBoundPresentation > serverHitSeconds + 1e-4f)
        {
            return false;
        }

        return true;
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