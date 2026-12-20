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
        Action<AnimatorOverrideController> applyLocomotionBindings) =>
        NpcLocomotionOverrideCache.Shared.GetOrBuild(source, meshStem, weaponSuffix, applyLocomotionBindings);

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

}