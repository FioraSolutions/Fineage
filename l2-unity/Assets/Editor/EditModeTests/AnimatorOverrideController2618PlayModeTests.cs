using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2618 PlayMode — active Animator + worker PrepareFrame path on Unity 6000.x.
/// </summary>
public sealed class AnimatorOverrideController2618PlayModeTests
{
    const string GuardOcPath =
        "Assets/Resources/Data/Animations/Animator/Npc/e_guard_MOrc_m00.overrideController";

    [UnitySetUp]
    public IEnumerator EnterPlayMode()
    {
        yield return new EnterPlayMode();
    }

    [UnityTearDown]
    public IEnumerator ExitPlayMode()
    {
        NpcLocomotionOverrideCache.Shared.ClearAndDestroyAll();
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator Town_teleport_burst_swaps_immutable_overrides_on_live_animators_without_errors()
    {
        AnimTweenTable.Instance.Initialize();
        InterludeAnimResourceTakeTable.EnsureLoaded();

        AnimatorOverrideController source = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(GuardOcPath);
        Assert.IsNotNull(source, "missing " + GuardOcPath);

        var npcRoots = new List<GameObject>(8);
        try
        {
            for (int i = 0; i < 8; i++)
            {
                var root = new GameObject("npc_burst_" + i);
                Transform bone = new GameObject("Bone").transform;
                bone.SetParent(root.transform, false);
                var animator = root.AddComponent<Animator>();
                Avatar avatar = AvatarBuilder.BuildGenericAvatar(root, string.Empty);
                Assert.IsTrue(avatar.isValid);
                animator.avatar = avatar;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.runtimeAnimatorController = Object.Instantiate(source);
                root.SetActive(true);
                npcRoots.Add(root);
            }

            var builtPerNpc = new AnimatorOverrideController[npcRoots.Count];
            for (int frame = 0; frame < 32; frame++)
            {
                for (int i = 0; i < npcRoots.Count; i++)
                {
                    GameObject root = npcRoots[i];
                    Animator animator = root.GetComponent<Animator>();
                    if (builtPerNpc[i] == null)
                    {
                        var template = (AnimatorOverrideController)animator.runtimeAnimatorController;
                        builtPerNpc[i] = AnimatorOverrideControllerRuntime.GetOrBuildNpcLocomotionOverride(
                            template,
                            "e_guard_morc_m00",
                            null,
                            draft => NpcAnimationClipBinder.PopulateLocomotionOverrides(
                                draft, "e_guard_morc_m00", null, template));
                    }

                    AnimatorOverrideControllerRuntime.AssignIfChanged(animator, builtPerNpc[i]);
                    animator.Update(0.016f);
                }

                yield return null;
            }
        }
        finally
        {
            for (int i = 0; i < npcRoots.Count; i++)
            {
                if (npcRoots[i] != null)
                    Object.Destroy(npcRoots[i]);
            }
        }
    }
}