using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Immutable NPC locomotion <see cref="AnimatorOverrideController"/> instances keyed by template + mesh + weapon (#2618).
/// </summary>
public sealed class NpcLocomotionOverrideCache
{
    public static NpcLocomotionOverrideCache Shared { get; } = new();

    readonly struct CacheKey : IEquatable<CacheKey>
    {
        readonly int _baseControllerId;
        readonly int _templateSourceId;
        readonly string _templateSourceName;
        readonly string _meshStem;
        readonly string _weaponSuffix;

        public CacheKey(
            RuntimeAnimatorController baseController,
            AnimatorOverrideController templateSource,
            string meshStem,
            string weaponSuffix)
        {
            _baseControllerId = baseController != null ? baseController.GetInstanceID() : 0;
            _templateSourceId = TemplateSourceId(templateSource);
            _templateSourceName = templateSource != null ? templateSource.name ?? string.Empty : string.Empty;
            _meshStem = meshStem ?? string.Empty;
            _weaponSuffix = weaponSuffix ?? string.Empty;
        }

        static int TemplateSourceId(AnimatorOverrideController source)
        {
            if (ReferenceEquals(source, null))
                return 0;
            if (!source)
                return 0;
            return source.GetInstanceID();
        }

        public bool Equals(CacheKey other) =>
            _baseControllerId == other._baseControllerId
            && _templateSourceId == other._templateSourceId
            && string.Equals(_templateSourceName, other._templateSourceName, StringComparison.Ordinal)
            && string.Equals(_meshStem, other._meshStem, StringComparison.Ordinal)
            && string.Equals(_weaponSuffix, other._weaponSuffix, StringComparison.Ordinal);

        public override bool Equals(object obj) => obj is CacheKey other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = _baseControllerId;
                hash = (hash * 397) ^ _templateSourceId;
                hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(_templateSourceName);
                hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(_meshStem);
                hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(_weaponSuffix);
                return hash;
            }
        }
    }

    readonly Dictionary<CacheKey, AnimatorOverrideController> _entries = new();
    readonly Dictionary<int, CacheKey> _builtInstanceToCacheKey = new();

    static NpcLocomotionOverrideCache()
    {
        SceneManager.sceneUnloaded += _ => Shared.ClearAndDestroyAll();
    }

    public AnimatorOverrideController GetOrBuild(
        AnimatorOverrideController source,
        string meshStem,
        string weaponSuffix,
        Action<AnimatorOverrideController> applyLocomotionBindings)
    {
        if (source == null)
            throw new ArgumentNullException(nameof(source));
        if (string.IsNullOrEmpty(meshStem))
            throw new ArgumentException("meshStem is required", nameof(meshStem));

        RuntimeAnimatorController baseController = source.runtimeAnimatorController;
        if (baseController == null)
        {
            throw new InvalidOperationException(
                "[AnimatorOverride] NPC override '" + source.name + "' has no base RuntimeAnimatorController.");
        }

        int sourceId = TemplateSourceId(source);
        if (sourceId != 0 && _builtInstanceToCacheKey.TryGetValue(sourceId, out CacheKey existingKey)
            && _entries.TryGetValue(existingKey, out AnimatorOverrideController existingBuilt)
            && existingBuilt != null)
        {
            return existingBuilt;
        }

        var key = new CacheKey(baseController, source, meshStem, weaponSuffix);
        if (_entries.TryGetValue(key, out AnimatorOverrideController cached) && cached != null)
            return cached;

        AnimatorOverrideController built = null;
        try
        {
            built = AnimatorOverrideControllerRuntime.CloneFromTemplate(
                source,
                source.name + "_rt_" + meshStem);
            applyLocomotionBindings?.Invoke(built);
            AnimatorOverrideControllerRuntime.FinalizeOverridesAndMaterialize(built);

            _entries[key] = built;
            _builtInstanceToCacheKey[built.GetInstanceID()] = key;
            return built;
        }
        catch
        {
            if (built != null)
                AnimatorOverrideControllerRuntime.DestroyRuntimeObject(built);
            throw;
        }
    }

    public void ClearAndDestroyAll()
    {
        foreach (AnimatorOverrideController entry in _entries.Values)
            AnimatorOverrideControllerRuntime.DestroyRuntimeObject(entry);
        _entries.Clear();
        _builtInstanceToCacheKey.Clear();
    }

    static int TemplateSourceId(AnimatorOverrideController source)
    {
        if (ReferenceEquals(source, null) || !source)
            return 0;
        return source.GetInstanceID();
    }
}