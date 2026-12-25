using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class EntityAbnormalVisuals : MonoBehaviour
{
    static Material ResolveTintMaterial(Renderer r)
    {
        if (r == null)
            return null;
        return Application.isPlaying ? r.material : r.sharedMaterial;
    }

    static void DestroyVisualObject(UnityEngine.Object obj)
    {
        if (obj == null)
            return;
        if (Application.isPlaying)
            Destroy(obj);
        else
            DestroyImmediate(obj);
    }

    /// <summary>
    /// Detects a model/skeleton swap. Per frame this only does cheap reference checks on the cached
    /// primary SkinnedMeshRenderer (destroyed / deactivated / sharedMesh changed) and the cached alias
    /// bone (destroyed / deactivated / detached); the hierarchy is rescanned only when one of those
    /// cached references became invalid.
    /// </summary>
    bool DetectModelSwap(AbnormalAveFlags flags)
    {
        if (flags == AbnormalAveFlags.None && _flags == AbnormalAveFlags.None)
            return false;

        bool destroyedFx = HasDestroyedActiveFx();
        if (_modelCacheValid && !destroyedFx && !CachedModelInvalidated())
            return false;

        SkinnedMeshRenderer primary = FindPrimarySkinnedRenderer();
        int sig = ComputeModelSignature(primary);
        bool boneInvalidated = _hasTrackedEffectBone &&
            (_trackedEffectBone == null ||
             !_trackedEffectBone.IsChildOf(transform) ||
             !_trackedEffectBone.gameObject.activeInHierarchy);
        bool swapped = _modelCacheValid &&
            ((sig != _trackedModelSignature)
            || (_trackedPrimarySkinnedRenderer != primary)
            || boneInvalidated
            || destroyedFx);

        _trackedPrimarySkinnedRenderer = primary;
        _trackedPrimarySharedMesh = primary != null ? primary.sharedMesh : null;
        _trackedModelSignature = sig;
        _modelCacheValid = true;
        return swapped;
    }

    bool CachedModelInvalidated()
    {
        SkinnedMeshRenderer cached = _trackedPrimarySkinnedRenderer;
        if (cached == null)
        {
            // Destroyed cached renderer (fake-null) vs. a pawn that never had one.
            if (_trackedPrimarySharedMesh != null || _cachedPrimaryInstanceId != 0)
                return true;
        }
        else
        {
            if (!cached.gameObject.activeInHierarchy)
                return true;
            if (cached.sharedMesh != _trackedPrimarySharedMesh)
                return true;
        }

        if (_hasTrackedEffectBone)
        {
            if (_trackedEffectBone == null)
                return true;
            if (!_trackedEffectBone.IsChildOf(transform) || !_trackedEffectBone.gameObject.activeInHierarchy)
                return true;
        }

        // An alias effect whose instance was destroyed together with its bone must be respawned.
        return false;
    }

    /// <summary>
    /// True while an EffectBoneAlias effect is not yet attached to its resolved alias bone: the model has no
    /// active SkinnedMeshRenderer yet, the effect sits on a fallback (head bone or entity root), or a
    /// face-preferred alias (player <c>*_f</c> face mesh) has not resolved because the face mesh is not loaded.
    /// Such a model is treated as unresolved and rescanned at a low rate until the effect is properly attached.
    /// </summary>
    bool IsAliasAttachmentUnresolved()
    {
        bool anyAlias = false;
        bool onFallback = false;
        foreach (KeyValuePair<AbnormalAveFlags, ActiveFxEntry> kvp in _activeFx)
        {
            ActiveFxEntry entry = kvp.Value;
            if (entry == null || entry.GameObject == null ||
                entry.Descriptor.AttachPoint != AbnormalVisualAttachPoint.EffectBoneAlias)
                continue;
            anyAlias = true;
            Transform parent = entry.GameObject.transform.parent;
            if (parent == null || parent == transform || !_aliasAttachedToAliasBone)
                onFallback = true;
        }
        if (!anyAlias)
            return false;
        if (onFallback)
            return true;
        if (_trackedPrimarySkinnedRenderer == null)
            return true;
        return _aliasFacePreferredPending;
    }

    /// <summary>
    /// Low-rate rescan while an alias effect is unresolved (fallback attachment, no model renderer yet,
    /// or face mesh not loaded yet). Returns true when the model changed and active effects must be reattached.
    /// In EditMode every call rescans (tests drive SyncNow/Tick explicitly); at runtime the scan runs
    /// at most once per <see cref="UnresolvedAliasRescanIntervalSeconds"/>.
    /// </summary>
    bool TryRescanUnresolvedAlias(float dt, bool force)
    {
        if (!IsAliasAttachmentUnresolved())
        {
            _unresolvedAliasRescanTimer = 0f;
            return false;
        }

        _unresolvedAliasRescanTimer += Mathf.Max(0f, dt);
        if (!force && Application.isPlaying && _unresolvedAliasRescanTimer < UnresolvedAliasRescanIntervalSeconds)
            return false;
        _unresolvedAliasRescanTimer = 0f;

        SkinnedMeshRenderer primary = FindPrimarySkinnedRenderer();
        int sig = ComputeModelSignature(primary);
        bool changed = primary != _trackedPrimarySkinnedRenderer || sig != _trackedModelSignature;

        // Probe the alias resolution without disturbing the tracked bone until we know it improved.
        Transform previousBone = _trackedEffectBone;
        bool previousHadBone = _hasTrackedEffectBone;
        bool previousAlias = _aliasAttachedToAliasBone;
        bool previousFacePending = _aliasFacePreferredPending;
        ResolveEffectBoneAlias(out Transform resolved, out Vector3 resolvedOffset);
        bool improved = (_aliasAttachedToAliasBone && !previousAlias) ||
                        (!_aliasFacePreferredPending && previousFacePending) ||
                        (resolved != null && resolved != previousBone) ||
                        (primary != null && _trackedPrimarySkinnedRenderer == null);
        if (!improved)
        {
            _trackedEffectBone = previousBone;
            _hasTrackedEffectBone = previousHadBone;
            _aliasAttachedToAliasBone = previousAlias;
            _aliasFacePreferredPending = previousFacePending;
            if (changed)
            {
                _trackedPrimarySkinnedRenderer = primary;
                _trackedPrimarySharedMesh = primary != null ? primary.sharedMesh : null;
                _trackedModelSignature = sig;
                _modelCacheValid = true;
            }
            return changed;
        }

        _trackedPrimarySkinnedRenderer = primary;
        _trackedPrimarySharedMesh = primary != null ? primary.sharedMesh : null;
        _trackedModelSignature = sig;
        _modelCacheValid = true;
        return true;
    }

    bool HasDestroyedActiveFx()
    {
        foreach (KeyValuePair<AbnormalAveFlags, ActiveFxEntry> kvp in _activeFx)
        {
            ActiveFxEntry entry = kvp.Value;
            if (entry == null || entry.GameObject == null)
                return true;
        }
        return false;
    }

    SkinnedMeshRenderer FindPrimarySkinnedRenderer()
    {
        SkinnedMeshRenderer[] smrs = GetComponentsInChildren<SkinnedMeshRenderer>(false);
        SkinnedMeshRenderer fallback = null;
        for (int i = 0; i < smrs.Length; i++)
        {
            SkinnedMeshRenderer smr = smrs[i];
            if (smr == null || smr.gameObject.layer == L2FxCompositorLayers.SkillEffect)
                continue;
            // Face meshes (e.g. MFighter_m000_f) carry player e_bone aliases in Interlude UKX.
            string meshName = smr.sharedMesh != null ? smr.sharedMesh.name : smr.name;
            if (!string.IsNullOrEmpty(meshName) && meshName.EndsWith("_f", StringComparison.OrdinalIgnoreCase))
                return smr;
            fallback ??= smr;
        }
        return fallback;
    }

    int ComputeModelSignature(SkinnedMeshRenderer primary)
    {
        int h = 17;
        if (primary != null)
        {
            h = h * 31 + primary.GetInstanceID();
            _cachedPrimaryInstanceId = primary.GetInstanceID();
            if (primary.sharedMesh != null)
                h = h * 31 + primary.sharedMesh.GetInstanceID();
            if (primary.rootBone != null)
                h = h * 31 + primary.rootBone.GetInstanceID();
        }
        if (primary == null)
            _cachedPrimaryInstanceId = 0;
        Transform head = ResolveHeadBone();
        if (head != null)
            h = h * 31 + head.GetInstanceID();
        return h;
    }

    void SyncTint(AbnormalAveFlags flags, bool forceReapply)
    {
        if (!AbnormalVisualCatalog.TryResolveTint(flags, out Color targetColor))
        {
            ClearTint();
            return;
        }

        if (forceReapply)
            ClearTint();

        if (_hasActiveTint && _activeTintColor == targetColor)
            return;

        if (_tintedRenderers.Count == 0)
        {
            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || r is ParticleSystemRenderer)
                    continue;
                if (r.gameObject.layer == L2FxCompositorLayers.SkillEffect)
                    continue;
                Material mat = ResolveTintMaterial(r);
                _tintedRenderers.Add(r);
                _rendererColors.Add(mat != null ? mat.color : Color.white);
            }
        }

        for (int i = 0; i < _tintedRenderers.Count; i++)
        {
            Material mat = ResolveTintMaterial(_tintedRenderers[i]);
            if (mat != null)
                mat.color = targetColor;
        }

        _hasActiveTint = true;
        _activeTintColor = targetColor;
    }

    void ClearTint()
    {
        if (!_hasActiveTint && _tintedRenderers.Count == 0)
            return;

        for (int i = 0; i < _tintedRenderers.Count; i++)
        {
            Renderer r = _tintedRenderers[i];
            if (r == null || i >= _rendererColors.Count)
                continue;
            Material mat = ResolveTintMaterial(r);
            if (mat != null)
                mat.color = _rendererColors[i];
        }
        _tintedRenderers.Clear();
        _rendererColors.Clear();
        _hasActiveTint = false;
        _activeTintColor = Color.white;
    }

    void SyncFx(AbnormalAveFlags flags, bool modelSwapped)
    {
        AbnormalVisualDescriptor[] descriptors = AbnormalVisualCatalog.AllDescriptors;
        for (int i = 0; i < descriptors.Length; i++)
        {
            AbnormalVisualDescriptor desc = descriptors[i];
            // Branch strictly on Kind (never on non-empty path).
            if (desc.Kind != AbnormalVisualKind.Prefab)
                continue;

            bool want = (flags & desc.Flag) != 0;
            bool had = (_flags & desc.Flag) != 0;

            if (want)
            {
                // Destroyed instance (e.g. its skeleton/bone was destroyed): treat as missing and respawn,
                // even when flags and model signature are unchanged.
                if (_activeFx.TryGetValue(desc.Flag, out ActiveFxEntry current) && current.GameObject == null)
                {
                    _activeFx.Remove(desc.Flag);
                    if (_periodicPool.TryGetValue(desc.Flag, out ActiveFxEntry pooledDead) &&
                        (pooledDead == null || pooledDead.GameObject == null))
                        _periodicPool.Remove(desc.Flag);
                    EnsureFx(desc);
                }
                else if (!had || !_activeFx.ContainsKey(desc.Flag))
                {
                    EnsureFx(desc);
                }
                else if (modelSwapped)
                {
                    ReattachFx(_activeFx[desc.Flag]);
                }
                else
                {
                    // Unchanged active flag: never restart loop or reset burst timer;
                    // only refresh transform compensation (e.g. if BigHead toggled).
                    ApplyFxTransform(_activeFx[desc.Flag]);
                }
            }
            else if (had || _activeFx.ContainsKey(desc.Flag))
            {
                ClearFx(desc.Flag);
            }
        }

        if (!HasAliasAttachedFx())
        {
            _trackedEffectBone = null;
            _hasTrackedEffectBone = false;
        }
    }

    bool HasAliasAttachedFx()
    {
        foreach (KeyValuePair<AbnormalAveFlags, ActiveFxEntry> kvp in _activeFx)
        {
            ActiveFxEntry entry = kvp.Value;
            if (entry != null && entry.GameObject != null &&
                entry.Descriptor.AttachPoint == AbnormalVisualAttachPoint.EffectBoneAlias)
                return true;
        }
        return false;
    }

    void SyncStealth(AbnormalAveFlags flags)
    {
        if ((flags & AbnormalAveFlags.Stealth) != 0)
            ApplyStealth();
        else
            ClearStealth();
    }

    /// <summary>Official Interlude AVE_STEALTH: the pawn becomes semi-invisible, including the local hero.</summary>
    void ApplyStealth()
    {
        if (_stealthed)
            return;
        if (_entity == null)
        {
            Debug.LogError("[AVE_STEALTH] Cannot apply STEALTH visual: Entity is null on this pawn.");
            return;
        }

        if (!_stealthFade.TryBegin(_entity, StealthAlphaByte, out _stealthRenderers, out _stealthInstances, out _stealthShared))
            return;

        _stealthFade.SetAlphaByte(_stealthInstances, StealthAlphaByte);
        _stealthed = true;
    }

    void ClearStealth()
    {
        if (!_stealthed)
            return;
        _stealthFade.Restore(_stealthRenderers, _stealthShared, _stealthInstances);
        _stealthRenderers = null;
        _stealthInstances = null;
        _stealthShared = null;
        _stealthed = false;
    }

    void SyncBigHead(AbnormalAveFlags flags, bool modelSwapped)
    {
        if (modelSwapped && _bigHeadApplied)
            ClearBigHead();

        if ((flags & AbnormalAveFlags.BigHead) != 0)
            ApplyBigHead();
        else
            ClearBigHead();
    }

    void ApplyBigHead()
    {
        if (_bigHeadApplied)
            return;
        Transform head = ResolveHeadBone();
        if (head == null)
        {
            Debug.LogError("[AVE_BIG_HEAD] Cannot apply BIG_HEAD scale: head bone missing on '" + gameObject.name + "'.");
            return;
        }
        _bigHeadBone = head;
        _bigHeadOriginalScale = head.localScale;
        head.localScale = _bigHeadOriginalScale * BigHeadScaleMultiplier;
        _bigHeadApplied = true;
        RefreshAllActiveFxTransforms();
    }

    void ClearBigHead()
    {
        if (!_bigHeadApplied)
            return;
        if (_bigHeadBone != null)
            _bigHeadBone.localScale = _bigHeadOriginalScale;
        _bigHeadBone = null;
        _bigHeadOriginalScale = Vector3.one;
        _bigHeadApplied = false;
        RefreshAllActiveFxTransforms();
    }

    void SyncBigBody(AbnormalAveFlags flags)
    {
        if ((flags & AbnormalAveFlags.BigBody) != 0)
            ApplyBigBody();
        else
            ClearBigBody();
    }

    void ApplyBigBody()
    {
        if (_bigBodyApplied)
            return;
        _bigBodyOriginalScale = transform.localScale;
        transform.localScale = _bigBodyOriginalScale * BigBodyScaleMultiplier;
        _bigBodyApplied = true;
    }

    void ClearBigBody()
    {
        if (!_bigBodyApplied)
            return;
        transform.localScale = _bigBodyOriginalScale;
        _bigBodyOriginalScale = Vector3.one;
        _bigBodyApplied = false;
    }

    void RefreshAllActiveFxTransforms()
    {
        foreach (KeyValuePair<AbnormalAveFlags, ActiveFxEntry> kvp in _activeFx)
            ApplyFxTransform(kvp.Value);
    }

    void ResolveAttachment(
        AbnormalVisualDescriptor desc,
        out Transform parent,
        out Vector3 localOffset)
    {
        switch (desc.AttachPoint)
        {
            case AbnormalVisualAttachPoint.EffectBoneAlias:
                ResolveEffectBoneAlias(out parent, out localOffset);
                _trackedEffectBone = parent;
                _hasTrackedEffectBone = parent != null;
                return;

            case AbnormalVisualAttachPoint.Feet:
                // Fineage player and NPC roots are already at feet (y = 0); do not subtract CollisionHeight.
                parent = transform;
                localOffset = Vector3.zero;
                return;

            case AbnormalVisualAttachPoint.PawnRoot:
            default:
                // UE2 pawn Location (AttachToBone idx 0 origin) is the centre of the collision cylinder,
                // i.e. feet + CollisionHeight (half-height); Fineage pawn roots sit at the feet.
                parent = transform;
                localOffset = new Vector3(0f, ResolvePawnRootHeightMeters(), 0f);
                return;
        }
    }

    /// <summary>
    /// Height of the UE2 pawn origin above the feet in Unity metres: <c>Appearance.CollisionHeight</c>
    /// (half-height), normalized from UU or metres by <see cref="L2NameplateAnchor.CollisionHeightToUnityMeters"/>,
    /// which also supplies the default half-height when CollisionHeight is missing or zero.
    /// </summary>
    float ResolvePawnRootHeightMeters()
    {
        if (_entity == null)
            _entity = GetComponent<Entity>() ?? GetComponentInParent<Entity>();
        Appearance appearance = _entity != null ? _entity.Appearance : null;
        return L2NameplateAnchor.CollisionHeightToUnityMeters(appearance != null ? appearance.CollisionHeight : 0f);
    }

    void EnsureFx(AbnormalVisualDescriptor desc)
    {
        if (_activeFx.TryGetValue(desc.Flag, out ActiveFxEntry existing) && existing.GameObject != null)
            return;

        if (string.IsNullOrEmpty(desc.ResourcePath))
            return;

        ResolveAttachment(desc, out Transform parent, out Vector3 localOffset);
        float scale = AbnormalVisualCatalog.ComputeEffectScale(desc.ScaleRule, _entity != null ? _entity.Appearance : null);

        // Reuse pooled burst instance for PeriodicBurst descriptors (zero Instantiate/Destroy every 3 s).
        if (AbnormalVisualCatalog.IsTimedReplay(desc.Playback) &&
            _periodicPool.TryGetValue(desc.Flag, out ActiveFxEntry pooled) &&
            pooled.GameObject != null)
        {
            pooled.Descriptor = desc;
            pooled.AttachedBone = parent;
            pooled.BaseLocalOffset = localOffset;
            pooled.BaseScale = scale;
            pooled.PeriodicTimer = 0f;
            pooled.EmitterRotationDegreesPerSecond = desc.EmitterRotationDegreesPerSecond;
            pooled.GameObject.transform.SetParent(parent != null ? parent : transform, false);
            ApplyFxTransform(pooled);
            pooled.GameObject.SetActive(true);
            _activeFx[desc.Flag] = pooled;
            TriggerBurst(pooled);
            return;
        }

        GameObject prefab = Resources.Load<GameObject>(desc.ResourcePath);
        if (prefab == null)
        {
            Debug.LogError(
                "[AVE] Missing mapped Interlude effect prefab '" + desc.ResourcePath
                + "' for " + desc.InterludeName
                + " (normal=0x" + desc.NormalBitMask.ToString("X8")
                + ", special=0x" + desc.SpecialBitMask.ToString("X8")
                + ") on '" + gameObject.name + "'.");
            return;
        }

        GameObject fx = Instantiate(prefab, parent != null ? parent : transform);
        fx.name = "AVE_" + desc.InterludeName;
        L2FxCompositorLayers.ApplySkillEffectLayer(fx);

        BaseEffect baseEffect = fx.GetComponent<BaseEffect>();
        if (baseEffect != null)
        {
            // Host owns AVE lifetime: prevents self-destruction after nominal duration and keeps
            // RespawnDeadParticles=True emitters looping indefinitely (e.g. Sleep moon, Stun stars, Root).
            baseEffect.BindLifetimeToHost();
            baseEffect.Setup(null, null, fx.transform);
        }

        var entry = new ActiveFxEntry
        {
            GameObject = fx,
            BaseEffect = baseEffect,
            Descriptor = desc,
            AttachedBone = parent,
            BaseLocalOffset = localOffset,
            BaseScale = scale,
            PeriodicTimer = 0f,
            BurstCount = 0,
        };

        ApplyFxTransform(entry);
        _activeFx[desc.Flag] = entry;

        entry.EmitterRotationDegreesPerSecond = desc.EmitterRotationDegreesPerSecond;
        entry.EmitterRotation = Quaternion.identity;

        if (AbnormalVisualCatalog.IsTimedReplay(desc.Playback))
        {
            _periodicPool[desc.Flag] = entry;
            TriggerBurst(entry);
        }
        else if (baseEffect != null)
        {
            baseEffect.Play();
        }
    }

    void ReattachAllActiveFx()
    {
        foreach (KeyValuePair<AbnormalAveFlags, ActiveFxEntry> kvp in _activeFx)
        {
            if (kvp.Value != null && kvp.Value.GameObject == null)
                continue;
            ReattachFx(kvp.Value);
        }
    }

    void ReattachFx(ActiveFxEntry entry)
    {
        if (entry == null || entry.GameObject == null)
            return;
        ResolveAttachment(entry.Descriptor, out Transform parent, out Vector3 localOffset);
        entry.AttachedBone = parent;
        entry.BaseLocalOffset = localOffset;
        entry.BaseScale = AbnormalVisualCatalog.ComputeEffectScale(
            entry.Descriptor.ScaleRule,
            _entity != null ? _entity.Appearance : null);
        entry.GameObject.transform.SetParent(parent != null ? parent : transform, false);
        ApplyFxTransform(entry);
    }

    void ApplyFxTransform(ActiveFxEntry entry)
    {
        if (entry == null || entry.GameObject == null)
            return;

        Transform t = entry.GameObject.transform;
        bool isBigHeadParent = _bigHeadApplied && _bigHeadBone != null && t.parent == _bigHeadBone;

        if (entry.Descriptor.AttachPoint == AbnormalVisualAttachPoint.EffectBoneAlias &&
            t.parent != null && t.parent != transform)
        {
            // Keep EffectBoneAlias upright in entity space so rotated 3ds Max Biped head bones
            // never tilt Stun's horizontal star ring or push Sleep's +Z offset downward.
            float offsetScale = isBigHeadParent ? BigHeadScaleMultiplier : 1f;
            t.rotation = transform.rotation * entry.EmitterRotation;
            t.position = t.parent.position + transform.TransformDirection(entry.BaseLocalOffset * offsetScale);
        }
        else
        {
            // PawnRoot follows the current Appearance.CollisionHeight (it may be filled in after the effect spawned).
            t.localPosition = entry.Descriptor.AttachPoint == AbnormalVisualAttachPoint.PawnRoot
                ? new Vector3(0f, ResolvePawnRootHeightMeters(), 0f)
                : entry.BaseLocalOffset;
            t.localRotation = entry.EmitterRotation;
        }

        // Compensate BigHead bone scale: alias offset scales by BigHeadScaleMultiplier (matching Interlude),
        // while the effect particles themselves stay unscaled.
        float scale = entry.BaseScale;
        if (isBigHeadParent)
            t.localScale = Vector3.one * (scale / BigHeadScaleMultiplier);
        else
            t.localScale = Vector3.one * scale;
    }

    static void TriggerBurst(ActiveFxEntry entry)
    {
        if (entry == null || entry.GameObject == null)
            return;
        entry.BurstCount++;
        if (entry.BaseEffect != null)
            entry.BaseEffect.Play();
    }

    void ClearFx(AbnormalAveFlags flag)
    {
        if (!_activeFx.TryGetValue(flag, out ActiveFxEntry entry))
            return;
        _activeFx.Remove(flag);

        if (entry.GameObject == null)
            return;

        if (AbnormalVisualCatalog.IsTimedReplay(entry.Descriptor.Playback))
        {
            // Immediate clear on removal while retaining the pooled GameObject for reuse.
            StopFxEmitters(entry.GameObject);
            entry.PeriodicTimer = 0f;
            entry.GameObject.SetActive(false);
            return;
        }

        DestroyVisualObject(entry.GameObject);
    }

    void ClearAllFx()
    {
        if (_activeFx.Count == 0)
            return;

        _tickKeysScratch.Clear();
        foreach (AbnormalAveFlags key in _activeFx.Keys)
            _tickKeysScratch.Add(key);

        for (int i = 0; i < _tickKeysScratch.Count; i++)
            ClearFx(_tickKeysScratch[i]);

        _activeFx.Clear();
    }

    void DestroyPeriodicPool()
    {
        if (_periodicPool.Count == 0)
            return;
        foreach (KeyValuePair<AbnormalAveFlags, ActiveFxEntry> kvp in _periodicPool)
        {
            if (kvp.Value != null && kvp.Value.GameObject != null)
                DestroyVisualObject(kvp.Value.GameObject);
        }
        _periodicPool.Clear();
    }

    static void StopFxEmitters(GameObject fx)
    {
        if (fx == null)
            return;
        ParticleGroupV2[] groups = fx.GetComponentsInChildren<ParticleGroupV2>(true);
        for (int i = 0; i < groups.Length; i++)
        {
            if (groups[i] != null)
                groups[i].StopPart();
        }
    }

    /// <summary>
    /// Resolves Interlude <c>e_bone</c> alias bone + offset for this entity's skeletal mesh.
    /// Falls back to <see cref="ResolveHeadBone"/> and then entity root (mirroring <c>AttachToBone(..., 0, 1)</c>).
    /// </summary>
    void ResolveEffectBoneAlias(out Transform bone, out Vector3 localOffset)
    {
        _aliasAttachedToAliasBone = false;
        bool sawFaceMesh = false;
        // Try primary skinned mesh names first (player face mesh *_f, then monster/NPC mesh, then entity name).
        SkinnedMeshRenderer[] smrs = GetComponentsInChildren<SkinnedMeshRenderer>(false);
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < smrs.Length; i++)
            {
                SkinnedMeshRenderer smr = smrs[i];
                if (smr == null || smr.gameObject.layer == L2FxCompositorLayers.SkillEffect)
                    continue;
                string candidate = smr.sharedMesh != null ? smr.sharedMesh.name : smr.name;
                bool isFace = !string.IsNullOrEmpty(candidate) && candidate.EndsWith("_f", StringComparison.OrdinalIgnoreCase);
                sawFaceMesh |= isFace;
                if (pass == 0 && !isFace)
                    continue;
                if (pass == 1 && isFace)
                    continue;

                if (EffectBoneAliasTable.TryGet(candidate, out EffectBoneAliasEntry aliasEntry))
                {
                    Transform found = FindBoneByNormalizedName(aliasEntry.BoneName);
                    if (found != null)
                    {
                        bone = found;
                        localOffset = aliasEntry.LocalOffsetUnityMeters;
                        _aliasAttachedToAliasBone = true;
                        _aliasFacePreferredPending = IsFaceMeshPending(sawFaceMesh);
                        return;
                    }
                    WarnAliasOnce(
                        "[AVE] e_bone alias '" + aliasEntry.BoneName + "' for mesh '" + candidate
                        + "' not found on '" + gameObject.name + "'; falling back to head/root.");
                }
            }
        }

        if (EffectBoneAliasTable.TryGet(gameObject.name, out EffectBoneAliasEntry byRootName))
        {
            Transform found = FindBoneByNormalizedName(byRootName.BoneName);
            if (found != null)
            {
                bone = found;
                localOffset = byRootName.LocalOffsetUnityMeters;
                _aliasAttachedToAliasBone = true;
                _aliasFacePreferredPending = IsFaceMeshPending(sawFaceMesh);
                return;
            }
        }

        _aliasFacePreferredPending = IsFaceMeshPending(sawFaceMesh);
        Transform head = ResolveHeadBone();
        if (head != null)
        {
            bone = head;
            localOffset = Vector3.zero;
            return;
        }

        WarnAliasOnce(
            "[AVE] No e_bone alias or head bone found on '" + gameObject.name
            + "'; falling back to entity root (Interlude AttachToBone idx 0).");
        bone = transform;
        localOffset = Vector3.zero;
    }

    /// <summary>
    /// Face-preferred alias pending only applies to player models: only players have a separate <c>*_f</c> face mesh
    /// that may load after the body. Monsters/NPCs never get one, so they must not be rescanned forever.
    /// </summary>
    bool IsFaceMeshPending(bool sawFaceMesh)
    {
        if (sawFaceMesh)
            return false;
        if (_entity == null)
            _entity = GetComponent<Entity>() ?? GetComponentInParent<Entity>();
        if (_entity != null && _entity.Identity != null)
        {
            EntityType type = _entity.Identity.EntityType;
            if (type == EntityType.Monster || type == EntityType.NPC)
                return false;
        }
        return true;
    }

    /// <summary>
    /// Logs an alias-resolution warning at most once per entity/mesh: the unresolved-alias rescan reruns the
    /// resolution every <see cref="UnresolvedAliasRescanIntervalSeconds"/>, which would otherwise spam the log.
    /// The dedup state is cleared when the model signature changes or the entity resets.
    /// </summary>
    void WarnAliasOnce(string message)
    {
        int sig = ComputeModelSignature(FindPrimarySkinnedRenderer());
        if (_aliasWarnLogged && _aliasWarnModelSignature == sig)
            return;
        _aliasWarnLogged = true;
        _aliasWarnModelSignature = sig;
        Debug.LogWarning(message);
    }

    Transform FindBoneByNormalizedName(string rawBoneName)
    {
        string target = EffectBoneAliasTable.NormalizeBoneName(rawBoneName);
        if (target.Length == 0)
            return null;

        // Active bones only: a deactivated old skeleton left in the hierarchy must never be returned.
        Transform[] all = GetComponentsInChildren<Transform>(false);
        for (int i = 0; i < all.Length; i++)
        {
            Transform t = all[i];
            if (t == null || t == transform || !t.gameObject.activeInHierarchy)
                continue;
            if (string.Equals(EffectBoneAliasTable.NormalizeBoneName(t.name), target, StringComparison.OrdinalIgnoreCase))
                return t;
        }
        return null;
    }

    Transform ResolveHeadBone()
    {
        var anim = GetComponentInChildren<Animator>();
        if (anim != null && anim.isHuman && anim.avatar != null)
        {
            Transform head = anim.GetBoneTransform(HumanBodyBones.Head);
            if (head != null)
                return head;
        }

        Transform best = null;
        int bestScore = int.MinValue;
        foreach (Transform t in GetComponentsInChildren<Transform>())
        {
            if (t == transform)
                continue;
            string boneName = t.name;
            if (boneName.IndexOf("head", StringComparison.OrdinalIgnoreCase) < 0)
                continue;
            int score = 0;
            if (boneName.IndexOf("nub", StringComparison.OrdinalIgnoreCase) >= 0)
                score -= 10;
            string norm = EffectBoneAliasTable.NormalizeBoneName(boneName);
            if (norm.Equals("Bip01 head", StringComparison.OrdinalIgnoreCase) ||
                norm.Equals("Head", StringComparison.OrdinalIgnoreCase))
                score += 20;
            if (boneName.IndexOf("Bip01", StringComparison.OrdinalIgnoreCase) >= 0)
                score += 5;
            if (score > bestScore)
            {
                bestScore = score;
                best = t;
            }
        }
        return best;
    }
}
