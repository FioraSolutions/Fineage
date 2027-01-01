using UnityEngine;
using System.Collections.Generic;

public partial class ParticleGroupV2
{
    public override void PlayPart()
    {
        if (!isActiveAndEnabled)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Debug.LogWarning(
                // "[ParticleGroupV2] Play SKIP inactive '" + name +
                // "' path=" + GetHierarchyPath() +
                // " goActive=" + gameObject.activeInHierarchy +
                // " enabled=" + enabled);
#endif
            return;
        }

        ParticleStreamRuntime runtime = EnsureRuntime();
        ParticleGroupAuthoring authoring = CaptureAuthoring();
        float authoredEmissionDuration = ResolveAuthoredEmissionDurationSeconds();
        float authoredLife = L2FxAdjustParticleLife.ReadAuthoredMaxLife(
            ResolveSlotRenderer(),
            authoredEmissionDuration);
        float particleLife = authoredLife;
        if (authoring.stretchParticleLifeToWindow &&
            _emissionWindow > authoredLife + 1e-4f)
        {
            particleLife = _emissionWindow;
            _lifetimePolicy = ParticleLifetimePolicy.StretchParticleLifetimeToCast;
        }

        authoring.authoredParticleLife = authoredLife;
        authoring.targetParticleLife = particleLife;
        runtime.Bind(authoring);
        runtime.DebugName = name;
        runtime.SetVisible(_streamVisible);
        float now = Now();
        bool hostOwned = IsHostOwnedEmission;
        BaseEffect ownerEffect = _owner != null ? _owner : GetComponentInParent<BaseEffect>();
        if (ownerEffect != null && ownerEffect.IsLifetimeOwnedByHost && runtime.IsComplete)
        {
            Debug.LogError(
                "[ParticleGroupV2] Refusing PlayPart on completed host-lived stream '" + name
                + "'; spawn a new AVE GameObject instead of replaying this one.");
            return;
        }

        if (ownerEffect != null && ownerEffect.IsLifetimeOwnedByHost && !hostOwned)
        {
            Debug.LogError(
                "[ParticleGroupV2] PlayPart on '" + name + "' before host-owned bind on '" + ownerEffect.name
                + "'. BindLifetimeToHost must run (on an inactive instance) before the first Play/Start.");
        }

        float emitWindow = hostOwned
            ? float.PositiveInfinity
            : Mathf.Max(_emissionWindow, particleLife);
        runtime.Start(now, emitWindow, particleLife);
        if (WindOrbTrace.Matches(this))
        {
            _windFlightTrace = true;
            _windCaster = WindOrbTrace.Caster(this);
            _windPlayAt = Time.time;
            _windTraceStage = 0;
            Debug.Log(
                "[WINDORB] play caster=" + _windCaster +
                " emitter=" + name +
                " warmup=" + _relativeWarmupTime.ToString("0.###") +
                " authored=" + authoredLife.ToString("0.###") +
                " particleLife=" + particleLife.ToString("0.###") +
                " window=" + _emissionWindow.ToString("0.###") +
                " emitWindow=" + (float.IsInfinity(emitWindow) ? "inf" : emitWindow.ToString("0.###")) +
                " respawn=" + authoring.respawnDeadParticles +
                " max=" + _maxCount +
                " cps=" + _countPerSecond.ToString("0.###") +
                " gpu=" + runtime.IsGpuDraw +
                " slots=" + runtime.SlotCount +
                " visible=" + _streamVisible +
                " hostOwned=" + hostOwned);
        }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        _loggedHiddenTick = false;
        int slotCount = runtime.SlotCount;
        float warmupFrac = Mathf.Max(0f, _relativeWarmupTime);
        // Debug.Log(
            // "[ParticleGroupV2] Play START '" + name +
            // "' path=" + GetHierarchyPath() +
            // " visible=" + _streamVisible +
            // " gpu=" + runtime.IsGpuDraw +
            // " slots=" + slotCount +
            // " cps=" + _countPerSecond +
            // " max=" + _maxCount +
            // " burst=" + _isBurstSpawning +
            // " hasFixedDuration=" + _hasFixedDuration +
            // " externalWindow=" + _hasExternalEmissionWindow +
            // " instantKill=" + _instantKillAtCastEnd +
            // " window=" + _emissionWindow.ToString("0.###") +
            // " duration=" + _duration.ToString("0.###") +
            // " shaderLife=" + particleLife.ToString("0.###") +
            // " authoredLife=" + authoredLife.ToString("0.###") +
            // " stretch=" + authoring.stretchParticleLifeToWindow +
            // " respawn=" + authoring.respawnDeadParticles +
            // " warmupFrac=" + warmupFrac.ToString("0.###") +
            // " warmupTicks=" + _warmupTicksPerSecond.ToString("0.###") +
            // " now=" + now.ToString("0.###"));
        if (_compareLogEnabled)
        {
            // ParticleGroupV2CompareLog.WritePlay(
                // this,
                // authoring,
                // runtime.GpuMaterials != null && runtime.GpuMaterials.Length > 0
                    // ? runtime.GpuMaterials[0]
                    // : ResolveSlotRenderer() != null
                        // ? ResolveSlotRenderer().sharedMaterial
                        // : null);
        }

        // if (NpcDeco2911Trace.Matches(name))
        {
            // NpcDeco2911Trace.Log(
                // "PlayPart hostOwned=" + _hostOwnedEmission +
                // " streamVisible=" + _streamVisible +
                // " gpuAfterStart=" + runtime.IsGpuDraw +
                // " spawnedTotal=" + runtime.SpawnedTotal);
            // NpcDeco2911Trace.DumpGroup(this);
        }
#endif
    }

    public override void StopPart()
    {
        if (_runtime == null)
        {
            return;
        }

        _runtime.Stop(_runtime.InstantKillAtCastEnd ? EmitterStopMode.Kill : EmitterStopMode.Drain);
    }

    public override void Setup(EffectSettings settings, MagicCastData castData)
    {
        _settings = settings;
        _castData = castData;
        ResolveEmissionWindow(settings, castData);
        EnsureRuntime().Bind(CaptureAuthoring());
    }

    public ParticleGroupAuthoring CaptureAuthoring()
    {
        return new ParticleGroupAuthoring
        {
            particles = _particles,
            startDelay = _startDelay,
            countPerSecond = _countPerSecond,
            maxCount = _maxCount,
            cloneToMaxCount = _cloneParticlesToMaxCount,
            cloneLimit = _cloneParticleLimit,
            useGpuInstancing = _useGpuInstancing,
            coordinateSystem = _coordinateSystem,
            isBurstSpawning = _isBurstSpawning,
            relativeWarmupTime = _relativeWarmupTime,
            warmupTicksPerSecond = _warmupTicksPerSecond,
            duration = ResolveAuthoredEmissionDurationSeconds(),
            hasFixedDuration = _hasFixedDuration || _forceAuthoredTiming,
            instantKillAtCastEnd = _instantKillAtCastEnd,
            // UC RespawnDeadParticles. Cast-window parts recycle only inside their window
            // (fixed-duration bursts never respawn). Host-owned parts have no window:
            //   - host lifetime bound by BaseEffect.BindLifetimeToHost (quest arrow, click
            //     locator, world emitters, NPC deco) keeps the authored UC value, so a looping
            //     emitter loops and a one-shot burst plays once;
            //   - flight trails recycle slots explicitly, because their 0.01s authored
            //     lifetime would otherwise die after MaxParticles.
            respawnDeadParticles = IsHostOwnedEmission
                ? EmitterLifetimePolicy.RespawnsInHostOwnedEmission(
                    _respawnDeadParticles, _hostOwnedAtPrefab, _hostOwnedSlotsRecycle)
                : (!_forceAuthoredTiming &&
                   EmitterLifetimePolicy.RespawnsInCastWindow(_hasFixedDuration, _respawnDeadParticles)),
            hostOwnedEmission = IsHostOwnedEmission,
            stretchParticleLifeToWindow =
                !_forceAuthoredTiming && _stretchParticleLifeToWindow,
            usesManualRateEmissionWindow = L2EffectUcEmissionDuration.UsesManualRateEmissionWindow(
                L2EffectUcEmissionDuration.FromParticleGroupV2(
                    _startDelay,
                    _maxCount,
                    _countPerSecond,
                    _automaticInitialSpawning,
                    _respawnDeadParticles,
                    _duration))
        };
    }
}
