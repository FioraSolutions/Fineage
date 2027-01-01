using System.Collections.Generic;
using UnityEngine;

public sealed partial class EntityAbnormalVisuals : MonoBehaviour
{
    void Awake()
    {
        _entity = GetComponent<Entity>() ?? GetComponentInParent<Entity>();
    }

#if UNITY_EDITOR
    float _editModeAveSimLastRealtime = -1f;
#endif

    void LateUpdate()
    {
        if (Application.isPlaying)
        {
            SyncNow();
            Tick(Time.deltaTime);
            return;
        }

#if UNITY_EDITOR
        // ExecuteAlways: ParticleGroupV2.Update does not run in Edit Mode. Drive AVE particle sim with
        // the same clock as EffectPart.Now() so [UnityTest] runs without per-test manual TickAt.
        if (_activeFx.Count == 0 || !isActiveAndEnabled)
        {
            return;
        }

        SyncNow();
        float now = Time.realtimeSinceStartup;
        if (_editModeAveSimLastRealtime < 0f)
        {
            _editModeAveSimLastRealtime = now - 0.05f;
        }

        float dt = Mathf.Max(0f, now - _editModeAveSimLastRealtime);
        _editModeAveSimLastRealtime = now;
        Tick(dt);
        AdvanceActiveFxParticleSimulation(now);
#endif
    }

    /// <summary>
    /// Advances periodic burst timers (e.g. 3.0 s Poison/Bleeding bursts) by <paramref name="dt"/> seconds.
    /// Driven by <see cref="LateUpdate"/> at runtime and callable directly from EditMode tests.
    /// </summary>
    public void Tick(float dt)
    {
        if (dt > 0f && IsAliasAttachmentUnresolved())
        {
            _unresolvedAliasRescanTimer += dt;
            if (!Application.isPlaying || _unresolvedAliasRescanTimer >= UnresolvedAliasRescanIntervalSeconds)
            {
                _unresolvedAliasRescanTimer = 0f;
                if (TryRescanUnresolvedAlias(0f, force: true))
                    ReattachAllActiveFx();
            }
        }

        if (_activeFx.Count == 0)
            return;

        if (dt > 0f)
            AdvanceEmitterRotations(dt);
        RefreshAllActiveFxTransforms();
        if (dt <= 0f)
            return;

        _tickKeysScratch.Clear();
        foreach (AbnormalAveFlags key in _activeFx.Keys)
            _tickKeysScratch.Add(key);

        for (int i = 0; i < _tickKeysScratch.Count; i++)
        {
            AbnormalAveFlags flag = _tickKeysScratch[i];
            if (!_activeFx.TryGetValue(flag, out ActiveFxEntry entry))
                continue;
            if (!AbnormalVisualCatalog.IsTimedReplay(entry.Descriptor.Playback))
                continue;

            float interval = entry.Descriptor.PeriodicIntervalSeconds > 0.0001f
                ? entry.Descriptor.PeriodicIntervalSeconds
                : AbnormalVisualCatalog.DefaultPeriodicBurstIntervalSeconds;

            entry.PeriodicTimer += dt;
            if (entry.PeriodicTimer >= interval)
            {
                // AutoResetLoop (UE2 AutoReset=True): at the moment the interval is crossed, restart only
                // once the previous cycle's particles died, so the replay follows the authored particle
                // lifetime rather than cutting live particles. Hold the timer at the interval meanwhile.
                if (entry.Descriptor.Playback == AbnormalVisualPlayback.AutoResetLoop &&
                    CountLiveParticles(entry) > 0)
                {
                    entry.PeriodicTimer = interval;
                    continue;
                }

                // Clamp against large frame hitches: fire once and keep phase remainder.
                entry.PeriodicTimer %= interval;
                TriggerBurst(entry);
            }
        }
    }

    void AdvanceEmitterRotations(float dt)
    {
        foreach (KeyValuePair<AbnormalAveFlags, ActiveFxEntry> kvp in _activeFx)
        {
            ActiveFxEntry entry = kvp.Value;
            if (entry == null || entry.GameObject == null)
                continue;
            Vector3 deg = entry.EmitterRotationDegreesPerSecond;
            if (deg == Vector3.zero)
                continue;
            // Same integration as OfficialSkillVisualMotion: local-space rotation by RotPerSecond * dt.
            entry.EmitterRotation = entry.EmitterRotation * Quaternion.Euler(deg * dt);
        }
    }

    static int CountLiveParticles(ActiveFxEntry entry)
    {
        if (entry.GameObject == null)
            return 0;
        int live = 0;
        ParticleGroupV2[] groups = entry.GameObject.GetComponentsInChildren<ParticleGroupV2>(true);
        for (int i = 0; i < groups.Length; i++)
        {
            if (groups[i] != null)
                live += groups[i].ActiveParticleCount;
        }
        return live;
    }

    /// <summary>
    /// Synchronizes all active Interlude abnormal visual effects (prefabs, material tints,
    /// animation freeze/pose, stealth fade, BigHead/BigBody scale) against the entity's
    /// current abnormal bitmask and effect list. Unchanged flags never restart loops or
    /// reset periodic burst timers; model swaps re-resolve and reattach active visuals.
    /// </summary>
    public void SyncNow()
    {
        if (_entity == null)
            _entity = GetComponent<Entity>() ?? GetComponentInParent<Entity>();

        if (_entity == null || _entity.IsDead())
        {
            ClearAllVisuals();
            return;
        }

        AbnormalAveFlags flags = AbnormalVisualCatalog.ResolveFlags(
            _entity.AbnormalEffectMask,
            _entity.SpecialAbnormalEffectMask,
            _entity.TargetEffects,
            out uint unknownNormal,
            out uint unknownSpecial);

        if ((unknownNormal & ~_loggedUnknownNormalBits) != 0u
            || (unknownSpecial & ~_loggedUnknownSpecialBits) != 0u)
        {
            _loggedUnknownNormalBits |= unknownNormal;
            _loggedUnknownSpecialBits |= unknownSpecial;
            Debug.LogError(
                "[AVE] Unmapped Interlude abnormal visual effect bit(s) on '" + gameObject.name
                + "': normal=0x" + unknownNormal.ToString("X8")
                + ", special=0x" + unknownSpecial.ToString("X8") + ".");
        }

        AbnormalPoseKind pose = AbnormalVisualCatalog.ResolvePose(flags);
        bool modelSwapped = DetectModelSwap(flags);

        if (!modelSwapped && TryRescanUnresolvedAlias(0f, force: false))
            modelSwapped = true;

        if (pose != _pose)
            ApplyPose(pose);

        bool missingFx = HasDestroyedActiveFx();
        if (flags != _flags || modelSwapped || missingFx)
        {
            SyncBigHead(flags, modelSwapped);
            SyncBigBody(flags);
            SyncFx(flags, modelSwapped || missingFx);
            SyncTint(flags, modelSwapped);
        }

        if (modelSwapped && _stealthed)
            ClearStealth();
        SyncStealth(flags);

        _pose = pose;
        _flags = flags;
        EnforceAnimFreeze();
    }

    /// <summary>Detaches every active abnormal visual and restores animator, materials, and scales.</summary>
    public void ClearAllVisuals()
    {
#if UNITY_EDITOR
        _editModeAveSimLastRealtime = -1f;
#endif
        ClearAnimFreeze();
        ClearTint();
        ClearAllFx();
        ClearStealth();
        ClearBigHead();
        ClearBigBody();
        _pose = AbnormalPoseKind.None;
        _flags = AbnormalAveFlags.None;
        _loggedUnknownNormalBits = 0u;
        _loggedUnknownSpecialBits = 0u;
        _trackedEffectBone = null;
        _hasTrackedEffectBone = false;
        _trackedPrimarySkinnedRenderer = null;
        _trackedPrimarySharedMesh = null;
        _cachedPrimaryInstanceId = 0;
        _trackedModelSignature = 0;
        _modelCacheValid = false;
        _aliasWarnLogged = false;
        _aliasWarnModelSignature = 0;
    }
}
