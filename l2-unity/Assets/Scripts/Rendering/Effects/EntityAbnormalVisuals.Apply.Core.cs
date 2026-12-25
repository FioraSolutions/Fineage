using UnityEngine;

public sealed partial class EntityAbnormalVisuals : MonoBehaviour
{
    void Awake()
    {
        _entity = GetComponent<Entity>() ?? GetComponentInParent<Entity>();
    }

    void LateUpdate()
    {
        if (!Application.isPlaying)
            return;
        SyncNow();
        Tick(Time.deltaTime);
    }

    /// <summary>
    /// Advances periodic burst timers (e.g. 3.0 s Poison/Bleeding bursts) by <paramref name="dt"/> seconds.
    /// Driven by <see cref="LateUpdate"/> at runtime and callable directly from EditMode tests.
    /// </summary>
    public void Tick(float dt)
    {
        if (_activeFx.Count == 0)
            return;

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
            if (entry.Descriptor.Playback != AbnormalVisualPlayback.PeriodicBurst)
                continue;

            float interval = entry.Descriptor.PeriodicIntervalSeconds > 0.0001f
                ? entry.Descriptor.PeriodicIntervalSeconds
                : AbnormalVisualCatalog.DefaultPeriodicBurstIntervalSeconds;

            entry.PeriodicTimer += dt;
            if (entry.PeriodicTimer >= interval)
            {
                // Clamp against large frame hitches: fire once and keep phase remainder.
                entry.PeriodicTimer %= interval;
                TriggerBurst(entry);
            }
        }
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

        if (pose != _pose)
            ApplyPose(pose);

        if (flags != _flags || modelSwapped)
        {
            SyncBigHead(flags, modelSwapped);
            SyncBigBody(flags);
            SyncFx(flags, modelSwapped);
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
        _trackedPrimarySkinnedRenderer = null;
        _trackedModelSignature = 0;
    }
}
