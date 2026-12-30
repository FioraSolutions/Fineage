using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Pooled NPC/monster checkout runs <see cref="PooledNpcAnimatorLifecycle.ResetAnimators"/> before spawn binds
/// <see cref="NpcEntity.NpcData"/> / <see cref="EntityIdentity"/>. Pick volume must not be recomputed in that window.
/// </summary>
public sealed class PooledNpcPickVolumeCheckoutEditModeTests
{
    const string GremlinPrefab =
        "Assets/Resources/Data/Animations/LineageMonsters/gremlin_m00/gremlin_m00.prefab";
    const string NpcgrpPath = "Assets/StreamingAssets/Data/Meta/Npcgrp_Classic.txt";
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

        _poolHost = new GameObject("object-pool-pick-checkout");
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
        _prototype = null;
        _pool = null;
        _models = null;
    }

    [Test]
    public void SpawnFromPool_with_stale_npcdata_and_unbound_identity_does_not_log_npc_pick_volume_id_zero()
    {
        LogAssert.NoUnexpectedReceived();

        GameObject first = _pool.SpawnFromPool(ObjectType.Monster, _prototype);
        MonsterEntity entity = RequireMonster(first);
        EnsureRuntime(entity);
        entity.NpcData = new NpcData(new NpcName { Name = "gremlin" }, _gremlinGrp);
        entity.Identity = new EntityIdentity
        {
            Id = 501001,
            EntityType = EntityType.Monster,
            NpcId = GremlinNpcId,
        };
        SetDeadWithoutPickSync(entity, dead: false);

        ActivateOffPool(first);
        SimulateCorpseAnimator(entity, RequireAnimator(first));
        Assert.IsTrue(_pool.ReturnToPool(ObjectType.Monster, first));

        // Simulate instance state at checkout before MonsterSpawner binds the next spawn request.
        entity.NpcData = new NpcData(new NpcName { Name = "gremlin" }, _gremlinGrp);
        entity.Identity = new EntityIdentity { Id = 0, EntityType = EntityType.Monster, NpcId = 0 };
        SetDeadWithoutPickSync(entity, dead: false);

        GameObject second = _pool.SpawnFromPool(ObjectType.Monster, _prototype);
        Assert.AreSame(first, second, "expected pooled gremlin reuse");

        LogAssert.NoUnexpectedReceived();
    }

    /// <summary>
    /// Spawner-bind regression only: checkout leaves <see cref="Entity.GetDead"/> true on a corpse,
    /// so the fix under test (no pick sync in <c>PrepareLivingAnimatorReuse</c>) is not exercised here;
    /// restoration goes through <see cref="Entity.SetDead"/> and explicit <see cref="EntitySpawnShared.ApplyNpcPickVolume"/>.
    /// </summary>
    [Test]
    public void Living_reuse_after_corpse_pool_cycle_restores_standing_pick_after_spawner_bind()
    {
        GameObject first = _pool.SpawnFromPool(ObjectType.Monster, _prototype);
        MonsterEntity entity = RequireMonster(first);
        PrepareLivingEntity(entity, _gremlinGrp, 501101);

        ActivateOffPool(first);
        EntitySpawnShared.EnsureEntityClickArea(first);
        ExpectEditModeSkinnedMeshDestroyLogs(first);
        EntitySpawnShared.ApplyNpcPickVolume(first, entity, _gremlinGrp);
        float livingPickHeight = PickBox(first).bounds.size.y;

        Animator animator = RequireAnimator(first);
        SimulateCorpseAnimator(entity, animator);
        EntitySpawnShared.ApplyNpcCorpsePickVolume(first, entity, _gremlinGrp);
        Physics.SyncTransforms();
        float corpsePickHeight = PickBox(first).bounds.size.y;
        Assert.Less(corpsePickHeight, livingPickHeight, "corpse pick must be flatter than standing");

        Assert.IsTrue(_pool.ReturnToPool(ObjectType.Monster, first));

        GameObject second = _pool.SpawnFromPool(ObjectType.Monster, _prototype);
        Assert.AreSame(first, second);

        entity = second.GetComponent<MonsterEntity>();
        ExpectEditModeSkinnedMeshDestroyLogs(second);
        BindLivingSpawn(entity, _gremlinGrp, 501102);
        EntitySpawnShared.ApplyNpcPickVolume(second, entity, _gremlinGrp);

        Assert.Greater(PickBox(second).bounds.size.y, corpsePickHeight * 1.2f);
        Assert.Greater(PickBox(second).bounds.size.y, livingPickHeight * 0.85f);
    }

    static void BindLivingSpawn(MonsterEntity entity, Npcgrp grp, int objectId)
    {
        EnsureRuntime(entity);
        entity.NpcData = new NpcData(new NpcName { Name = "gremlin" }, grp);
        entity.Identity = new EntityIdentity
        {
            Id = objectId,
            EntityType = EntityType.Monster,
            NpcId = GremlinNpcId,
        };
        entity.SetDead(false);
        EntitySpawnShared.ResetNpcRuntimeForSpawn(entity);
    }

    static void PrepareLivingEntity(MonsterEntity entity, Npcgrp grp, int objectId)
    {
        EnsureRuntime(entity);
        entity.NpcData = new NpcData(new NpcName { Name = "gremlin" }, grp);
        entity.Identity = new EntityIdentity
        {
            Id = objectId,
            EntityType = EntityType.Monster,
            NpcId = GremlinNpcId,
        };
        entity.SetDead(false);
        EntitySpawnShared.ResetNpcRuntimeForSpawn(entity);
        EntitySpawnShared.EnsureEntityClickArea(entity.gameObject);
    }

    static readonly Regex EditModeDestroyErrorRegex = new Regex("Destroy may not be called from edit mode");

    /// <summary>
    /// <see cref="NpcPickVolumeBounds"/> bakes skinned meshes with <c>Object.Destroy</c>, which Unity logs as an error in EditMode.
    /// </summary>
    static void ExpectEditModeSkinnedMeshDestroyLogs(GameObject root, int waitSamples = 8)
    {
        Renderer[] bodies = NpcPickVolumeBounds.CollectBodyRenderers(root);
        int skinned = 0;
        for (int i = 0; i < bodies.Length; i++)
        {
            if (bodies[i] is SkinnedMeshRenderer)
                skinned++;
        }

        int iterations = Mathf.Max(1, waitSamples) + 1;
        for (int i = 0; i < skinned * iterations; i++)
            LogAssert.Expect(LogType.Error, EditModeDestroyErrorRegex);
    }

    static void SetDeadWithoutPickSync(MonsterEntity entity, bool dead)
    {
        var serialized = new SerializedObject(entity);
        SerializedProperty deadProp = serialized.FindProperty("_dead");
        Assert.IsNotNull(deadProp, "Entity._dead serialized field missing");
        deadProp.boolValue = dead;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        if (dead && entity.Status != null)
            entity.Status.SetHp(0);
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
    }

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