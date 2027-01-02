using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// #2124 — pooled monster Animator must not keep Death when a living entity reuses the instance.
/// </summary>
public sealed class PooledMonsterAnimatorDeathEditModeTests
{
    const string MonsterBasicControllerPath =
        "Assets/Resources/Data/Animations/Animator/_Template/Monster_Basic.controller";

    ModelTable _models;
    ModelTable _savedModelsBinding;
    EditModeNpcMetaTablesBootstrap.SavedBindings _savedNpcMeta;
    GameObject _poolHost;
    ObjectPoolManager _pool;
    GameObject _prototype;

    [SetUp]
    public void SetUp()
    {
        _savedNpcMeta = EditModeNpcMetaTablesBootstrap.CaptureBindings();
        EditModeNpcMetaTablesBootstrap.BindFreshAndInitialize();
        AnimTweenTable.Instance.Initialize();
        InterludeAnimResourceTakeTable.EnsureLoaded();
        _savedModelsBinding = TablePacketServices.Models;
        _models = new ModelTable();
        _models.InitializeCharacterSpawnTables();
        TablePacketServices.Bind(models: _models);

        _prototype = BuildMonsterPoolPrototype();
        _poolHost = new GameObject("object-pool");
        _pool = _poolHost.AddComponent<ObjectPoolManager>();
        _pool.pools = new System.Collections.Generic.List<ObjectPoolManager.Pool>();
        AssignPoolParent(_pool, _poolHost.transform);
        _pool.InitializePoolDictionaries();
        ObjectPoolPacketServices.Bind(_pool);
        _pool.AddPrefabToPool(ObjectType.Monster, _prototype, 1);
    }

    [TearDown]
    public void TearDown()
    {
        TablePacketServices.RestoreModelsBinding(_savedModelsBinding);
        EditModeNpcMetaTablesBootstrap.RestoreBindings(_savedNpcMeta);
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

        EnsureRuntimeState(entity);
        ActivateForAnimatorWork(first);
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

        PrepareLivingRespawn(entity);

        second.transform.SetParent(_poolHost.transform, false);
        second.SetActive(false);
        EntitySpawnShared.FinalizeNpcSpawnAfterInit(
            second,
            entity.Identity,
            entity,
            () => EntitySpawnShared.InitializeNpcAnimation(animation),
            _ => { },
            _ => { });

        animator = RequireAnimator(second);
        animator.Update(0.25f);

        Assert.IsFalse(
            IsInDeathState(animator),
            "living respawn must not keep pooled Death state on the Animator");
        Assert.IsFalse(
            entity.ActionSlot.DeathPoseHeld,
            "living respawn must not inherit DeathPoseHeld from the previous corpse");

        Assert.IsFalse(
            IsInDeathState(animator),
            "Animator must leave Death after a tick once the living pawn is active");
        Assert.IsFalse(entity.ActionSlot.DeathPoseHeld);
    }

    static GameObject BuildMonsterPoolPrototype()
    {
        RuntimeAnimatorController controller =
            AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MonsterBasicControllerPath);
        Assert.IsNotNull(controller, "missing " + MonsterBasicControllerPath);

        var root = new GameObject("monster_pool_prototype");
        root.SetActive(false);
        Transform bone = new GameObject("Bone").transform;
        bone.SetParent(root.transform, false);

        root.AddComponent<MonsterEntity>();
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

    static void PrepareLivingRespawn(MonsterEntity entity)
    {
        EnsureRuntimeState(entity);
        entity.Identity = new EntityIdentity { Id = 93114, EntityType = EntityType.Monster };
        entity.SetDead(false);
        EntitySpawnShared.ResetNpcRuntimeForSpawn(entity);
        Assert.IsFalse(entity.GetDead());
    }

    /// <summary>
    /// Pooled instances parent under inactive <c>_PoolSlot_*</c>; Animator needs activeInHierarchy.
    /// </summary>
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
        Assert.IsTrue(IsInDeathState(animator));
    }

    static bool IsInDeathState(Animator animator) =>
        animator != null && animator.GetCurrentAnimatorStateInfo(0).IsName(MonsterAnim.Death);

    static Animator RequireAnimator(GameObject go)
    {
        Animator animator = go.GetComponent<Animator>();
        Assert.IsNotNull(animator);
        return animator;
    }
}