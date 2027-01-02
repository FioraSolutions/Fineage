using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Unity 6 evaluates Animator graphs on worker threads (<c>PrepareFrameJobFunc</c>). A dirty
/// <see cref="AnimatorOverrideController"/> builds on first binding access and must never happen off the main thread (#2618).
/// </summary>
public static class AnimatorOverrideControllerRuntime
{
    static int s_mainThreadId = -1;
    static readonly HashSet<int> s_disposableRuntimeControllerIds = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSubsystem()
    {
        s_mainThreadId = Thread.CurrentThread.ManagedThreadId;
        s_disposableRuntimeControllerIds.Clear();
        NpcLocomotionOverrideCache.Shared.ClearAndDestroyAll();
    }

    static void AssertMainThread()
    {
        int current = Thread.CurrentThread.ManagedThreadId;
        if (s_mainThreadId < 0)
            s_mainThreadId = current;
        else if (current != s_mainThreadId)
        {
            throw new InvalidOperationException(
                "[AnimatorOverride] AnimatorOverrideController mutation/materialize must run on the Unity main thread.");
        }
    }

    /// <summary>
    /// Forces <c>BuildAsset</c> / binding generation on the main thread before any animator graph can touch this controller.
    /// </summary>
    public static void MaterializeOnMainThread(AnimatorOverrideController controller)
    {
        if (controller == null)
            return;

        AssertMainThread();
        MaterializeDetached(controller);
    }

    /// <summary>
    /// Materialize through a live <see cref="Animator"/> output (Unity 6 worker PrepareFrame path).
    /// </summary>
    public static void MaterializeOnAnimator(Animator animator)
    {
        if (animator == null || animator.runtimeAnimatorController == null)
            return;

        AssertMainThread();
        AnimatorOverrideController controller = animator.runtimeAnimatorController as AnimatorOverrideController;
        if (controller == null)
            return;

        _ = controller.animationClips;

        PlayableGraph graph = PlayableGraph.Create("AoC_AnimatorMaterialize");
        try
        {
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            AnimatorControllerPlayable playable = AnimatorControllerPlayable.Create(graph, controller);
            AnimationPlayableOutput output = AnimationPlayableOutput.Create(graph, "AoC_Out", animator);
            output.SetSourcePlayable(playable);
            graph.Evaluate(0f);
        }
        finally
        {
            graph.Destroy();
        }
    }

    static void MaterializeDetached(AnimatorOverrideController controller)
    {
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

    public static AnimatorOverrideController GetOrBuildNpcLocomotionOverride(
        AnimatorOverrideController source,
        string meshStem,
        string weaponSuffix,
        Action<AnimatorOverrideController> applyLocomotionBindings) =>
        NpcLocomotionOverrideCache.Shared.GetOrBuild(source, meshStem, weaponSuffix, applyLocomotionBindings);

    /// <summary>
    /// Assign a pre-built override without leaving a dirty controller on an evaluating animator.
    /// </summary>
    public static void AssignIfChanged(Animator animator, AnimatorOverrideController built, bool forceRebind = false)
    {
        if (animator == null || built == null)
            return;
        if (animator.runtimeAnimatorController == built)
            return;

        AssertMainThread();

        bool wasEnabled = animator.enabled;
        bool wasActiveInHierarchy = animator.gameObject.activeInHierarchy;
        RuntimeAnimatorController previous = animator.runtimeAnimatorController;
        bool rebind = forceRebind || !SharesSameAnimatorControllerBase(previous, built);

        animator.enabled = false;
        try
        {
            animator.runtimeAnimatorController = built;
            if (rebind && wasActiveInHierarchy)
                animator.Rebind();
        }
        finally
        {
            animator.enabled = wasEnabled;
        }

        if (wasEnabled && wasActiveInHierarchy && animator.isActiveAndEnabled)
        {
            MaterializeOnAnimator(animator);
            animator.Update(0f);
        }
    }

    /// <summary>
    /// Independent runtime copy (never shares the source <see cref="AnimatorOverrideController"/> instance).
    /// </summary>
    public static AnimatorOverrideController CreateRuntimeWrap(RuntimeAnimatorController source)
    {
        if (source == null)
            throw new ArgumentNullException(nameof(source));

        AssertMainThread();

        AnimatorOverrideController wrap = source is AnimatorOverrideController template
            ? CloneFromTemplate(template, template.name + "_player_rt")
            : new AnimatorOverrideController(source);

        MarkDisposable(wrap);
        MaterializeOnMainThread(wrap);
        return wrap;
    }

    public static AnimatorOverrideController BuildSocialOverride(
        AnimatorOverrideController template,
        AnimationClip socialClip,
        string socialSlotName)
    {
        if (template == null)
            throw new ArgumentNullException(nameof(template));
        if (socialClip == null)
            throw new ArgumentNullException(nameof(socialClip));
        if (string.IsNullOrEmpty(socialSlotName))
            throw new ArgumentException("social slot name is required", nameof(socialSlotName));

        AssertMainThread();

        AnimatorOverrideController built = CloneFromTemplate(template, SocialRuntimeName(template));
        var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>(built.overridesCount);
        built.GetOverrides(overrides);
        bool bound = false;
        for (int i = 0; i < overrides.Count; i++)
        {
            AnimationClip original = overrides[i].Key;
            if (!InterludeSocialAnimationCatalog.IsSocialOverrideTemplateClip(original, socialSlotName))
                continue;

            built[original] = socialClip;
            bound = true;
            break;
        }

        if (!bound)
        {
            DestroyRuntimeObject(built);
            throw new InvalidOperationException(
                "[SocialAnim] could not find social override slot on animator template '" + template.name + "'.");
        }

        FinalizeOverridesAndMaterialize(built);
        MarkDisposable(built);
        return built;
    }

    /// <summary>
    /// Per-cast mob skill body clip on top of a shared immutable locomotion override (#3027).
    /// Never mutate the locomotion cache entry for a skill slot — clones first.
    /// </summary>
    public static AnimatorOverrideController BuildMobSkillBodyOverride(
        AnimatorOverrideController locomotionOverride,
        AnimationClip templateSlot,
        AnimationClip skillClip)
    {
        if (locomotionOverride == null)
            throw new ArgumentNullException(nameof(locomotionOverride));
        if (templateSlot == null)
            throw new ArgumentNullException(nameof(templateSlot));
        if (skillClip == null)
            throw new ArgumentNullException(nameof(skillClip));

        AssertMainThread();

        AnimatorOverrideController built = CloneFromTemplate(locomotionOverride, MobSkillRuntimeName(locomotionOverride));
        built[templateSlot] = skillClip;
        FinalizeOverridesAndMaterialize(built);
        MarkDisposable(built);
        return built;
    }

    internal const string MobSkillRuntimeSuffix = "_mobskill_rt";

    static string MobSkillRuntimeName(AnimatorOverrideController template)
    {
        string name = template.name ?? string.Empty;
        while (name.EndsWith(MobSkillRuntimeSuffix, StringComparison.Ordinal))
            name = name.Substring(0, name.Length - MobSkillRuntimeSuffix.Length);
        return name + MobSkillRuntimeSuffix;
    }

    /// <summary>Suffix of every runtime social override; a fixed name so repeated gestures never accumulate it.</summary>
    internal const string SocialRuntimeSuffix = "_social_rt";

    /// <summary>
    /// <c>&lt;race override&gt;_social_rt</c>. The template of the second gesture is already the previous
    /// <c>*_social_rt</c>, so an existing suffix is not appended again.
    /// </summary>
    static string SocialRuntimeName(AnimatorOverrideController template)
    {
        string name = template.name ?? string.Empty;
        while (name.EndsWith(SocialRuntimeSuffix, StringComparison.Ordinal))
            name = name.Substring(0, name.Length - SocialRuntimeSuffix.Length);
        return name + SocialRuntimeSuffix;
    }

    internal static AnimatorOverrideController CloneFromTemplate(
        AnimatorOverrideController template,
        string runtimeName)
    {
        var built = new AnimatorOverrideController(template.runtimeAnimatorController) { name = runtimeName };
        var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>(template.overridesCount);
        template.GetOverrides(pairs);
        built.ApplyOverrides(pairs);
        return built;
    }

    internal static void FinalizeOverridesAndMaterialize(AnimatorOverrideController built)
    {
        var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>(built.overridesCount);
        built.GetOverrides(pairs);
        built.ApplyOverrides(pairs);
        MaterializeOnMainThread(built);
    }

    public static bool IsSocialRuntimeController(RuntimeAnimatorController controller) =>
        controller != null
        && IsMarkedDisposable(controller)
        && controller.name != null
        && controller.name.EndsWith(SocialRuntimeSuffix, StringComparison.Ordinal);

    public static bool IsMobSkillRuntimeController(RuntimeAnimatorController controller) =>
        controller != null
        && IsMarkedDisposable(controller)
        && controller.name != null
        && controller.name.EndsWith(MobSkillRuntimeSuffix, StringComparison.Ordinal);

    public static bool IsMarkedDisposable(RuntimeAnimatorController controller) =>
        controller is AnimatorOverrideController disposable
        && s_disposableRuntimeControllerIds.Contains(disposable.GetInstanceID());

    public static void ReleaseDisposableRuntimeController(RuntimeAnimatorController controller)
    {
        if (controller is not AnimatorOverrideController disposable)
            return;
        if (!s_disposableRuntimeControllerIds.Remove(disposable.GetInstanceID()))
            return;
        DestroyRuntimeObject(disposable);
    }

    internal static void MarkDisposable(AnimatorOverrideController controller)
    {
        if (controller == null)
            return;
        s_disposableRuntimeControllerIds.Add(controller.GetInstanceID());
    }

    internal static void DestroyRuntimeObject(UnityEngine.Object obj)
    {
        if (obj == null)
            return;
#if UNITY_EDITOR
        if (!Application.isPlaying)
            UnityEngine.Object.DestroyImmediate(obj);
        else
#endif
            UnityEngine.Object.Destroy(obj);
    }

#if UNITY_EDITOR
    internal static int EditModeLiveDisposableControllerCount => s_disposableRuntimeControllerIds.Count;

    internal static int EditModeCountLivePlayerRtControllers()
    {
        int count = 0;
        Animator[] animators = Resources.FindObjectsOfTypeAll<Animator>();
        for (int i = 0; i < animators.Length; i++)
        {
            Animator animator = animators[i];
            if (animator == null || animator.runtimeAnimatorController is not AnimatorOverrideController controller)
                continue;
            if (controller.name == null || !controller.name.EndsWith("_player_rt", StringComparison.Ordinal))
                continue;
            if (IsMarkedDisposable(controller))
                count++;
        }

        return count;
    }
#endif

    static bool SharesSameAnimatorControllerBase(RuntimeAnimatorController previous, AnimatorOverrideController built)
    {
        if (previous == null || built == null)
            return false;
        if (previous is AnimatorOverrideController prevOverride)
            return prevOverride.runtimeAnimatorController == built.runtimeAnimatorController;
        return previous == built.runtimeAnimatorController;
    }
}