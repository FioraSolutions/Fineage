using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// Unity 6 evaluates Animator graphs on worker threads (<c>PrepareFrameJobFunc</c>). A dirty
/// <see cref="AnimatorOverrideController"/> builds on first binding access and must never happen off the main thread (#2618).
/// Runtime overrides are built here, materialized on the main thread, cached when immutable, then swapped onto animators.
/// </summary>
public static class AnimatorOverrideControllerRuntime
{
    readonly struct NpcLocomotionCacheKey : IEquatable<NpcLocomotionCacheKey>
    {
        readonly int _baseControllerId;
        readonly string _meshStem;
        readonly string _weaponSuffix;

        public NpcLocomotionCacheKey(RuntimeAnimatorController baseController, string meshStem, string weaponSuffix)
        {
            _baseControllerId = baseController != null ? baseController.GetInstanceID() : 0;
            _meshStem = meshStem ?? string.Empty;
            _weaponSuffix = weaponSuffix ?? string.Empty;
        }

        public bool Equals(NpcLocomotionCacheKey other) =>
            _baseControllerId == other._baseControllerId
            && string.Equals(_meshStem, other._meshStem, StringComparison.Ordinal)
            && string.Equals(_weaponSuffix, other._weaponSuffix, StringComparison.Ordinal);

        public override bool Equals(object obj) => obj is NpcLocomotionCacheKey other && Equals(other);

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

    static readonly Dictionary<NpcLocomotionCacheKey, AnimatorOverrideController> NpcLocomotionCache = new();

    /// <summary>
    /// Forces <c>BuildAsset</c> / binding generation on the main thread before any animator graph can touch this controller.
    /// </summary>
    public static void MaterializeOnMainThread(AnimatorOverrideController controller)
    {
        if (controller == null)
            return;

        // Touch clip list so clip registration work runs now, not during PrepareFrame on a worker.
        _ = controller.animationClips;

        PlayableGraph graph = PlayableGraph.Create("AoC_MainThreadMaterialize");
        try
        {
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            AnimatorControllerPlayable.Create(graph, controller);
            graph.Evaluate(0f);
        }
        finally
        {
            graph.Destroy();
        }
    }

    /// <summary>
    /// Immutable NPC locomotion override (mesh + weapon stance). Never mutates <paramref name="source"/> in place.
    /// </summary>
    public static AnimatorOverrideController GetOrBuildNpcLocomotionOverride(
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

        AnimatorOverrideController template = ResolveNpcTemplateOverrides(source);
        var key = new NpcLocomotionCacheKey(baseController, meshStem, weaponSuffix);
        if (NpcLocomotionCache.TryGetValue(key, out AnimatorOverrideController cached) && cached != null)
            return cached;

        var built = new AnimatorOverrideController(baseController) { name = template.name + "_rt_" + meshStem };
        var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>(template.overridesCount);
        template.GetOverrides(pairs);
        built.ApplyOverrides(pairs);

        applyLocomotionBindings?.Invoke(built);

        pairs.Clear();
        built.GetOverrides(pairs);
        built.ApplyOverrides(pairs);
        MaterializeOnMainThread(built);

        NpcLocomotionCache[key] = built;
        return built;
    }

    /// <summary>
    /// Assign a pre-built override without leaving a dirty controller on an evaluating animator.
    /// </summary>
    public static void AssignIfChanged(Animator animator, AnimatorOverrideController built)
    {
        if (animator == null || built == null)
            return;
        if (animator.runtimeAnimatorController == built)
            return;

        bool wasEnabled = animator.enabled;
        animator.enabled = false;
        animator.runtimeAnimatorController = built;
        animator.Rebind();
        if (animator.isActiveAndEnabled)
            animator.Update(0f);
        animator.enabled = wasEnabled;
    }

    /// <summary>
    /// After mutating an override that is already on an animator (e.g. social clip swap), rebuild bindings on the main thread.
    /// </summary>
    public static void MaterializeAfterInPlaceMutation(Animator animator, AnimatorOverrideController controller)
    {
        if (controller == null)
            return;

        bool wasEnabled = animator != null && animator.enabled;
        if (animator != null)
            animator.enabled = false;

        var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>(controller.overridesCount);
        controller.GetOverrides(pairs);
        controller.ApplyOverrides(pairs);
        MaterializeOnMainThread(controller);

        if (animator != null)
        {
            animator.Rebind();
            if (animator.isActiveAndEnabled)
                animator.Update(0f);
            animator.enabled = wasEnabled;
        }
    }

    /// <summary>Fresh runtime wrapper (player templates): materialize before the animator graph sees it.</summary>
    public static AnimatorOverrideController CreateRuntimeWrap(RuntimeAnimatorController source)
    {
        if (source == null)
            throw new ArgumentNullException(nameof(source));

        if (source is AnimatorOverrideController existing)
        {
            MaterializeOnMainThread(existing);
            return existing;
        }

        var wrap = new AnimatorOverrideController(source);
        MaterializeOnMainThread(wrap);
        return wrap;
    }

    /// <summary>
    /// Pooled animators may already wear a built <c>_rt_</c> controller; copy overrides from the cached
    /// instance when present, otherwise from the prefab/shipped template on the animator.
    /// </summary>
    static AnimatorOverrideController ResolveNpcTemplateOverrides(AnimatorOverrideController current)
    {
        if (current == null)
            return null;

        foreach (AnimatorOverrideController cached in NpcLocomotionCache.Values)
        {
            if (cached == current)
                return current;
        }

        return current;
    }

#if UNITY_INCLUDE_TESTS
    public static void ClearCachesForTests() => NpcLocomotionCache.Clear();
#endif
}