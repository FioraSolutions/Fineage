using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #3117 — per-npcgrp spawn-time skin materials on pooled instances (sharedMaterials, fade cleanup).
/// </summary>
public sealed class NpcSpawnSkinMaterials3117EditModeTests
{
    const string FoxPrefab =
        "Assets/Resources/Data/Animations/LineageMonsters/fox_m00/fox_m00.prefab";
    const int FoxNpcId = 20091;
    const int KeltirNpcId = 20532;

    ModelTable _models;
    ModelTable _savedModelsBinding;
    EditModeNpcMetaTablesBootstrap.SavedBindings _savedNpcMeta;
    GameObject _poolHost;
    ObjectPoolManager _pool;
    GameObject _prototype;
    Npcgrp _foxGrp;
    Npcgrp _keltirGrp;

    [SetUp]
    public void SetUp()
    {
        ArmorMaterialSlots.ResetReportedForTests();
        _savedNpcMeta = EditModeNpcMetaTablesBootstrap.CaptureBindings();
        EditModeNpcMetaTablesBootstrap.BindFreshAndInitialize();
        _savedModelsBinding = TablePacketServices.Models;
        _models = new ModelTable();
        _models.InitializeCharacterSpawnTables();
        _models.BuildNpcMaterialCatalog();
        TablePacketServices.Bind(models: _models);

        Assert.IsTrue(TablePacketServices.NpcGrps.Npcgrps.TryGetValue(FoxNpcId, out _foxGrp));
        Assert.IsTrue(TablePacketServices.NpcGrps.Npcgrps.TryGetValue(KeltirNpcId, out _keltirGrp));

        _prototype = AssetDatabase.LoadAssetAtPath<GameObject>(FoxPrefab);
        Assert.IsNotNull(_prototype, FoxPrefab);

        _poolHost = new GameObject("object-pool-3117");
        _pool = _poolHost.AddComponent<ObjectPoolManager>();
        _pool.pools = new List<ObjectPoolManager.Pool>();
        AssignPoolParent(_pool, _poolHost.transform);
        _pool.InitializePoolDictionaries();
        ObjectPoolPacketServices.Bind(_pool);
        _pool.AddPrefabToPool(ObjectType.Monster, _prototype, 2);
    }

    [TearDown]
    public void TearDown()
    {
        TablePacketServices.RestoreModelsBinding(_savedModelsBinding);
        EditModeNpcMetaTablesBootstrap.RestoreBindings(_savedNpcMeta);
        ObjectPoolPacketServices.Bind(pool: null);
        if (_poolHost != null)
            Object.DestroyImmediate(_poolHost);
        _prototype = null;
        _pool = null;
        _models = null;
    }

    [Test]
    public void Keltir_20532_uses_keltir_t00_and_fox_20091_uses_fox_t00()
    {
        GameObject keltir = SpawnSkinnedInactive(KeltirNpcId, _keltirGrp);
        GameObject fox = SpawnSkinnedInactive(FoxNpcId, _foxGrp);
        AssertPrimaryMaterialNameContains(keltir, "keltir_t00");
        AssertPrimaryMaterialNameContains(fox, "fox_t00");
    }

    [Test]
    public void Pool_reuse_fox_keltir_fox_keeps_correct_shared_materials()
    {
        LogAssert.NoUnexpectedReceived();

        GameObject go = _pool.SpawnFromPool(ObjectType.Monster, _prototype);
        ApplySkin(go, FoxNpcId, _foxGrp);
        AssertPrimaryMaterialNameContains(go, "fox_t00");
        Assert.IsTrue(_pool.ReturnToPool(ObjectType.Monster, go));

        go = _pool.SpawnFromPool(ObjectType.Monster, _prototype);
        ApplySkin(go, KeltirNpcId, _keltirGrp);
        AssertPrimaryMaterialNameContains(go, "keltir_t00");
        Assert.IsTrue(_pool.ReturnToPool(ObjectType.Monster, go));

        go = _pool.SpawnFromPool(ObjectType.Monster, _prototype);
        ApplySkin(go, FoxNpcId, _foxGrp);
        AssertPrimaryMaterialNameContains(go, "fox_t00");
    }

    [Test]
    public void Fox_fade_out_pool_keltir_spawn_clears_fade_and_uses_keltir_t00()
    {
        LogAssert.NoUnexpectedReceived();

        GameObject go = _pool.SpawnFromPool(ObjectType.Monster, _prototype);
        ApplySkin(go, FoxNpcId, _foxGrp);
        go.SetActive(true);

        MonsterEntity entity = RequireMonster(go);
        var fade = new L2ActorFade();
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(
            "Instantiating material due to calling renderer\\.material"));
        Assert.IsTrue(fade.TryBegin(entity, 0, out Renderer[] _, out Material[][] _, out Material[][] _));

        go.SetActive(false);
        Assert.IsTrue(_pool.ReturnToPool(ObjectType.Monster, go));

        go = _pool.SpawnFromPool(ObjectType.Monster, _prototype);
        ApplySkin(go, KeltirNpcId, _keltirGrp);
        go.SetActive(true);

        AssertPrimaryMaterialNameContains(go, "keltir_t00");
        AssertSharedActorAlpha(go, 1f);
    }

    [Test]
    public void Two_instances_same_mesh_different_npcgrp_textures_show_distinct_materials()
    {
        GameObject fox = _pool.SpawnFromPool(ObjectType.Monster, _prototype);
        GameObject keltir = _pool.SpawnFromPool(ObjectType.Monster, _prototype);
        ApplySkin(fox, FoxNpcId, _foxGrp);
        ApplySkin(keltir, KeltirNpcId, _keltirGrp);

        Material foxMat = PrimarySharedMaterial(fox);
        Material keltirMat = PrimarySharedMaterial(keltir);
        Assert.IsNotNull(foxMat);
        Assert.IsNotNull(keltirMat);
        Assert.AreNotSame(foxMat, keltirMat);
        AssertPrimaryMaterialNameContains(fox, "fox_t00");
        AssertPrimaryMaterialNameContains(keltir, "keltir_t00");
    }

    static void ApplySkin(GameObject go, int npcId, Npcgrp grp) =>
        NpcSpawnSkinMaterials.Apply(go, npcId, grp, TablePacketServices.Models);

    static GameObject SpawnSkinnedInactive(int npcId, Npcgrp grp)
    {
        GameObject prototype = AssetDatabase.LoadAssetAtPath<GameObject>(FoxPrefab);
        GameObject instance = Object.Instantiate(prototype);
        instance.SetActive(false);
        ApplySkin(instance, npcId, grp);
        return instance;
    }

    static Material PrimarySharedMaterial(GameObject go)
    {
        SkinnedMeshRenderer smr = go.GetComponentInChildren<SkinnedMeshRenderer>(true);
        return smr != null ? smr.sharedMaterial : null;
    }

    static void AssertPrimaryMaterialNameContains(GameObject go, string token)
    {
        Material mat = PrimarySharedMaterial(go);
        Assert.IsNotNull(mat, token);
        Assert.IsTrue(
            mat.name.IndexOf(token, System.StringComparison.OrdinalIgnoreCase) >= 0,
            "expected material name to contain '" + token + "' but got '" + mat.name + "'");
    }

    static void AssertSharedActorAlpha(GameObject go, float expected)
    {
        SkinnedMeshRenderer smr = go.GetComponentInChildren<SkinnedMeshRenderer>(true);
        Assert.IsNotNull(smr);
        Material mat = smr.sharedMaterial;
        Assert.IsNotNull(mat);
        int actorAlphaId = Shader.PropertyToID("_ActorAlpha");
        Assert.IsTrue(mat.HasProperty(actorAlphaId));
        Assert.AreEqual(expected, mat.GetFloat(actorAlphaId), 0.001f);
    }

    static MonsterEntity RequireMonster(GameObject go)
    {
        MonsterEntity entity = go.GetComponent<MonsterEntity>();
        if (entity == null)
            entity = go.GetComponentInChildren<MonsterEntity>(true);
        Assert.IsNotNull(entity);
        if (entity.Status == null)
            entity.Status = new Status();
        if (entity.Identity == null)
            entity.Identity = new EntityIdentity { Id = 1, NpcId = FoxNpcId };
        return entity;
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