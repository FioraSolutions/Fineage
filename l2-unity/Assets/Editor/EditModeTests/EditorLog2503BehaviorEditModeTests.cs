using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>#2503 behavioral coverage: pooled Animator lifecycle, NPC idle bootstrap, sky multipass mesh.</summary>
public sealed class EditorLog2503BehaviorEditModeTests
{
    const string MonsterBasicControllerPath =
        "Assets/Resources/Data/Animations/Animator/_Template/Monster_Basic.controller";
    const string NpcOverrideControllerPath =
        "Assets/Resources/Data/Animations/Animator/Npc/e_trader_FOrc_m00.overrideController";

    [Test]
    public void Pooled_reset_on_inactive_hierarchy_does_not_log_inactive_animator_warnings()
    {
        LogAssert.NoUnexpectedReceived();

        var root = new GameObject("pooled_npc_inactive");
        root.SetActive(false);

        RuntimeAnimatorController controller =
            AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MonsterBasicControllerPath);
        Assert.IsNotNull(controller, "missing " + MonsterBasicControllerPath);

        var animator = root.AddComponent<Animator>();
        Avatar avatar = AvatarBuilder.BuildGenericAvatar(root, string.Empty);
        Assert.IsNotNull(avatar, "generic avatar was not built");
        Assert.IsTrue(avatar.isValid, "generic avatar is invalid");
        animator.avatar = avatar;
        animator.runtimeAnimatorController = controller;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        root.SetActive(true);
        int deathHash = Animator.StringToHash(MonsterAnim.Death);
        Assert.IsTrue(animator.HasState(0, deathHash), "Monster_Basic must expose death");
        animator.Play(deathHash, 0, 0.5f);
        animator.Update(0f);
        root.SetActive(false);

        PooledNpcAnimatorLifecycle.ResetAnimators(root);

        root.SetActive(true);
        animator.Update(0f);
        Assert.IsFalse(
            animator.GetCurrentAnimatorStateInfo(0).IsName(MonsterAnim.Death),
            "reset must leave Death before the instance is handed to a living pawn");

        Object.DestroyImmediate(root);
        LogAssert.NoUnexpectedReceived();
    }

    [Test]
    public void Npc_idle_bootstrap_skips_Animator_Update_while_spawn_root_is_inactive()
    {
        LogAssert.NoUnexpectedReceived();

        var root = new GameObject("npc_idle_inactive");
        root.SetActive(false);

        RuntimeAnimatorController controller =
            AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(NpcOverrideControllerPath);
        Assert.IsNotNull(controller, "missing " + NpcOverrideControllerPath);

        var entity = root.AddComponent<Entity>();
        entity.Identity = new EntityIdentity { NpcId = 1, EntityType = EntityType.NPC };

        var animation = root.AddComponent<NetworkAnimationController>();
        var animator = root.AddComponent<Animator>();
        Avatar avatar = AvatarBuilder.BuildGenericAvatar(root, string.Empty);
        Assert.IsTrue(avatar != null && avatar.isValid);
        animator.avatar = avatar;
        animator.runtimeAnimatorController = controller;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        NpcIdleAnimationBootstrap.Apply(animation, entity);

        root.SetActive(true);
        NpcIdleAnimationBootstrap.Apply(animation, entity);
        Assert.IsTrue(
            animator.GetCurrentAnimatorStateInfo(0).IsName("wait"),
            "active spawn must start the base wait state");

        Object.DestroyImmediate(root);
        LogAssert.NoUnexpectedReceived();
    }

    [Test]
    public void Sky_cap_mesh_builds_one_submesh_per_material_pass_without_read_write_on_import()
    {
        Mesh source = Resources.Load<Mesh>("Data/StaticMeshes/L2Sky_S/L2sky_sp01");
        Assert.IsNotNull(source, "missing L2sky_sp01 package mesh");
        Assert.IsTrue(
            source.isReadable,
            "L2sky_sp01 is allowlisted readable: L2CloudSimple.BuildMultiPassMesh reads colors/triangles at runtime");

        const int passes = 2;
        Mesh built = L2CloudSimple.EditorBuildMultiPassMesh(source, passes);
        Assert.IsNotNull(built);
        Assert.AreEqual(passes, built.subMeshCount);
        Assert.Greater(built.GetTriangles(0).Length, 0);
        Assert.Greater(built.GetTriangles(1).Length, 0);
        Object.DestroyImmediate(built);
    }
}