using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2124 — pooled monster Animator must not keep Death when a living entity reuses the instance.
/// </summary>
public sealed class PooledMonsterAnimatorDeathEditModeTests
{
    const string GremlinPrefabPath =
        "Assets/Resources/Data/Animations/LineageMonsters/gremlin_m00/gremlin_m00.prefab";

    ModelTable _models;
    ModelTable _savedModelsBinding;
    GameObject _poolHost;
    ObjectPoolManager _pool;
    GameObject _prototypeAsset;

    [SetUp]
    public void SetUp()
    {
        _savedModelsBinding = TablePacketServices.Models;
        _models = new ModelTable();
        _models.InitializeCharacterSpawnTables();
        TablePacketServices.Bind(models: _models);

        _prototypeAsset = AssetDatabase.LoadAssetAtPath<GameObject>(GremlinPrefabPath);
        Assert.IsNotNull(_prototypeAsset, "missing gremlin prefab at " + GremlinPrefabPath);

        _poolHost = new GameObject("object-pool");
        _pool = _poolHost.AddComponent<ObjectPoolManager>();
        _pool.pools = new System.Collections.Generic.List<ObjectPoolManager.Pool>();
        AssignPoolParent(_pool, _poolHost.transform);
        _pool.InitializePoolDictionaries();
        ObjectPoolPacketServices.Bind(_pool);
        _pool.AddPrefabToPool(ObjectType.Monster, _prototypeAsset, 1);
    }

    [TearDown]
    public void TearDown()
    {
        TablePacketServices.RestoreModelsBinding(_savedModelsBinding);
        ObjectPoolPacketServices.Bind(pool: null);
        if (_poolHost != null)
            Object.DestroyImmediate(_poolHost);
        _prototypeAsset = null;
        _pool = null;
        _models = null;
    }

    [Test]
    public void Pooled_monster_after_corpse_return_and_respawn_is_not_in_death_for_living_entity()
    {
        GameObject first = _pool.SpawnFromPool(ObjectType.Monster, _prototypeAsset);
        Assert.IsNotNull(first);
        MonsterEntity entity = first.GetComponent<MonsterEntity>();
        NetworkAnimationController animation = first.GetComponent<NetworkAnimationController>();
        Animator animator = first.GetComponentInChildren<Animator>(true);
        Assert.IsNotNull(entity);
        Assert.IsNotNull(animation);
        Assert.IsNotNull(animator);

        EnsureRuntimeState(entity);
        SimulateCorpseAnimator(first, entity, animator);
        Assert.IsTrue(entity.GetDead());
        Assert.IsTrue(entity.ActionSlot.DeathPoseHeld);
        Assert.IsTrue(IsInDeathState(animator));

        ExpectRendererMaterialRestoreLogs(first);
        Assert.IsTrue(_pool.ReturnToPool(ObjectType.Monster, first));

        GameObject second = _pool.SpawnFromPool(ObjectType.Monster, _prototypeAsset);
        Assert.AreSame(first, second, "expected the same pooled monster instance");

        entity = second.GetComponent<MonsterEntity>();
        animation = second.GetComponent<NetworkAnimationController>();
        animator = second.GetComponentInChildren<Animator>(true);

        PrepareLivingRespawn(entity);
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

    static void PrepareLivingRespawn(MonsterEntity entity)
    {
        EnsureRuntimeState(entity);
        entity.Identity = new EntityIdentity { Id = 93114, EntityType = EntityType.Monster };
        entity.SetDead(false);
        EntitySpawnShared.ResetNpcRuntimeForSpawn(entity);
        Assert.IsFalse(entity.GetDead());
    }

    static void SimulateCorpseAnimator(GameObject root, MonsterEntity entity, Animator animator)
    {
        root.SetActive(true);
        EnsureRuntimeState(entity);
        entity.SetDead(true);
        entity.ActionSlot.DeathPoseHeld = true;
        int deathHash = Animator.StringToHash(MonsterAnim.Death);
        Assert.IsTrue(animator.HasState(0, deathHash), "gremlin animator must expose death");
        animator.Play(deathHash, 0, MonsterStateDeath.HoldNorm);
        AnimPlayback.SetAnimatorSpeed(animator, 0f);
        animator.Update(0f);
        Assert.IsTrue(IsInDeathState(animator));
    }

    static bool IsInDeathState(Animator animator) =>
        animator != null && animator.GetCurrentAnimatorStateInfo(0).IsName(MonsterAnim.Death);

    static void ExpectEditModeMaterialDestroyLogs()
    {
        LogAssert.Expect(LogType.Error, new Regex("Instantiating material due to calling renderer\\.material"));
        LogAssert.Expect(LogType.Error, new Regex("Destroy may not be called from edit mode"));
    }

    static void ExpectRendererMaterialRestoreLogs(GameObject entity)
    {
        Assert.IsNotNull(entity);
        Renderer[] renderers = entity.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null)
                continue;
            ExpectEditModeMaterialDestroyLogs();
        }
    }
}