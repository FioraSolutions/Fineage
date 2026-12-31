using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2124 — full pool respawn chain must not leave a living mob in <see cref="MonsterAnim.Death"/>
/// (including pre-inactive corpse return, petrify/corpse pick cleanup, and already-dead spawn).
/// </summary>
public sealed class PooledMonsterDeath2124EditModeTests
{
    const string GremlinPrefab =
        "Assets/Resources/Data/Animations/LineageMonsters/gremlin_m00/gremlin_m00.prefab";
    const string NpcgrpPath = "Assets/StreamingAssets/Data/Meta/Npcgrp.txt";
    const int GremlinNpcId = 20001;

    ModelTable _models;
    ModelTable _savedModelsBinding;
    GameObject _poolHost;
    ObjectPoolManager _pool;
    GameObject _prototype;
    Npcgrp _gremlinGrp;

    [SetUp]
    public void SetUp()
    {
        NpcPickVolumeBounds.ClearForTests();
        InterludeAnimResourceTakeTable.EnsureLoaded();

        _savedModelsBinding = TablePacketServices.Models;
        _models = new ModelTable();
        _models.InitializeCharacterSpawnTables();
        TablePacketServices.Bind(models: _models);

        _gremlinGrp = LoadNpcgrpRow(GremlinNpcId);
        _prototype = AssetDatabase.LoadAssetAtPath<GameObject>(GremlinPrefab);
        Assert.IsNotNull(_prototype, GremlinPrefab);

        _poolHost = new GameObject("object-pool-2124");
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
        if (_poolHost != null)
            Object.DestroyImmediate(_poolHost);
        NpcPickVolumeBounds.ClearForTests();
        AbnormalAnimFreezeGate.ClearAll();
        _prototype = null;
        _pool = null;
        _models = null;
    }

    [Test]
    public void Gremlin_pool_finalize_chain_after_corpse_return_is_not_in_death_for_living_entity()
    {
        RunLivingReuseFinalizeChain(deactivateCorpseBeforeReturn: false);
    }

    [Test]
    public void Gremlin_pool_finalize_chain_after_inactive_corpse_return_is_not_in_death()
    {
        RunLivingReuseFinalizeChain(deactivateCorpseBeforeReturn: true);
    }

    [Test]
    public void Gremlin_already_dead_finalize_keeps_death_pose_and_skips_wait_bootstrap()
    {
        LogAssert.NoUnexpectedReceived();

        GameObject first = _pool.SpawnFromPool(ObjectType.Monster, _prototype);
        MonsterEntity entity = RequireMonster(first);
        Animator animator = RequireAnimator(first);
        NetworkAnimationController animation = RequireAnimation(first);

        ActivateOffPool(first);
        SimulateCorpseAnimator(entity, animator);
        first.SetActive(false);
        Assert.IsTrue(_pool.ReturnToPool(ObjectType.Monster, first));

        GameObject second = _pool.SpawnFromPool(ObjectType.Monster, _prototype);
        Assert.AreSame(first, second);
        entity = second.GetComponent<MonsterEntity>();
        animation = RequireAnimation(second);
        animator = RequireAnimator(second);
        PrepareDeadSpawn(entity);
        Assert.IsTrue(IsInDeathState(animator), "precondition: pooled instance still holds Death while inactive");

        FinalizeMonsterSpawn(second, entity, animation, _poolHost.transform);

        Assert.IsTrue(entity.GetDead());
        Assert.IsTrue(IsInDeathState(animator), "already-dead spawn must remain in Death, not wait/idle");
        LogAssert.NoUnexpectedReceived();
    }

    [Test]
    public void Gremlin_living_reuse_clears_petrify_freeze_and_restores_standing_pick_volume()
    {
        GameObject first = _pool.SpawnFromPool(ObjectType.Monster, _prototype);
        MonsterEntity entity = RequireMonster(first);
        NetworkAnimationController animation = RequireAnimation(first);
        Animator animator = RequireAnimator(first);
        PrepareLivingEntity(entity, 212401);

        ActivateOffPool(first);
        EntitySpawnShared.EnsureEntityClickArea(first);
        EntitySpawnShared.ApplyNpcPickVolume(first, entity, _gremlinGrp);
        float livingPickHeight = PickBox(first).bounds.size.y;

        KillViaCorpsePick(entity, first, _gremlinGrp);
        float corpsePickHeight = PickBox(first).bounds.size.y;
        Assert.Less(corpsePickHeight, livingPickHeight * 0.65f);

        animation.ApplyAbnormalMotionFreeze();
        Assert.AreEqual(0f, animator.speed, 0.0001f);
        Assert.IsTrue(AbnormalAnimFreezeGate.IsFrozen(animator));

        Assert.IsTrue(_pool.ReturnToPool(ObjectType.Monster, first));

        GameObject second = _pool.SpawnFromPool(ObjectType.Monster, _prototype);
        PrepareLivingEntity(entity, 212402);
        FinalizeMonsterSpawn(second, entity, RequireAnimation(second), _poolHost.transform);

        animator = RequireAnimator(second);
        Assert.IsFalse(AbnormalAnimFreezeGate.IsFrozen(animator));
        Assert.AreEqual(1f, animator.speed, 0.001f);
        Assert.Greater(PickBox(second).bounds.size.y, corpsePickHeight * 1.2f);
        Assert.IsFalse(IsInDeathState(animator));
    }

    void RunLivingReuseFinalizeChain(bool deactivateCorpseBeforeReturn)
    {
        LogAssert.NoUnexpectedReceived();

        GameObject first = _pool.SpawnFromPool(ObjectType.Monster, _prototype);
        MonsterEntity entity = RequireMonster(first);
        NetworkAnimationController animation = RequireAnimation(first);
        Animator animator = RequireAnimator(first);
        PrepareLivingEntity(entity, 212410);

        ActivateOffPool(first);
        SimulateCorpseAnimator(entity, animator);
        Assert.IsTrue(IsInDeathState(animator));

        if (deactivateCorpseBeforeReturn)
            first.SetActive(false);

        Assert.IsTrue(_pool.ReturnToPool(ObjectType.Monster, first));

        GameObject second = _pool.SpawnFromPool(ObjectType.Monster, _prototype);
        Assert.AreSame(first, second, "expected pooled gremlin instance reuse");
        entity = second.GetComponent<MonsterEntity>();
        animation = RequireAnimation(second);
        animator = RequireAnimator(second);
        PrepareLivingEntity(entity, 212411);

        FinalizeMonsterSpawn(second, entity, animation, _poolHost.transform);

        animator.Update(0.25f);
        Assert.IsFalse(IsInDeathState(animator), "living reuse must leave Death after finalize + tick");
        Assert.IsFalse(entity.ActionSlot.DeathPoseHeld);
        LogAssert.NoUnexpectedReceived();
    }

    static void FinalizeMonsterSpawn(
        GameObject instance,
        MonsterEntity entity,
        NetworkAnimationController animation,
        Transform poolParent)
    {
        instance.transform.SetParent(poolParent, false);
        instance.SetActive(false);

        EntitySpawnShared.FinalizeNpcSpawnAfterInit(
            instance,
            entity.Identity,
            entity,
            () => EntitySpawnShared.InitializeNpcAnimation(animation),
            _ => { },
            _ => { });
    }

    void PrepareLivingEntity(MonsterEntity entity, int objectId)
    {
        EnsureRuntime(entity);
        entity.NpcData = new NpcData(new NpcName { Name = "gremlin" }, _gremlinGrp);
        entity.Identity = new EntityIdentity
        {
            Id = objectId,
            EntityType = EntityType.Monster,
            NpcId = GremlinNpcId,
        };
        entity.SetDead(false);
        EntitySpawnShared.ResetNpcRuntimeForSpawn(entity);
        EntitySpawnShared.EnsureEntityClickArea(entity.gameObject);
        Assert.IsFalse(entity.GetDead());
    }

    static void PrepareDeadSpawn(MonsterEntity entity)
    {
        EnsureRuntime(entity);
        entity.SetDead(true);
        entity.ActionSlot.DeathPoseHeld = true;
    }

    static void KillViaCorpsePick(MonsterEntity entity, GameObject root, Npcgrp grp)
    {
        EntityActionVisual.PlayDeath(entity, alreadyCorpse: false);
        EntitySpawnShared.ApplyNpcCorpsePickVolume(root, entity, grp);
        Physics.SyncTransforms();
        Assert.IsTrue(entity.GetDead());
    }

    static BoxCollider PickBox(GameObject go)
    {
        Transform area = go.transform.Find(EntitySpawnShared.ClickAreaName);
        Assert.IsNotNull(area, "click_area missing");
        return area.GetComponent<BoxCollider>();
    }

    static MonsterEntity RequireMonster(GameObject go)
    {
        MonsterEntity entity = go.GetComponent<MonsterEntity>();
        if (entity == null)
            entity = go.GetComponentInChildren<MonsterEntity>(true);
        Assert.IsNotNull(entity);
        return entity;
    }

    static NetworkAnimationController RequireAnimation(GameObject go)
    {
        NetworkAnimationController animation = go.GetComponentInChildren<NetworkAnimationController>(true);
        Assert.IsNotNull(animation);
        return animation;
    }

    static Animator RequireAnimator(GameObject go)
    {
        Animator animator = go.GetComponentInChildren<Animator>(true);
        Assert.IsNotNull(animator);
        return animator;
    }

    static void ActivateOffPool(GameObject instance)
    {
        instance.transform.SetParent(null, true);
        instance.SetActive(true);
    }

    static void SimulateCorpseAnimator(MonsterEntity entity, Animator animator)
    {
        animator.enabled = true;
        EnsureRuntime(entity);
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

    static void EnsureRuntime(MonsterEntity entity)
    {
        if (entity.Status == null)
            entity.Status = new Status();
        if (entity.Stats == null)
            entity.Stats = new Stats();
    }

    static void AssignPoolParent(ObjectPoolManager pool, Transform parent)
    {
        var serialized = new SerializedObject(pool);
        SerializedProperty poolParent = serialized.FindProperty("poolParent");
        Assert.IsNotNull(poolParent, "ObjectPoolManager.poolParent serialized field missing");
        poolParent.objectReferenceValue = parent;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    static Npcgrp LoadNpcgrpRow(int npcId)
    {
        foreach (string line in File.ReadAllLines(NpcgrpPath))
        {
            Match id = Regex.Match(line, @"npc_id=(\d+)");
            if (!id.Success || int.Parse(id.Groups[1].Value) != npcId)
                continue;
            var grp = new Npcgrp { NpcId = npcId };
            Match cls = Regex.Match(line, @"class_name=\[([^\]]*)\]");
            grp.ClassName = cls.Success ? cls.Groups[1].Value : null;
            Match mesh = Regex.Match(line, @"mesh_name=\[([^\]]*)\]");
            grp.Mesh = mesh.Success ? mesh.Groups[1].Value : null;
            Match r = Regex.Match(line, @"collision_radius=([-\d.]+)");
            Match h = Regex.Match(line, @"collision_height=([-\d.]+)");
            grp.CollisionRadius = r.Success
                ? float.Parse(r.Groups[1].Value, CultureInfo.InvariantCulture) / L2WorldUnits.UuPerMeter
                : 0f;
            grp.CollisionHeight = h.Success
                ? float.Parse(h.Groups[1].Value, CultureInfo.InvariantCulture) / L2WorldUnits.UuPerMeter
                : 0f;
            return grp;
        }

        Assert.Fail("npcgrp row " + npcId + " not found");
        return null;
    }
}