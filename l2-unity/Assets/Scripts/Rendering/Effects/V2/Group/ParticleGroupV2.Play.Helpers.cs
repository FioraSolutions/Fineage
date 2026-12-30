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

    /// <summary>Cast-bound emission window for this group (#3052 shared policy).</summary>
    public float ComputeCastBoundPlaybackWindowSeconds(float serverHitSeconds)
    {
        if (_hostOwnedEmission)
        {
            return ResolveAuthoredEmissionDurationSeconds();
        }

        L2EffectUcEmissionDuration.EmitterTiming timing = L2EffectUcEmissionDuration.FromParticleGroupV2(
            _startDelay,
            _maxCount,
            _countPerSecond,
            _automaticInitialSpawning,
            _respawnDeadParticles,
            _duration);
        return CastEmitterPlaybackWindow.ResolveEmitterPlaybackWindowSeconds(serverHitSeconds, in timing);
    }
}
