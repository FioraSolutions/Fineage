using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using VContainer;

public sealed class WorldPacketApplyNpcSpawnEventEditModeTests
{
    const int ObjectId = 91001;
    const int NpcId = 20001;
    const string GremlinMesh = PendingSpawnCl3EditModeWorldHarness.GremlinMesh;

    GameObject _worldGo;
    GameObject _mgrGo;
    GameObject _monstersContainerGo;
    World _world;
    WorldCombat _worldCombat;
    PendingSpawnCl3EditModeWorldHarness.RecordingGameEventBus _events;
    WorldPacketApply _apply;
    MonsterSpawner _monsterSpawner;
    EntityActionMachine _actions;
    ModelTable _models;
    ModelTable _savedBinding;
    EditModeNpcMetaTablesBootstrap.SavedBindings _savedNpcMeta;
    NpcModelStore _store;
    WorldEntityRegistry<Entity> _entities;
    PendingSpawnCl3EditModeWorldHarness.DeferredApplyPump _deferredPump;
    IObjectResolver _savedGameContainer;

    [SetUp]
    public void SetUp()
    {
        _savedGameContainer = App.GameContainer;
        App.GameContainer = null;
        WorldPacketApplyPendingNpcPacketsEditModeTests.DestroyGameLifetimeScope();
        SpawnFrameBudget.ClearAllCancelled();
        SpawnFrameBudget.ForceResetFrameCountersForEditModeTests();
        StorageNpc.getInstance().ClearKnownlist();
        NetworkingPacketServices.UnbindGameScope();

        _savedNpcMeta = EditModeNpcMetaTablesBootstrap.CaptureBindings();
        _models = new ModelTable();
        _savedBinding = TablePacketServices.Models;
        TablePacketServices.Bind(models: _models);
        EditModeNpcMetaTablesBootstrap.BindFreshAndInitialize();
        AnimTweenTable.Instance.Initialize();
        InterludeAnimResourceTakeTable.EnsureLoaded();
        _models.InitializeCharacterSpawnTables();
        _models.BuildNpcMaterialCatalog();
        _store = new NpcModelStore(_models);

        Assert.That(
            NpcPrefabIndex.TryGetResourcesPath(GremlinMesh, out _),
            Is.True,
            "gremlin must be indexed for npcgrp resolution");

        _events = new PendingSpawnCl3EditModeWorldHarness.RecordingGameEventBus();
        _entities = new WorldEntityRegistry<Entity>();
        _deferredPump = new PendingSpawnCl3EditModeWorldHarness.DeferredApplyPump();
        var applyQueue = new PacketApplyQueue(_deferredPump);

        _mgrGo = new GameObject("gm");
        var manager = _mgrGo.AddComponent<GameManager>();
        manager.WorldSpawnReady = true;

        _worldGo = new GameObject("world");
        _world = _worldGo.AddComponent<World>();
        _worldCombat = _worldGo.AddComponent<WorldCombat>();
        _monstersContainerGo = new GameObject("monsters");
        _monstersContainerGo.transform.SetParent(_worldGo.transform, false);

        _actions = new EntityActionMachine(null, null, null, null, null);
        EntityActionPacketServices.Bind(actions: _actions);
        _monsterSpawner = new MonsterSpawner(null, new NpcDecoService(new NpcDecoCatalog()), null);
        _apply = new WorldPacketApply(null, null, null, null, new MonsterWorldApply(_actions), null, manager, applyQueue, _events);

        InjectWorldField("_entities", _entities);
        InjectWorldField("_worldCombat", _worldCombat);
        InjectWorldField("_eventQueue", new PendingSpawnCl3EditModeWorldHarness.InlineEventQueue());
        InjectWorldField("_models", _models);
        InjectWorldField("_npcGrps", TablePacketServices.NpcGrps);
        InjectWorldField("_npcNames", TablePacketServices.NpcNames);
        InjectWorldField("_npcModelStore", _store);
        InjectWorldField("_monsterSpawner", _monsterSpawner);
        InjectWorldField("_worldApply", _apply);
        InjectWorldField("_gameManager", manager);
        InjectWorldField("_animations", new AnimationManager());
        InjectWorldField("_visibility", new NoopVisibilityRoster());
        InjectWorldField("_animationRoster", new NoopAnimationRoster());
        InjectWorldField("_moveRoster", new NoopMoveRoster());
        InjectWorldField("_entityActions", new NoopEntityActionRoster());
        InjectWorldField("_monstersContainer", _monstersContainerGo);

        MarkNpcSpawnPending(_world, ObjectId);
        PlaceholderAsyncCoroutine(_world, ObjectId);

        WorldApplyPacketServices.Bind(gameWorld: _world, manager: manager, worldApply: _apply);
        ControllerPacketServices.Bind(gameWorld: _world);
        GamePacketServices.Bind(gameWorld: _world, manager: manager, animations: _world.Animations as AnimationManager);
    }

    [TearDown]
    public void TearDown()
    {
        EntityActionPacketServices.Bind(actions: null);
        WorldApplyPacketServices.UnbindGameScope();
        NetworkingPacketServices.UnbindGameScope();
        GamePacketServices.Bind(gameWorld: null, manager: null, animations: null);
        ControllerPacketServices.EditorClearGameWorldBinding();
        WorldPacketApplyPendingNpcPacketsEditModeTests.DestroyGameLifetimeScope();
        App.GameContainer = _savedGameContainer;
        StorageNpc.getInstance().ClearKnownlist();
        TablePacketServices.RestoreModelsBinding(_savedBinding);
        EditModeNpcMetaTablesBootstrap.RestoreBindings(_savedNpcMeta);
        NpcgrpTable.Unbind();
        NpcNameTable.Unbind();
        NpcPrefabIndex.ClearForTests();
        SpawnFrameBudget.ClearAllCancelled();

        if (_monstersContainerGo != null)
            UnityEngine.Object.DestroyImmediate(_monstersContainerGo);
        if (_worldGo != null)
            UnityEngine.Object.DestroyImmediate(_worldGo);
        if (_mgrGo != null)
            UnityEngine.Object.DestroyImmediate(_mgrGo);

        _world = null;
        _worldCombat = null;
        _apply = null;
        _events = null;
        _entities = null;
        _deferredPump = null;
        _models = null;
        _store = null;
        _monsterSpawner = null;
        _actions = null;
    }

    [Test]
    public void UpdateNpc_does_not_publish_EntitySpawnedEvent_while_async_spawn_pending()
    {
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

    sealed class NoopVisibilityRoster : IVisibilityRoster
    {
        public int TrackedPawnCount => 0;

        public void Register(int entityId, Transform root, bool isLocalPlayer = false) { }

        public void Unregister(int entityId) { }
    }

    sealed class NoopAnimationRoster : IAnimationRoster
    {
        public void UnregisterController(EntityHandle expected) { }

        public void RetireUnanimated(int objectId) { }
    }

    sealed class NoopMoveRoster : IMoveRoster
    {
        public bool IsMoving(int objId) => false;

        public void Forget(int objId) { }

        public void ReplayUserGait(int objId) { }
    }

    sealed class NoopEntityActionRoster : IEntityActionRoster
    {
        public void Remove(IWorldEntity entity) { }
    }
}