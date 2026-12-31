using UnityEngine;
using System.Collections.Generic;

public partial class ParticleGroupV2
{
    /// <summary>
    /// Host lifetime, no authored-window drain: emit until the host stops or destroys the GO.
    /// Keeps the authored UC RespawnDeadParticles, so a one-shot burst stays one-shot.
    /// </summary>
    public void BindHostOwnedEmission()
    {
        _hostOwnedEmission = true;
    }

    /// <summary>
    /// Host-owned flight trail: the host lives longer than the UC lifetime, so dead slots are
    /// recycled for the whole trip (NSkillProjectile _fl/_ra/_pr, home-flight core).
    /// </summary>
    public void BindHostOwnedSlotRecycle()
    {
        _hostOwnedEmission = true;
        _hostOwnedSlotsRecycle = true;
    }

    public void BindAuthoredTiming()
    {
        _forceAuthoredTiming = true;
        _hasExternalEmissionWindow = false;
        _lifetimePolicy = ParticleLifetimePolicy.Authored;
        _emissionWindow = Mathf.Max(0.01f, ResolveAuthoredEmissionDurationSeconds());
    }

    public void SetStreamVisible(bool visible)
    {
        _streamVisible = visible;
        _runtime?.SetVisible(visible);
    }

    public void SetEmissionWindow(float windowSeconds, EmitterStopMode stopMode)
    {
        _hasExternalEmissionWindow = true;
        _emissionWindow = Mathf.Max(0.01f, windowSeconds);
        _instantKillAtCastEnd = stopMode == EmitterStopMode.Kill;
        _lifetimePolicy = ParticleLifetimePolicy.EmissionWindowFromCast;
    }

    public bool IsHostOwnedEmission => _hostOwnedEmission;

    /// <summary>Cast-bound emission stop for this group (#3052 shared policy).</summary>
    public float ComputeCastBoundPlaybackWindowSeconds(float serverHitSeconds)
    {
        if (_hostOwnedEmission)
        {
            return ResolveAuthoredEmissionDurationSeconds();
        }

        L2EffectUcEmissionDuration.EmitterTiming timing = BuildEmitterTiming();
        return CastEmitterPlaybackWindow.ResolveEmitterPlaybackWindowSeconds(serverHitSeconds, in timing);
    }

    /// <summary>Emission stop plus authored particle lifetime (post-hit drain).</summary>
    public float ComputeCastPresentationSeconds(float serverHitSeconds)
    {
        if (_hostOwnedEmission)
        {
            float authored = ResolveAuthoredEmissionDurationSeconds();
            float life = ReadAuthoredParticleLifeSeconds();
            return authored + life;
        }

        L2EffectUcEmissionDuration.EmitterTiming timing = BuildEmitterTiming();
        float emission = CastEmitterPlaybackWindow.ResolveEmitterPresentationSeconds(
            serverHitSeconds,
            in timing,
            ReadAuthoredParticleLifeSeconds());
        return emission;
    }

    L2EffectUcEmissionDuration.EmitterTiming BuildEmitterTiming() =>
        L2EffectUcEmissionDuration.FromParticleGroupV2(
            _startDelay,
            _maxCount,
            _countPerSecond,
            _automaticInitialSpawning,
            _respawnDeadParticles,
            _duration);

    /// <summary>
    /// Shader particle fade for post-hit drain. Ignores lifetimes stretched to the UC manual emission span.
    /// </summary>
    float ReadAuthoredParticleLifeSeconds()
    {
        const float ShaderLifetimeFallback = 0.5f;
        float shaderMax = L2FxAdjustParticleLife.ReadAuthoredMaxLife(ResolveSlotRenderer(), ShaderLifetimeFallback);
        float manualSpan = ResolveAuthoredEmissionDurationSeconds();
        if (shaderMax >= manualSpan - 0.05f)
        {
            return ShaderLifetimeFallback;
        }

        return shaderMax;
    }

    /// <summary>
    /// UC timeline end for this emitter from effect start (delay + life span), including fixed-duration
    /// burst emitters that cast-bound windows skip (#3057).
    /// </summary>
    public float ComputeAuthoredCastPresentationEndSeconds()
    {
        if (_hostOwnedEmission)
        {
            return 0f;
        }

        float delay = Mathf.Max(0f, _startDelay);
        float particleEnd = delay + ReadAuthoredParticleLifeSeconds();
        float emissionEnd = ResolveAuthoredEmissionDurationSeconds();
        return Mathf.Max(emissionEnd, particleEnd);
    }
}
