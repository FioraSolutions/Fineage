using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Immutable NPC locomotion <see cref="AnimatorOverrideController"/> instances keyed by mesh + weapon stance (#2618).
/// Tests construct a fresh instance; production shares one process-wide cache.
/// </summary>
public sealed class NpcLocomotionOverrideCache
{
    public static NpcLocomotionOverrideCache Shared { get; } = new();

    readonly struct CacheKey : IEquatable<CacheKey>
    {
        readonly int _baseControllerId;
        readonly string _meshStem;
        readonly string _weaponSuffix;

        public CacheKey(RuntimeAnimatorController baseController, string meshStem, string weaponSuffix)
        {
            _baseControllerId = baseController != null ? baseController.GetInstanceID() : 0;
            _meshStem = meshStem ?? string.Empty;
            _weaponSuffix = weaponSuffix ?? string.Empty;
        }

        public bool Equals(CacheKey other) =>
            _baseControllerId == other._baseControllerId
            && string.Equals(_meshStem, other._meshStem, StringComparison.Ordinal)
            && string.Equals(_weaponSuffix, other._weaponSuffix, StringComparison.Ordinal);

        public override bool Equals(object obj) => obj is CacheKey other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = _baseControllerId;
                hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(_meshStem);
                hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(_weaponSuffix);
                return hash;
            }
        }
    }

    readonly Dictionary<CacheKey, AnimatorOverrideController> _entries = new();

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

        AnimatorOverrideController template = ResolveTemplateOverrides(source);
        var key = new CacheKey(baseController, meshStem, weaponSuffix);
        if (_entries.TryGetValue(key, out AnimatorOverrideController cached) && cached != null)
            return cached;

        var built = new AnimatorOverrideController(baseController) { name = template.name + "_rt_" + meshStem };
        var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>(template.overridesCount);
        template.GetOverrides(pairs);
        built.ApplyOverrides(pairs);

        applyLocomotionBindings?.Invoke(built);

        pairs.Clear();
        built.GetOverrides(pairs);
        built.ApplyOverrides(pairs);
        AnimatorOverrideControllerRuntime.MaterializeOnMainThread(built);

        _entries[key] = built;
        return built;
    }

    AnimatorOverrideController ResolveTemplateOverrides(AnimatorOverrideController current)
    {
        if (current == null)
            return null;

        foreach (AnimatorOverrideController cached in _entries.Values)
        {
            if (cached == current)
                return current;
        }

        return current;
    }
}