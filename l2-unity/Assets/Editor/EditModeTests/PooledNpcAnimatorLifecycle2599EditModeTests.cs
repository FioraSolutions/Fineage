using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2599 — pooled NPC / monster Animator lifecycle must never call Animator.Play / Animator.Update
/// on an inactive GameObject across ReturnToPool, SpawnFromPool, and inactive spawn initialization.
/// </summary>
public sealed class PooledNpcAnimatorLifecycle2599EditModeTests
{
    const string MonsterBasicControllerPath =
        "Assets/Resources/Data/Animations/Animator/_Template/Monster_Basic.controller";

    ModelTable _models;
    ModelTable _savedModelsBinding;
    GameObject _poolHost;
    ObjectPoolManager _pool;
    GameObject _prototype;

    [SetUp]
    public void SetUp()
    {
        _savedModelsBinding = TablePacketServices.Models;
        _models = new ModelTable();
        _models.InitializeCharacterSpawnTables();
        TablePacketServices.Bind(models: _models);

        _prototype = BuildMonsterPoolPrototype();
        _poolHost = new GameObject("object-pool-2599");
        _pool = _poolHost.AddComponent<ObjectPoolManager>();
        _pool.pools = new List<ObjectPoolManager.Pool>();
        AssignPoolParent(_pool, _poolHost.transform);
        _pool.InitializePoolDictionaries();
        ObjectPoolPacketServices.Bind(_pool);
        _pool.AddPrefabToPool(ObjectType.Monster, _prototype, 1);
    }

    [TearDown]
    public void TearDown()
    {
        TablePacketServices.RestoreModelsBinding(_savedModelsBinding);
        ObjectPoolPacketServices.Bind(pool: null);
        if (_prototype != null)
            Object.DestroyImmediate(_prototype);
        if (_poolHost != null)
            Object.DestroyImmediate(_poolHost);
        _prototype = null;
        _pool = null;
        _models = null;
    }

    [Test]
    public void ResetAnimators_on_inactive_pooled_instance_restores_speed_and_clears_death_without_warnings()
    {
        LogAssert.NoUnexpectedReceived();

        GameObject root = BuildMonsterPoolPrototype();
        try
        {
            MonsterEntity entity = root.GetComponent<MonsterEntity>();
            Animator animator = root.GetComponent<Animator>();
            EnsureRuntimeState(entity);

            root.SetActive(true);
            SimulateCorpseAnimator(entity, animator);
            root.SetActive(false);

            entity.SetDead(false);
            EntitySpawnShared.ResetNpcRuntimeForSpawn(entity);
            PooledNpcAnimatorLifecycle.ResetAnimators(root);

            Assert.AreEqual(1f, animator.speed, 0.001f, "speed must be restored even while inactive");
            Assert.IsFalse(entity.ActionSlot.DeathPoseHeld, "death pose flag must be cleared even while inactive");

            root.SetActive(true);
            PooledNpcAnimatorLifecycle.ResetAnimators(root);
            animator.Update(0f);
            Assert.IsFalse(
                animator.GetCurrentAnimatorStateInfo(0).IsName(MonsterAnim.Death),
                "re-activated instance must not remain in Death");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }

        LogAssert.NoUnexpectedReceived();
    }

    [Test]
    public void ResetAnimators_on_active_object_with_disabled_animator_restores_speed_without_warnings()
    {
        LogAssert.NoUnexpectedReceived();

        GameObject root = BuildMonsterPoolPrototype();
        try
        {
            Animator animator = root.GetComponent<Animator>();
            root.SetActive(true);
            AnimPlayback.SetAnimatorSpeed(animator, 0f);
            animator.enabled = false;

            PooledNpcAnimatorLifecycle.ResetAnimators(root);

            Assert.AreEqual(1f, animator.speed, 0.001f, "speed must be restored for disabled Animator");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }

        LogAssert.NoUnexpectedReceived();
    }

    [Test]
    public void Pooled_npc_spawn_despawn_and_inactive_init_cycles_emit_no_inactive_animator_warnings()
    {
        LogAssert.NoUnexpectedReceived();

        for (int cycle = 0; cycle < 3; cycle++)
        {
            GameObject instance = _pool.SpawnFromPool(ObjectType.Monster, _prototype);
            Assert.IsNotNull(instance, "cycle " + cycle + ": SpawnFromPool returned null");
            Assert.IsFalse(instance.activeInHierarchy, "pooled checkout starts inactive under _PoolSlot_*");

            MonsterEntity entity = instance.GetComponent<MonsterEntity>();
            NetworkAnimationController animation = instance.GetComponent<NetworkAnimationController>();
            Animator animator = instance.GetComponent<Animator>();
            EnsureRuntimeState(entity);
            entity.Identity = new EntityIdentity { Id = 94000 + cycle, EntityType = EntityType.Monster };
            entity.SetDead(false);
            EntitySpawnShared.ResetNpcRuntimeForSpawn(entity);

            // Simulate FinalizeNpcSpawnAfterInit: initialize while still inactive, then activate.
            PooledNpcAnimatorLifecycle.ResetAnimators(instance);
            animation.Initialize();
            AnimPlayback.RestoreAnimatorSpeed(animation);
            animation.SetPAtkSpeed(1f);

            ActivateForAnimatorWork(instance);
            animator.Update(0f);

            Assert.AreEqual(1f, animator.speed, 0.001f, "cycle " + cycle + ": living spawn must have speed 1");
            Assert.IsFalse(
                animator.GetCurrentAnimatorStateInfo(0).IsName(MonsterAnim.Death),
                "cycle " + cycle + ": living spawn must not start in Death");

            SimulateCorpseAnimator(entity, animator);
            Assert.IsTrue(_pool.ReturnToPool(ObjectType.Monster, instance), "cycle " + cycle + ": ReturnToPool failed");
            Assert.IsFalse(instance.activeSelf, "cycle " + cycle + ": returned instance must be inactive");
        }

        LogAssert.NoUnexpectedReceived();
    }

    [Test]
    public void ReturnToPool_on_already_inactive_corpse_then_respawn_emits_no_warnings()
    {
        LogAssert.NoUnexpectedReceived();

        GameObject first = _pool.SpawnFromPool(ObjectType.Monster, _prototype);
        Assert.IsNotNull(first);
        MonsterEntity entity = first.GetComponent<MonsterEntity>();
        NetworkAnimationController animation = first.GetComponent<NetworkAnimationController>();
        Animator animator = first.GetComponent<Animator>();
        EnsureRuntimeState(entity);

        ActivateForAnimatorWork(first);
        SimulateCorpseAnimator(entity, animator);

        // Edge case: caller deactivated the corpse before ReturnToPool.
        first.SetActive(false);
        Assert.IsTrue(_pool.ReturnToPool(ObjectType.Monster, first));

        GameObject second = _pool.SpawnFromPool(ObjectType.Monster, _prototype);
        Assert.AreSame(first, second);

        entity.SetDead(false);
        EntitySpawnShared.ResetNpcRuntimeForSpawn(entity);
        PooledNpcAnimatorLifecycle.ResetAnimators(second);
        animation.Initialize();
        ActivateForAnimatorWork(second);
        PooledNpcAnimatorLifecycle.ResetAnimators(second);
        animator.Update(0f);

        Assert.AreEqual(1f, animator.speed, 0.001f);
        Assert.IsFalse(entity.ActionSlot.DeathPoseHeld);
        Assert.IsFalse(
            animator.GetCurrentAnimatorStateInfo(0).IsName(MonsterAnim.Death),
            "respawn after inactive return must not remain in Death");

        Assert.IsTrue(_pool.ReturnToPool(ObjectType.Monster, second));
        LogAssert.NoUnexpectedReceived();
    }

    static GameObject BuildMonsterPoolPrototype()
    {
        RuntimeAnimatorController controller =
            AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MonsterBasicControllerPath);
        Assert.IsNotNull(controller, "missing " + MonsterBasicControllerPath);

        var root = new GameObject("pooled_monster_proto_2599");
        root.SetActive(false);
        Transform bone = new GameObject("Bone").transform;
        bone.SetParent(root.transform, false);

        var entity = root.AddComponent<MonsterEntity>();
        entity.Identity = new EntityIdentity { Id = 94000, EntityType = EntityType.Monster };
        root.AddComponent<NetworkAnimationController>();
        var animator = root.AddComponent<Animator>();
        Avatar avatar = AvatarBuilder.BuildGenericAvatar(root, string.Empty);
        Assert.IsNotNull(avatar, "generic avatar was not built");
        Assert.IsTrue(avatar.isValid, "generic avatar is invalid");
        animator.avatar = avatar;
        animator.runtimeAnimatorController = controller;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        root.AddComponent<PooledInstance>();
        return root;
    }

    static void AssignPoolParent(ObjectPoolManager pool, Transform parent)
    {
        var serialized = new SerializedObject(pool);
        SerializedProperty poolParent = serialized.FindProperty("poolParent");
        Assert.IsNotNull(poolParent, "ObjectPoolManager.poolParent serialized field missing");
        poolParent.objectReferenceValue = parent;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    static void EnsureRuntimeState(MonsterEntity entity)
    {
        if (entity.Status == null)
            entity.Status = new Status();
        if (entity.Stats == null)
            entity.Stats = new Stats();
    }

    static void ActivateForAnimatorWork(GameObject instance)
    {
        instance.transform.SetParent(null, true);
        instance.SetActive(true);
    }

    static void SimulateCorpseAnimator(MonsterEntity entity, Animator animator)
    {
        animator.enabled = true;
        EnsureRuntimeState(entity);
        entity.SetDead(true);
        entity.ActionSlot.DeathPoseHeld = true;
        int deathHash = Animator.StringToHash(MonsterAnim.Death);
        Assert.IsTrue(animator.HasState(0, deathHash), "Monster_Basic must expose death");
        animator.Play(deathHash, 0, MonsterStateDeath.HoldNorm);
        AnimPlayback.SetAnimatorSpeed(animator, 0f);
        animator.Update(0f);
        Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName(MonsterAnim.Death));
    }
}
