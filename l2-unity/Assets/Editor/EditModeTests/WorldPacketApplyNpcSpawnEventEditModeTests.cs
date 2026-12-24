using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;

public sealed class WorldPacketApplyNpcSpawnEventEditModeTests
{
    const int ObjectId = 91001;
    const int NpcId = 20001;

    GameObject _worldGo;
    GameObject _mgrGo;
    World _world;
    RecordingGameEventBus _events;
    WorldPacketApply _apply;
    ModelTable _models;
    ModelTable _savedBinding;
    NpcgrpTable _savedNpcGrps;
    NpcModelStore _store;
    WorldEntityRegistry<Entity> _entities;
    IObjectResolver _savedGameContainer;

    [SetUp]
    public void SetUp()
    {
        _savedGameContainer = App.GameContainer;
        _models = new ModelTable();
        _savedBinding = TablePacketServices.Models;
        _savedNpcGrps = TablePacketServices.NpcGrps;
        var npcGrps = new NpcgrpTable();
        var deco = new NpcDecoEffectsTable();
        TablePacketServices.Bind(models: _models, npcGrps: npcGrps);
        deco.Initialize();
        npcGrps.Initialize(deco);
        _models.BuildNpcMaterialCatalog();
        _store = new NpcModelStore(_models);

        _events = new RecordingGameEventBus();
        _mgrGo = new GameObject("gm");
        var manager = _mgrGo.AddComponent<GameManager>();
        manager.WorldSpawnReady = true;

        WorldPacketApplyPendingNpcPacketsEditModeTests.ExpectWorldMetaTableBootstrapLogs();
        _worldGo = new GameObject("world");
        _world = _worldGo.AddComponent<World>();
        _entities = new WorldEntityRegistry<Entity>();
        InjectWorldField("_entities", _entities);
        InjectWorldField("_models", _models);
        InjectWorldField("_npcModelStore", _store);
        MarkNpcSpawnPending(_world, ObjectId);
        PlaceholderAsyncCoroutine(_world, ObjectId);

        _apply = new WorldPacketApply(null, null, null, null, null, null, manager, null, _events);
        WorldApplyPacketServices.Bind(gameWorld: _world, manager: manager, worldApply: _apply);
    }

    [TearDown]
    public void TearDown()
    {
        WorldApplyPacketServices.Bind(gameWorld: null, manager: null, worldApply: null);
        WorldPacketApplyPendingNpcPacketsEditModeTests.DestroyGameLifetimeScope();
        App.GameContainer = _savedGameContainer;
        TablePacketServices.RestoreModelsBinding(_savedBinding);
        TablePacketServices.Bind(npcGrps: _savedNpcGrps);
        NpcPrefabIndex.ClearForTests();
        if (_worldGo != null)
            UnityEngine.Object.DestroyImmediate(_worldGo);
        if (_mgrGo != null)
            UnityEngine.Object.DestroyImmediate(_mgrGo);
    }

    [Test]
    public void UpdateNpc_does_not_publish_EntitySpawnedEvent_while_async_spawn_pending()
    {
        Assume.That(
            NpcPrefabIndex.TryGetResourcesPath("LineageMonsters.gremlin_m00", out _),
            "gremlin must be indexed");

        _apply.UpdateNpc(MakeNpcInfo(new Vector3(1f, 2f, 3f)));
        _apply.UpdateNpc(MakeNpcInfo(new Vector3(9f, 8f, 7f)));

        Assert.AreEqual(0, _events.EntitySpawnedIds.Count);
        NpcSpawnRequest pending = GetLatestPendingRequest(ObjectId);
        Assert.IsNotNull(pending);
        Assert.AreEqual(new Vector3(9f, 8f, 7f), pending.Identity.Position);
    }

    [Test]
    public void CompleteAsyncNpcSpawn_publishes_EntitySpawnedEvent_once()
    {
        _apply.CompleteAsyncNpcSpawn(ObjectId);
        Assert.AreEqual(1, _events.EntitySpawnedIds.Count);
        Assert.AreEqual(ObjectId, _events.EntitySpawnedIds[0]);
    }

    void InjectWorldField(string name, object value)
    {
        FieldInfo field = typeof(World).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        field.SetValue(_world, value);
    }

    static NpcInfoDto MakeNpcInfo(Vector3 position)
    {
        var identity = new EntityIdentity
        {
            Id = ObjectId,
            NpcId = NpcId,
            Name = "gremlin",
        };
        identity.Position = position;
        return NpcInfoDto.FromKnownlist(
            identity,
            new NpcStatusInterlude(),
            new Stats(),
            null);
    }

    NpcSpawnRequest GetLatestPendingRequest(int objectId)
    {
        FieldInfo field = typeof(World).GetField(
            "_latestPendingNpcRequests",
            BindingFlags.Instance | BindingFlags.NonPublic);
        var dict = (Dictionary<int, NpcSpawnRequest>)field.GetValue(_world);
        dict.TryGetValue(objectId, out NpcSpawnRequest request);
        return request;
    }

    static void MarkNpcSpawnPending(World world, int objectId)
    {
        FieldInfo field = typeof(World).GetField(
            "_pendingAsyncNpcSpawns",
            BindingFlags.Instance | BindingFlags.NonPublic);
        var pending = (HashSet<int>)field.GetValue(world);
        pending.Add(objectId);
    }

    static void PlaceholderAsyncCoroutine(World world, int objectId)
    {
        FieldInfo field = typeof(World).GetField(
            "_asyncNpcSpawnCoroutines",
            BindingFlags.Instance | BindingFlags.NonPublic);
        var coroutines = (Dictionary<int, Coroutine>)field.GetValue(world);
        coroutines[objectId] = null;
    }

    sealed class RecordingGameEventBus : IGameEventBus
    {
        public List<int> EntitySpawnedIds { get; } = new List<int>();

        public void Publish<T>(in T gameEvent) where T : struct
        {
            if (gameEvent is EntitySpawnedEvent spawned)
                EntitySpawnedIds.Add(spawned.ObjectId);
        }

        public IDisposable Subscribe<T>(Action<T> handler) where T : struct => null;
    }
}