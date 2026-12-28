using System;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Bare-pawn rig recording and override swap matrix regressions (motion graph spawn order).
/// </summary>
public sealed class MotionGraphBareRigEditModeTests
{
    string _controllerPath;

    [TearDown]
    public void TearDown()
    {
        if (!string.IsNullOrEmpty(_controllerPath))
            UnityEditor.AssetDatabase.DeleteAsset(_controllerPath);
    }

    [Test]
    public void Equipment_mount_fbx_leaf_bone_does_not_log_gear_error_attached_renderer_does()
    {
        GameObject leafPawn = new GameObject("leaf-bone-pawn");
        GameObject gearPawn = new GameObject("gear-on-mount-pawn");
        try
        {
            Transform leafMount = new GameObject("Weapon_R_Bone").transform;
            leafMount.SetParent(leafPawn.transform, false);
            new GameObject("Weapon_R_Bone_end").transform.SetParent(leafMount, false);
            new GameObject("Bone").transform.SetParent(leafPawn.transform, false);

            Animator leafAnimator = leafPawn.AddComponent<Animator>();
            leafAnimator.avatar = AvatarBuilder.BuildGenericAvatar(leafPawn, string.Empty);
            AssignMinimalController(leafAnimator);
            MotionGraphAvatar.Ensure(leafAnimator);

            Transform gearMount = new GameObject("Weapon_R_Bone").transform;
            gearMount.SetParent(gearPawn.transform, false);
            new GameObject("Bone").transform.SetParent(gearPawn.transform, false);
            var weapon = new GameObject("weapon_mesh");
            weapon.AddComponent<MeshRenderer>();
            weapon.transform.SetParent(gearMount, false);

            Animator gearAnimator = gearPawn.AddComponent<Animator>();
            gearAnimator.avatar = AvatarBuilder.BuildGenericAvatar(gearPawn, string.Empty);
            gearAnimator.runtimeAnimatorController = leafAnimator.runtimeAnimatorController;
            gearAnimator.Rebind();
            LogAssert.Expect(LogType.Error, new Regex(@"\[MotionPipeline\].*gear already attached"));
            MotionGraphAvatar.Ensure(gearAnimator);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(leafPawn);
            UnityEngine.Object.DestroyImmediate(gearPawn);
        }
    }

    [Test]
    public void Bare_rig_records_weapon_mount_not_attached_weapon_and_rebind_after_unequip_does_not_throw()
    {
        GameObject pawn = new GameObject("bare-rig-pawn");
        try
        {
            Transform weaponMount = new GameObject("Weapon_R_Bone").transform;
            weaponMount.SetParent(pawn.transform, false);
            new GameObject("Bone").transform.SetParent(pawn.transform, false);

            Animator animator = pawn.AddComponent<Animator>();
            animator.avatar = AvatarBuilder.BuildGenericAvatar(pawn, string.Empty);
            AssignMinimalController(animator);
            MotionGraphAvatar.Ensure(animator);

            string[] paths = MotionGraphAvatar.RigPathsOf(animator);
            Assert.IsNotNull(paths);
            Assert.IsTrue(ContainsPath(paths, "Weapon_R_Bone"), "weapon mount bone belongs to the bare rig");

            var weapon = new GameObject("weapon_6");
            weapon.transform.SetParent(weaponMount, false);
            Assert.IsFalse(ContainsPath(paths, "Weapon_R_Bone/weapon_6"),
                "weapon attached after RecordRig must not appear in the recorded rig paths");

            var body = pawn.AddComponent<BaseAnimationController>();
            body.Initialize();
            pawn.SetActive(true);
            body.OnSpawnActivated();
            Assert.IsTrue(body.IsMotionGraphBound);

            UnityEngine.Object.DestroyImmediate(weapon);
            animator.Rebind();
            animator.Update(0f);
            Assert.DoesNotThrow(() => body.OnSpawnActivated());
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(pawn);
        }
    }

    [Test]
    public void SwapOverrideController_on_inactive_npc_without_graph_assigns_and_does_not_error()
    {
        GameObject pawn = new GameObject("inactive-npc");
        try
        {
            new GameObject("Bone").transform.SetParent(pawn.transform, false);
            Animator animator = pawn.AddComponent<Animator>();
            animator.avatar = AvatarBuilder.BuildGenericAvatar(pawn, string.Empty);
            AssignMinimalController(animator);
            MotionGraphAvatar.Ensure(animator);
            pawn.SetActive(false);

            AnimatorOverrideController a = WrapController(animator.runtimeAnimatorController, "npc_rt_a");
            AnimatorOverrideController b = WrapController(animator.runtimeAnimatorController, "npc_rt_b");
            var body = pawn.AddComponent<NetworkAnimationController>();
            body.Initialize();
            Assert.IsFalse(body.IsGraphAlive);

            Assert.DoesNotThrow(() => body.SwapOverrideController(a));
            Assert.AreSame(a, animator.runtimeAnimatorController);
            Assert.DoesNotThrow(() => body.SwapOverrideController(b));
            Assert.AreSame(b, animator.runtimeAnimatorController);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(pawn);
        }
    }

    [Test]
    public void SwapOverrideController_on_active_npc_with_live_graph_preserves_layer0_state()
    {
        GameObject pawn = new GameObject("active-npc");
        try
        {
            new GameObject("Bone").transform.SetParent(pawn.transform, false);
            Animator animator = pawn.AddComponent<Animator>();
            animator.avatar = AvatarBuilder.BuildGenericAvatar(pawn, string.Empty);
            AssignMinimalController(animator);
            MotionGraphAvatar.Ensure(animator);
            var body = pawn.AddComponent<NetworkAnimationController>();
            body.Initialize();
            pawn.SetActive(true);
            animator.Play("wait", 0, 0.35f);
            animator.Update(0f);
            body.OnSpawnActivated();
            Assert.IsTrue(body.IsGraphAlive);

            int hashBefore = animator.GetCurrentAnimatorStateInfo(0).fullPathHash;
            float timeBefore = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;

            AnimatorOverrideController built = WrapController(animator.runtimeAnimatorController, "npc_rt_swap");
            body.SwapOverrideController(built);

            AnimatorStateInfo afterAnim = animator.GetCurrentAnimatorStateInfo(0);
            Assert.AreEqual(hashBefore, afterAnim.fullPathHash, "animator layer0 hash preserved across swap");
            Assert.That(afterAnim.normalizedTime, Is.EqualTo(timeBefore).Within(0.05f));

            var graph = body.EditModeCastPlayable.EditModeControllerPlayable;
            AnimatorStateInfo afterGraph = graph.GetCurrentAnimatorStateInfo(0);
            Assert.AreEqual(hashBefore, afterGraph.fullPathHash, "graph layer0 hash preserved across swap");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(pawn);
        }
    }

    static bool ContainsPath(string[] paths, string relativePath)
    {
        if (paths == null)
            return false;
        for (int i = 0; i < paths.Length; i++)
        {
            if (paths[i] == relativePath)
                return true;
        }
        return false;
    }

    void AssignMinimalController(Animator animator)
    {
        _controllerPath = "Assets/Editor/EditModeTests/__tmp_bare_rig_" + Guid.NewGuid().ToString("N") + ".controller";
        var controller = AnimatorController.CreateAnimatorControllerAtPath(_controllerPath);
        AnimationClip wait = new AnimationClip { name = "wait", frameRate = 30f };
        wait.SetCurve("Bone", typeof(Transform), "localPosition.x", AnimationCurve.Linear(0f, 0f, 1f, 0.2f));
        controller.AddMotion(wait);
        animator.runtimeAnimatorController = controller;
        animator.Rebind();
    }

    static AnimatorOverrideController WrapController(RuntimeAnimatorController source, string name)
    {
        var wrap = new AnimatorOverrideController(source) { name = name };
        return wrap;
    }

    static AnimatorOverrideController LoadRaceOverride(string race) =>
        AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(
            "Assets/Resources/Data/Animations/Animator/Player/" + race + ".overrideController");

    [Test]
    public void Initialize_after_social_override_restores_original_race_controller()
    {
        AnimatorOverrideController template = LoadRaceOverride("FElf");
        Assert.IsNotNull(template);

        GameObject pawn = new GameObject("social-init");
        try
        {
            pawn.AddComponent<UserEntity>();
            new GameObject("Bone").transform.SetParent(pawn.transform, false);
            Animator animator = pawn.AddComponent<Animator>();
            animator.runtimeAnimatorController = template;
            MotionGraphAvatar.Ensure(animator);
            var body = pawn.AddComponent<NetworkAnimationController>();
            body.Initialize();
            RuntimeAnimatorController originalAfterInit = animator.runtimeAnimatorController;

            Assert.IsTrue(
                InterludeSocialAnimationCatalog.TryLoadClip(
                    CharacterRaceAnimation.FElf, "Social_nod", out AnimationClip socialClip),
                "FElf Social_nod clip");
            AnimatorOverrideController templateWrap = body.EditModeOverrideController;
            Assert.IsNotNull(templateWrap);
            AnimatorOverrideController social = AnimatorOverrideControllerRuntime.BuildSocialOverride(
                templateWrap,
                socialClip,
                InterludeSocialAnimationCatalog.SocialAnimatorStateName);
            AnimatorOverrideControllerRuntime.AssignIfChanged(animator, social, forceRebind: true);
            Assert.IsTrue(AnimatorOverrideControllerRuntime.IsSocialRuntimeController(animator.runtimeAnimatorController));

            body.Initialize();
            RuntimeAnimatorController restored = animator.runtimeAnimatorController;
            Assert.IsFalse(AnimatorOverrideControllerRuntime.IsSocialRuntimeController(restored));
            var restoredOverride = restored as AnimatorOverrideController;
            Assert.IsNotNull(restoredOverride);
            Assert.AreSame(template.runtimeAnimatorController, restoredOverride.runtimeAnimatorController,
                "Initialize must release the social runtime override and restore a race runtime wrap");
            Assert.IsTrue(restoredOverride.name.EndsWith("_player_rt", StringComparison.Ordinal));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(pawn);
        }
    }

    [Test]
    public void Initialize_on_npc_keeps_swapped_locomotion_override()
    {
        GameObject pawn = new GameObject("npc-init");
        try
        {
            new GameObject("Bone").transform.SetParent(pawn.transform, false);
            Animator animator = pawn.AddComponent<Animator>();
            animator.avatar = AvatarBuilder.BuildGenericAvatar(pawn, string.Empty);
            AssignMinimalController(animator);
            MotionGraphAvatar.Ensure(animator);
            var body = pawn.AddComponent<NetworkAnimationController>();
            body.Initialize();

            AnimatorOverrideController swapped = WrapController(animator.runtimeAnimatorController, "npc_loco_swap");
            AnimatorOverrideControllerRuntime.AssignIfChanged(animator, swapped, forceRebind: true);
            body.SwapOverrideController(swapped);

            body.Initialize();
            Assert.AreSame(swapped, animator.runtimeAnimatorController);
            Assert.AreSame(swapped, body.EditModeOverrideController);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(pawn);
        }
    }

    [Test]
    public void Initialize_on_remote_user_does_not_grow_player_rt_controller_leaks()
    {
        AnimatorOverrideController template = LoadRaceOverride("FElf");
        Assert.IsNotNull(template);

        GameObject pawn = new GameObject("remote-init-leak");
        try
        {
            pawn.AddComponent<UserEntity>();
            new GameObject("Bone").transform.SetParent(pawn.transform, false);
            Animator animator = pawn.AddComponent<Animator>();
            animator.runtimeAnimatorController = template;
            MotionGraphAvatar.Ensure(animator);
            var body = pawn.AddComponent<NetworkAnimationController>();
            body.Initialize();

            int before = AnimatorOverrideControllerRuntime.EditModeCountLivePlayerRtControllers();
            for (int i = 0; i < 10; i++)
                body.Initialize();
            int after = AnimatorOverrideControllerRuntime.EditModeCountLivePlayerRtControllers();
            Assert.AreEqual(before, after, "repeated Initialize must not accumulate disposable _player_rt controllers");
            Assert.LessOrEqual(after, 1, "remote user should own at most one live _player_rt wrap");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(pawn);
        }
    }
}