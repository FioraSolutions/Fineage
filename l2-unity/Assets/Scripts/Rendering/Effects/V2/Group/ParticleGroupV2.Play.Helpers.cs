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
        _runtimeHostOwnedBind = true;
        if (_runtime != null && _runtime.HasEmissionStarted && !_runtime.HasUnboundedEmissionWindow)
        {
            if (!_runtime.TryApplyHostOwnedEmissionToActiveStream())
            {
                Debug.LogError(
                    "[ParticleGroupV2] Cannot apply host-owned emission to completed or draining stream '"
                    + name + "' on '" + gameObject.name + "'. Spawn a new effect instance instead.");
            }
        }
    }

    public void ClearRuntimeHostOwnedBind()
    {
        _runtimeHostOwnedBind = false;
    }

    public bool RuntimeHostOwnedBindActive => _runtimeHostOwnedBind;

    public bool HasEmissionStarted => _runtime != null && _runtime.HasEmissionStarted;

    public bool HasUnboundedEmissionWindow => _runtime != null && _runtime.HasUnboundedEmissionWindow;

    /// <summary>
    /// Host-owned flight trail: the host lives longer than the UC lifetime, so dead slots are
    /// recycled for the whole trip (NSkillProjectile _fl/_ra/_pr, home-flight core).
    /// </summary>
    public void BindHostOwnedSlotRecycle()
    {
        _runtimeHostOwnedBind = true;
        _hostOwnedSlotsRecycle = true;
    }

    public void BindAuthoredTiming()
    {
        _forceAuthoredTiming = true;
        _hasExternalEmissionWindow = false;
        _lifetimePolicy = ParticleLifetimePolicy.Authored;
        _emissionWindow = Mathf.Max(0.01f, ResolveAuthoredEmissionDurationSeconds());
    }

    /// <summary>
    /// Re-captures serialized UC emission fields into the live stream (e.g. weapon enchant level changed).
    /// </summary>
    public void RebindAuthoringEmission()
    {
        if (_runtime == null)
            return;
        _runtime.Bind(CaptureAuthoring());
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

    public bool IsHostOwnedEmission => _hostOwnedAtPrefab || _runtimeHostOwnedBind;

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

        if (_hasFixedDuration)
        {
            float delay = Mathf.Max(0f, _startDelay);
            return delay
                   + ResolveAuthoredEmissionDurationSeconds()
                   + ReadAuthoredParticleLifeSeconds();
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
}
