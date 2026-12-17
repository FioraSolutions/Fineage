using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2124 — pooled monster Animator must not keep Death when a living entity reuses the instance.
/// </summary>
public sealed class PooledMonsterAnimatorDeathEditModeTests
{
    const string MonsterControllerPath =
        "Assets/Resources/Data/Animations/Animator/_Template/Monster_Basic.controller";

    GameObject _poolHost;
    ObjectPoolManager _pool;
    GameObject _prototype;

    [SetUp]
    public void SetUp()
    {
        _prototype = BuildMonsterPrototype();
        _poolHost = new GameObject("object-pool");
        _pool = _poolHost.AddComponent<ObjectPoolManager>();
        _pool.pools = new System.Collections.Generic.List<ObjectPoolManager.Pool>();
        _pool.InitializePoolDictionaries();
        ObjectPoolPacketServices.Bind(_pool);
        _pool.AddPrefabToPool(ObjectType.Monster, _prototype, 1);
    }

    [TearDown]
    public void TearDown()
    {
        ObjectPoolPacketServices.Bind(pool: null);
        if (_prototype != null)
            Object.DestroyImmediate(_prototype);
        if (_poolHost != null)
            Object.DestroyImmediate(_poolHost);
    }

    [Test]
    public void Pooled_monster_after_corpse_return_and_respawn_is_not_in_death_for_living_entity()
    {
        GameObject first = _pool.SpawnFromPool(ObjectType.Monster, _prototype);
        Assert.IsNotNull(first);
        MonsterEntity entity = first.GetComponent<MonsterEntity>();
        NetworkAnimationController animation = first.GetComponent<NetworkAnimationController>();
        Animator animator = first.GetComponent<Animator>();
        Assert.IsNotNull(entity);
        Assert.IsNotNull(animation);
        Assert.IsNotNull(animator);

        SimulateCorpseAnimator(entity, animator);
        Assert.IsTrue(entity.GetDead());
        Assert.IsTrue(entity.ActionSlot.DeathPoseHeld);
        Assert.IsTrue(IsInDeathState(animator));

        Assert.IsTrue(_pool.ReturnToPool(ObjectType.Monster, first));

        GameObject second = _pool.SpawnFromPool(ObjectType.Monster, _prototype);
        Assert.AreSame(first, second, "expected the same pooled monster instance");

        entity = second.GetComponent<MonsterEntity>();
        animation = second.GetComponent<NetworkAnimationController>();
        animator = second.GetComponent<Animator>();

        entity.Identity = new EntityIdentity { Id = 93114, EntityType = EntityType.Monster };
        entity.SetDead(false);
        EntitySpawnShared.ResetNpcRuntimeForSpawn(entity);
        Assert.IsFalse(entity.GetDead());

        EntitySpawnShared.InitializeNpcAnimation(animation);

        Assert.IsFalse(
            IsInDeathState(animator),
            "living respawn must not keep pooled Death state on the Animator");
        Assert.IsFalse(
            entity.ActionSlot.DeathPoseHeld,
            "living respawn must not inherit DeathPoseHeld from the previous corpse");

        second.SetActive(true);
        animator.Update(0.25f);

        Assert.IsFalse(
            IsInDeathState(animator),
            "Animator must leave Death after a tick once the living pawn is active");
        Assert.IsFalse(entity.ActionSlot.DeathPoseHeld);
    }

    static GameObject BuildMonsterPrototype()
    {
        RuntimeAnimatorController controller =
            AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MonsterControllerPath);
        Assert.IsNotNull(controller, "missing " + MonsterControllerPath);

        var root = new GameObject("gremlin_pool_prototype");
        root.SetActive(false);
        root.AddComponent<MonsterEntity>();
        root.AddComponent<NetworkAnimationController>();
        var animator = root.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        root.AddComponent<PooledInstance>();
        return root;
    }

    static void SimulateCorpseAnimator(MonsterEntity entity, Animator animator)
    {
        entity.SetDead(true);
        entity.ActionSlot.DeathPoseHeld = true;
        int deathHash = Animator.StringToHash(MonsterAnim.Death);
        Assert.IsTrue(animator.HasState(0, deathHash), "Monster_Basic must expose death");
        animator.Play(deathHash, 0, MonsterStateDeath.HoldNorm);
        AnimPlayback.SetAnimatorSpeed(animator, 0f);
        animator.Update(0f);
        Assert.IsTrue(IsInDeathState(animator));
    }

    static bool IsInDeathState(Animator animator) =>
        animator != null && animator.GetCurrentAnimatorStateInfo(0).IsName(MonsterAnim.Death);
}