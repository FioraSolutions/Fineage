using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2124 PlayMode — repeated kill / pool / respawn cycles must not leave living gremlins in Death.
/// Lives in Assembly-CSharp-Editor (EnterPlayMode) like other runtime animator tests.
/// </summary>
public sealed class PooledMonsterDeath2124PlayModeTests
{
    const string GremlinPrefab =
        "Assets/Resources/Data/Animations/LineageMonsters/gremlin_m00/gremlin_m00.prefab";

    ModelTable _models;
    ModelTable _savedModelsBinding;
    EditModeNpcMetaTablesBootstrap.SavedBindings _savedNpcMeta;

    [UnitySetUp]
    public IEnumerator EnterPlayMode()
    {
        yield return new EnterPlayMode();
        _savedNpcMeta = EditModeNpcMetaTablesBootstrap.CaptureBindings();
        EditModeNpcMetaTablesBootstrap.BindFreshAndInitialize();
        AnimTweenTable.Instance.Initialize();
        InterludeAnimResourceTakeTable.EnsureLoaded();
        _savedModelsBinding = TablePacketServices.Models;
        _models = new ModelTable();
        _models.InitializeCharacterSpawnTables();
        _models.BuildNpcMaterialCatalog();
        TablePacketServices.Bind(models: _models);
    }

    [UnityTearDown]
    public IEnumerator ExitPlayMode()
    {
        AbnormalAnimFreezeGate.ClearAll();
        ObjectPoolPacketServices.Bind(pool: null);
        TablePacketServices.RestoreModelsBinding(_savedModelsBinding);
        EditModeNpcMetaTablesBootstrap.RestoreBindings(_savedNpcMeta);
        _models = null;
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator Gremlin_kill_pool_respawn_cycles_keep_living_mobs_out_of_death()
    {
        GameObject prototype = AssetDatabase.LoadAssetAtPath<GameObject>(GremlinPrefab);
        Assert.IsNotNull(prototype, GremlinPrefab);

        var poolHost = new GameObject("pool-2124-playmode");
        ObjectPoolManager pool = poolHost.AddComponent<ObjectPoolManager>();
        pool.pools = new List<ObjectPoolManager.Pool>();
        AssignPoolParent(pool, poolHost.transform);
        pool.InitializePoolDictionaries();
        ObjectPoolPacketServices.Bind(pool);
        pool.AddPrefabToPool(ObjectType.Monster, prototype, 1);

        try
        {
            for (int cycle = 0; cycle < 8; cycle++)
            {
                GameObject instance = pool.SpawnFromPool(ObjectType.Monster, prototype);
                Assert.IsNotNull(instance, "cycle " + cycle);
                MonsterEntity entity = instance.GetComponentInChildren<MonsterEntity>(true);
                NetworkAnimationController animation = instance.GetComponentInChildren<NetworkAnimationController>(true);
                Animator animator = instance.GetComponentInChildren<Animator>(true);
                Assert.IsNotNull(entity);
                Assert.IsNotNull(animation);
                Assert.IsNotNull(animator);

                PrepareLiving(entity, 920_000 + cycle);
                instance.transform.SetParent(null, true);
                instance.SetActive(true);

                SimulateCorpse(entity, animator);
                animation.ApplyAbnormalMotionFreeze();
                Assert.IsTrue(pool.ReturnToPool(ObjectType.Monster, instance), "cycle " + cycle + " return");

                GameObject reused = pool.SpawnFromPool(ObjectType.Monster, prototype);
                Assert.IsNotNull(reused, "cycle " + cycle + " checkout");
                entity = reused.GetComponentInChildren<MonsterEntity>(true);
                animation = reused.GetComponentInChildren<NetworkAnimationController>(true);
                animator = reused.GetComponentInChildren<Animator>(true);
                PrepareLiving(entity, 921_000 + cycle);

                reused.transform.SetParent(poolHost.transform, false);
                reused.SetActive(false);
                EntitySpawnShared.FinalizeNpcSpawnAfterInit(
                    reused,
                    entity.Identity,
                    entity,
                    () => EntitySpawnShared.InitializeNpcAnimation(animation),
                    _ => { },
                    _ => { });

                yield return null;
                animator.Update(0.1f);
                yield return null;

                Assert.IsFalse(
                    animator.GetCurrentAnimatorStateInfo(0).IsName(MonsterAnim.Death),
                    "cycle " + cycle + ": living mob must not remain in Death");
                Assert.IsFalse(entity.ActionSlot.DeathPoseHeld, "cycle " + cycle);
                Assert.IsFalse(AbnormalAnimFreezeGate.IsFrozen(animator), "cycle " + cycle + ": petrify cleared");
                Assert.AreEqual(1f, animator.speed, 0.05f, "cycle " + cycle);
            }
        }
        finally
        {
            Object.Destroy(poolHost);
        }
    }

    [UnityTest]
    public IEnumerator Gremlin_already_dead_spawn_keeps_death_pose_across_frames()
    {
        GameObject prototype = AssetDatabase.LoadAssetAtPath<GameObject>(GremlinPrefab);
        Assert.IsNotNull(prototype);

        var poolHost = new GameObject("pool-2124-dead-playmode");
        ObjectPoolManager pool = poolHost.AddComponent<ObjectPoolManager>();
        pool.pools = new List<ObjectPoolManager.Pool>();
        AssignPoolParent(pool, poolHost.transform);
        pool.InitializePoolDictionaries();
        ObjectPoolPacketServices.Bind(pool);
        pool.AddPrefabToPool(ObjectType.Monster, prototype, 1);

        try
        {
            GameObject instance = pool.SpawnFromPool(ObjectType.Monster, prototype);
            MonsterEntity entity = instance.GetComponentInChildren<MonsterEntity>(true);
            Animator animator = instance.GetComponentInChildren<Animator>(true);
            NetworkAnimationController animation = instance.GetComponentInChildren<NetworkAnimationController>(true);

            instance.SetActive(true);
            SimulateCorpse(entity, animator);
            instance.SetActive(false);
            Assert.IsTrue(pool.ReturnToPool(ObjectType.Monster, instance));

            instance = pool.SpawnFromPool(ObjectType.Monster, prototype);
            entity = instance.GetComponentInChildren<MonsterEntity>(true);
            animation = instance.GetComponentInChildren<NetworkAnimationController>(true);
            animator = instance.GetComponentInChildren<Animator>(true);
            if (entity.Status == null)
                entity.Status = new Status();
            if (entity.Stats == null)
                entity.Stats = new Stats();
            entity.SetDead(true);
            entity.ActionSlot.DeathPoseHeld = true;

            instance.transform.SetParent(poolHost.transform, false);
            instance.SetActive(false);
            EntitySpawnShared.FinalizeNpcSpawnAfterInit(
                instance,
                entity.Identity,
                entity,
                () => EntitySpawnShared.InitializeNpcAnimation(animation),
                _ => { },
                _ => { });

            for (int frame = 0; frame < 5; frame++)
            {
                yield return null;
                Assert.IsTrue(
                    animator.GetCurrentAnimatorStateInfo(0).IsName(MonsterAnim.Death),
                    "dead spawn must stay in Death on frame " + frame);
            }
        }
        finally
        {
            Object.Destroy(poolHost);
        }
    }

    static void PrepareLiving(MonsterEntity entity, int objectId)
    {
        if (entity.Status == null)
            entity.Status = new Status();
        if (entity.Stats == null)
            entity.Stats = new Stats();
        entity.Identity = new EntityIdentity
        {
            Id = objectId,
            EntityType = EntityType.Monster,
            NpcId = 20001,
        };
        entity.SetDead(false);
        EntitySpawnShared.ResetNpcRuntimeForSpawn(entity);
    }

    static void SimulateCorpse(MonsterEntity entity, Animator animator)
    {
        if (entity.Status == null)
            entity.Status = new Status();
        if (entity.Stats == null)
            entity.Stats = new Stats();
        entity.SetDead(true);
        entity.ActionSlot.DeathPoseHeld = true;
        int deathHash = Animator.StringToHash(MonsterAnim.Death);
        animator.Play(deathHash, 0, MonsterStateDeath.HoldNorm);
        AnimPlayback.SetAnimatorSpeed(animator, 0f);
        animator.Update(0f);
    }

    static void AssignPoolParent(ObjectPoolManager pool, Transform parent)
    {
        var serialized = new SerializedObject(pool);
        SerializedProperty poolParent = serialized.FindProperty("poolParent");
        Assert.IsNotNull(poolParent, "ObjectPoolManager.poolParent serialized field missing");
        poolParent.objectReferenceValue = parent;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}