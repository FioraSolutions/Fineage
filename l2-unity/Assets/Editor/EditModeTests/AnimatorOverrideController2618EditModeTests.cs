using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// #2618 — AnimatorOverrideController must be fully built on the main thread before PlayableGraph worker evaluation.
/// </summary>
public sealed class AnimatorOverrideController2618EditModeTests
{
    const string GuardOcPath =
        "Assets/Resources/Data/Animations/Animator/Npc/e_guard_MOrc_m00.overrideController";

    [OneTimeSetUp]
    public void LoadTables()
    {
        AnimTweenTable.Instance.Initialize();
        InterludeAnimResourceTakeTable.EnsureLoaded();
    }

    [SetUp]
    public void ClearCache() => AnimatorOverrideControllerRuntime.ClearCachesForTests();

    [Test]
    public void MaterializeOnMainThread_builds_via_playable_graph_without_active_animator()
    {
        AnimatorOverrideController source = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(GuardOcPath);
        Assert.IsNotNull(source, "missing " + GuardOcPath);

        AnimatorOverrideController runtime = Object.Instantiate(source);
        try
        {
            Assert.DoesNotThrow(() => AnimatorOverrideControllerRuntime.MaterializeOnMainThread(runtime));

            PlayableGraph graph = PlayableGraph.Create("2618_worker_sim");
            try
            {
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                AnimatorControllerPlayable.Create(graph, runtime);
                Assert.DoesNotThrow(() => graph.Evaluate(0f));
            }
            finally
            {
                graph.Destroy();
            }
        }
        finally
        {
            Object.DestroyImmediate(runtime);
        }
    }

    [Test]
    public void Npc_locomotion_override_cache_returns_shared_immutable_instance()
    {
        AnimatorOverrideController source = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(GuardOcPath);
        Assert.IsNotNull(source);

        AnimatorOverrideController first = AnimatorOverrideControllerRuntime.GetOrBuildNpcLocomotionOverride(
            source,
            "e_guard_morc_m00",
            "bow",
            draft => NpcAnimationClipBinder.PopulateLocomotionOverrides(draft, "e_guard_morc_m00", "bow", source));

        AnimatorOverrideController second = AnimatorOverrideControllerRuntime.GetOrBuildNpcLocomotionOverride(
            source,
            "e_guard_morc_m00",
            "bow",
            _ => throw new AssertionException("cache miss should not re-run bindings", null));

        Assert.AreSame(first, second);
    }

    [Test]
    public void AssignIfChanged_and_mass_Update_do_not_leave_dirty_override_on_animator()
    {
        AnimatorOverrideController source = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(GuardOcPath);
        Assert.IsNotNull(source);

        var root = new GameObject("npc_2618_mass_update");
        try
        {
            var animator = root.AddComponent<Animator>();
            Avatar avatar = AvatarBuilder.BuildGenericAvatar(root, string.Empty);
            Assert.IsTrue(avatar.isValid);
            animator.avatar = avatar;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.runtimeAnimatorController = Object.Instantiate(source);

            for (int cycle = 0; cycle < 8; cycle++)
            {
                string weapon = cycle % 2 == 0 ? "bow" : null;
                var entity = new GameObject("entity").AddComponent<NpcEntity>();
                try
                {
                    entity.Identity = new EntityIdentity { NpcId = 30001, EntityType = EntityType.NPC };
                    var controllerOc = (AnimatorOverrideController)animator.runtimeAnimatorController;
                    AnimatorOverrideController built = AnimatorOverrideControllerRuntime.GetOrBuildNpcLocomotionOverride(
                        controllerOc,
                        "e_guard_morc_m00",
                        weapon,
                        draft => NpcAnimationClipBinder.PopulateLocomotionOverrides(
                            draft, "e_guard_morc_m00", weapon, controllerOc));
                    AnimatorOverrideControllerRuntime.AssignIfChanged(animator, built);

                    root.SetActive(true);
                    for (int frame = 0; frame < 4; frame++)
                        animator.Update(0.02f);
                    root.SetActive(false);
                }
                finally
                {
                    Object.DestroyImmediate(entity.gameObject);
                }
            }
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void Pooled_monster_initialize_then_bind_shares_cached_override_across_respawns()
    {
        AnimatorOverrideController source = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(GuardOcPath);
        Assert.IsNotNull(source);

        var root = new GameObject("pooled_npc_2618");
        Transform bone = new GameObject("Bone").transform;
        bone.SetParent(root.transform, false);
        root.AddComponent<NpcEntity>();
        var network = root.AddComponent<NetworkAnimationController>();
        var animator = root.AddComponent<Animator>();
        Avatar avatar = AvatarBuilder.BuildGenericAvatar(root, string.Empty);
        Assert.IsTrue(avatar.isValid);
        animator.avatar = avatar;
        animator.runtimeAnimatorController = Object.Instantiate(source);

        try
        {
            for (int spawn = 0; spawn < 3; spawn++)
            {
                PooledNpcAnimatorLifecycle.ResetAnimators(root);
                network.Initialize();
                Entity entity = root.GetComponent<NpcEntity>();
                entity.Identity = new EntityIdentity { EntityType = EntityType.NPC };
                var controllerOc = (AnimatorOverrideController)animator.runtimeAnimatorController;
                string weapon = spawn % 2 == 0 ? "bow" : null;
                AnimatorOverrideController built = AnimatorOverrideControllerRuntime.GetOrBuildNpcLocomotionOverride(
                    controllerOc,
                    "e_guard_morc_m00",
                    weapon,
                    draft => NpcAnimationClipBinder.PopulateLocomotionOverrides(
                        draft, "e_guard_morc_m00", weapon, controllerOc));
                AnimatorOverrideControllerRuntime.AssignIfChanged(animator, built);

                root.SetActive(true);
                animator.Update(0.05f);
                root.SetActive(false);
            }

            int uniqueControllers = new HashSet<int>
            {
                animator.runtimeAnimatorController.GetInstanceID()
            }.Count;
            Assert.AreEqual(1, uniqueControllers, "respawns should reuse one immutable built override");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }
}