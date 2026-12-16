using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// #2351 — production <see cref="CharacterBuilder"/> spawn must capture anim rest before <see cref="SkinnedMeshSync.SyncMesh"/>.
/// </summary>
public sealed class SkinnedMeshSyncRestCaptureEditModeTests
{
    ModelTable _models;
    GameObject _builderHost;
    CharacterBuilder _builder;
    [SetUp]
    public void SetUp()
    {
        _models = new ModelTable();
        InvokeModelCache(_models, "CacheRaceContainers");
        InvokeModelCache(_models, "CacheFaces");
        InvokeModelCache(_models, "CacheHair");
        TablePacketServices.Bind(models: _models);

        _builderHost = new GameObject("character-builder");
        _builder = _builderHost.AddComponent<CharacterBuilder>();
        SetBuilderModels(_builder, _models);
    }

    [TearDown]
    public void TearDown()
    {
        ObjectPoolPacketServices.Bind(pool: null);
        if (_builderHost != null)
            Object.DestroyImmediate(_builderHost);
    }

    static void InvokeModelCache(ModelTable models, string methodName)
    {
        MethodInfo method = typeof(ModelTable).GetMethod(
            methodName,
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(method, "ModelTable." + methodName);
        method.Invoke(models, null);
    }

    static void SetBuilderModels(CharacterBuilder builder, ModelTable models)
    {
        FieldInfo field = typeof(CharacterBuilder).GetField(
            "_models",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, "CharacterBuilder._models");
        field.SetValue(builder, models);
    }

    [TestCase(CharacterRaceAnimation.MOrc, EntityType.User, "MOrc_anim_user")]
    [TestCase(CharacterRaceAnimation.MOrc, EntityType.Player, "MOrc_anim_player")]
    [TestCase(CharacterRaceAnimation.FOrc, EntityType.User, "FOrc_anim_user")]
    [TestCase(CharacterRaceAnimation.FOrc, EntityType.Player, "FOrc_anim_player")]
    [TestCase(CharacterRaceAnimation.MShaman, EntityType.User, "MShaman_anim_user")]
    [TestCase(CharacterRaceAnimation.MShaman, EntityType.Player, "MShaman_anim_player")]
    [TestCase(CharacterRaceAnimation.FShaman, EntityType.User, "FShaman_anim_user")]
    [TestCase(CharacterRaceAnimation.FShaman, EntityType.Player, "FShaman_anim_player")]
    public void BuildCharacterBaseInterlude_captures_rest_before_sync_mesh(
        CharacterRaceAnimation race,
        EntityType entityType,
        string nestedAnimPrefabName)
    {
        GameObject entity = _builder.BuildCharacterBaseInterlude(race, new PlayerAppearance(), entityType);
        AssertFreshCaptureBeforeSync(entity, nestedAnimPrefabName);
        Object.DestroyImmediate(entity);
    }

    [TestCase(CharacterRaceAnimation.MOrc, "MOrc_anim_user")]
    [TestCase(CharacterRaceAnimation.FOrc, "FOrc_anim_user")]
    [TestCase(CharacterRaceAnimation.MShaman, "MShaman_anim_user")]
    [TestCase(CharacterRaceAnimation.FShaman, "FShaman_anim_user")]
    public void BuildCharacterBase_user_spawn_captures_rest_before_sync_mesh(
        CharacterRaceAnimation race,
        string nestedAnimPrefabName)
    {
        GameObject entity = _builder.BuildCharacterBase(race, new PlayerAppearance(), EntityType.User);
        AssertFreshCaptureBeforeSync(entity, nestedAnimPrefabName);
        Object.DestroyImmediate(entity);
    }

    [Test]
    public void Pooled_user_reuse_retains_rest_cache_without_recapture()
    {
        CharacterRaceAnimation race = CharacterRaceAnimation.MOrc;
        GameObject prototype = _models.GetContainer(race, EntityType.User);
        Assert.IsNotNull(prototype, "MOrc user container missing");

        GameObject poolHost = new GameObject("object-pool");
        ObjectPoolManager pool = poolHost.AddComponent<ObjectPoolManager>();
        pool.pools = new System.Collections.Generic.List<ObjectPoolManager.Pool>();
        MethodInfo poolStart = typeof(ObjectPoolManager).GetMethod(
            "Start",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(poolStart);
        poolStart.Invoke(pool, null);
        ObjectPoolPacketServices.Bind(pool);

        pool.AddPrefabToPool(ObjectType.User, prototype, 1);

        GameObject first = _builder.BuildCharacterBase(race, new PlayerAppearance(), EntityType.User);
        SkinnedMeshSync sync = first.GetComponentInChildren<SkinnedMeshSync>(true);
        Assert.IsNotNull(sync);
        Assert.IsTrue(sync.IsAnimRestPoseCaptured);

        Assert.That(() => sync.CaptureAnimRestPose(), Throws.InstanceOf<System.Exception>());

        LogAssert.ignoreFailingMessages = true;
        try
        {
            Assert.IsTrue(pool.ReturnToPool(ObjectType.User, first), "return user to pool");

            GameObject second = _builder.BuildCharacterBase(race, new PlayerAppearance(), EntityType.User);
            Assert.AreSame(sync, second.GetComponentInChildren<SkinnedMeshSync>(true), "expected pooled user instance");
            Assert.IsTrue(sync.IsAnimRestPoseCaptured);
            Assert.That(() => sync.CaptureAnimRestPose(), Throws.InstanceOf<System.Exception>());
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
        }

        Object.DestroyImmediate(poolHost);
    }

    static void AssertFreshCaptureBeforeSync(GameObject entity, string nestedAnimPrefabName)
    {
        Assert.IsNotNull(entity, "CharacterBuilder returned null");
        SkinnedMeshSync sync = entity.GetComponentInChildren<SkinnedMeshSync>(true);
        Assert.IsNotNull(sync, nestedAnimPrefabName + " must include SkinnedMeshSync");
        Assert.AreEqual(nestedAnimPrefabName, sync.gameObject.name);
        Assert.IsTrue(sync.IsAnimRestPoseCaptured, "spawn must capture before any SyncMesh");
        Assert.That(() => sync.CaptureAnimRestPose(), Throws.InstanceOf<System.Exception>());
        LogAssert.ignoreFailingMessages = true;
        try
        {
            sync.SyncMesh();
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
        }
    }
}