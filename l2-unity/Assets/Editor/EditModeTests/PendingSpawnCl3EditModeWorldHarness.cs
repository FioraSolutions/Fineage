using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using VContainer;

/// <summary>Minimal World + gremlin spawn path for CL-3 (#2758) EditMode tests.</summary>
public sealed class PendingSpawnCl3EditModeWorldHarness : IDisposable
{
    public const int GremlinNpcId = 20001;
    public const string GremlinMesh = "LineageMonsters.gremlin_m00";

    public World World { get; private set; }
    public WorldPacketApply Apply { get; private set; }
    public WorldEntityRegistry<Entity> Entities { get; private set; }
    public GameManager Manager { get; private set; }
    public DeferredApplyPump DeferredPump { get; private set; }
    public PacketApplyQueue ApplyQueue { get; private set; }
    public RecordingGameEventBus Events { get; private set; }

    readonly List<GameObject> _tearDown = new List<GameObject>();
    readonly ModelTable _savedModels;
    readonly EditModeNpcMetaTablesBootstrap.SavedBindings _savedNpcMeta;
    readonly ModelTable _models;
    readonly NpcModelStore _store;
    readonly ObjectPoolManager _pool;
    readonly MonsterSpawner _monsterSpawner;
    readonly IObjectResolver _savedGameContainer;

    public PendingSpawnCl3EditModeWorldHarness(bool bindGameWorld = true, IGameEventBus events = null)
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
        _savedModels = TablePacketServices.Models;
        TablePacketServices.Bind(models: _models);
        EditModeNpcMetaTablesBootstrap.BindFreshAndInitialize();
        AnimTweenTable.Instance.Initialize();
        InterludeAnimResourceTakeTable.EnsureLoaded();
        _models.InitializeCharacterSpawnTables();
        _models.BuildNpcMaterialCatalog();
        _store = new NpcModelStore(_models);

        AssumeGremlinIndexedAndLoadIntoModels();

        var poolHost = new GameObject("cl3_pool");
        _tearDown.Add(poolHost);
        _pool = poolHost.AddComponent<ObjectPoolManager>();
        _pool.pools = new List<ObjectPoolManager.Pool>();
        AssignPoolParent(_pool, poolHost.transform);
        _pool.InitializePoolDictionaries();
        ObjectPoolPacketServices.Bind(_pool);
        GameObject gremlinPrefab = _models.TryGetLoadedNpcPrefab(GremlinMesh, out GameObject loaded) ? loaded : null;
        Assert.IsNotNull(gremlinPrefab, "gremlin prefab must be registered on ModelTable");
        _pool.AddPrefabToPool(ObjectType.Monster, gremlinPrefab, 256);
        _monsterSpawner = new MonsterSpawner(null, new NpcDecoService(new NpcDecoCatalog()), null);

        Entities = new WorldEntityRegistry<Entity>();
        DeferredPump = new DeferredApplyPump();
        ApplyQueue = new PacketApplyQueue(DeferredPump);
        Events = events as RecordingGameEventBus ?? new RecordingGameEventBus();

        var mgrGo = new GameObject("cl3_gm");
        _tearDown.Add(mgrGo);
        Manager = mgrGo.AddComponent<GameManager>();
        Manager.WorldSpawnReady = true;

        // EditModeNpcMetaTablesBootstrap + injected _npcGrps/_npcNames: World/DI must not hit NpcgrpTable.Instance fallback.
        var worldGo = new GameObject("cl3_world");
        _tearDown.Add(worldGo);
        var monstersContainer = new GameObject("monsters");
        monstersContainer.transform.SetParent(worldGo.transform, false);
        _tearDown.Add(monstersContainer);

        World = worldGo.AddComponent<World>();
        var combat = worldGo.AddComponent<WorldCombat>();
        EntityActionMachine actions = new EntityActionMachine(null, null, null, null, null);
        EntityActionPacketServices.Bind(actions: actions);
        Apply = new WorldPacketApply(null, null, null, null, new MonsterWorldApply(actions), null, Manager, ApplyQueue, Events);

        InjectWorld("_entities", Entities);
        InjectWorld("_worldCombat", combat);
        InjectWorld("_eventQueue", new InlineEventQueue());
        InjectWorld("_models", _models);
        InjectWorld("_npcGrps", TablePacketServices.NpcGrps);
        InjectWorld("_npcNames", TablePacketServices.NpcNames);
        InjectWorld("_npcModelStore", _store);
        InjectWorld("_monsterSpawner", _monsterSpawner);
        InjectWorld("_worldApply", Apply);
        InjectWorld("_gameManager", Manager);
        InjectWorld("_animations", new AnimationManager());
        InjectWorld("_visibility", new NoopVisibilityRoster());
        InjectWorld("_animationRoster", new NoopAnimationRoster());
        InjectWorld("_moveRoster", new NoopMoveRoster());
        InjectWorld("_entityActions", new NoopEntityActionRoster());
        InjectWorld("_monstersContainer", monstersContainer);

        if (bindGameWorld)
            BindGameWorldServices();
    }

    public void BindGameWorldServices()
    {
        WorldApplyPacketServices.Bind(gameWorld: World, manager: Manager, worldApply: Apply);
        ControllerPacketServices.Bind(gameWorld: World);
        GamePacketServices.Bind(gameWorld: World, manager: Manager, animations: World.Animations as AnimationManager);
    }

    public void PumpDeferredApplyAndSpawnBudgetFrames()
    {
        DeferredPump.Drain();
        SpawnFrameBudget.BeginFrame();
        DeferredPump.Drain();
    }

    public NpcInfoDto MakeGremlinNpc(int objectId, int maxHp, int curHp)
    {
        var identity = new EntityIdentity
        {
            Id = objectId,
            NpcId = GremlinNpcId,
            Name = "gremlin",
            EntityType = EntityType.Monster,
            IsRunning = true,
        };
        const int gremlinBaseWalkUu = 20;
        const int gremlinBaseRunUu = 50;
        const float moveMultiplier = 1f;
        var stats = new Stats
        {
            MaxHp = maxHp,
            MaxMp = 100,
            Level = 1,
            PAtkSpd = 253,
            BaseWalkingSpeed = gremlinBaseWalkUu,
            BaseRunSpeed = gremlinBaseRunUu,
            WalkRealSpeed = gremlinBaseWalkUu * moveMultiplier,
            RunRealSpeed = gremlinBaseRunUu * moveMultiplier,
        };
        var status = new NpcStatusInterlude();
        status.SetHp(curHp);
        status.SetMp(50);
        return NpcInfoDto.FromKnownlist(identity, status, stats, appearance: null);
    }

    public void StageKnownlistNpc(NpcInfoDto npc)
    {
        StorageNpc.getInstance().AddNpcInfo(npc);
        Apply.OnNpcInfoWireApplied(npc);
    }

    public int CountSpawnedEntities(int baseId, int count)
    {
        int found = 0;
        for (int i = 0; i < count; i++)
        {
            if (Entities.GetOrNull(baseId + i) != null)
                found++;
        }

        return found;
    }

    public void Dispose()
    {
        EntityActionPacketServices.Bind(actions: null);
        WorldApplyPacketServices.UnbindGameScope();
        NetworkingPacketServices.UnbindGameScope();
        GamePacketServices.Bind(gameWorld: null, manager: null, animations: null);
        ControllerPacketServices.EditorClearGameWorldBinding();
        ObjectPoolPacketServices.Bind(pool: null);
        WorldPacketApplyPendingNpcPacketsEditModeTests.DestroyGameLifetimeScope();
        App.GameContainer = _savedGameContainer;
        StorageNpc.getInstance().ClearKnownlist();
        TablePacketServices.RestoreModelsBinding(_savedModels);
        EditModeNpcMetaTablesBootstrap.RestoreBindings(_savedNpcMeta);
        NpcgrpTable.Unbind();
        NpcNameTable.Unbind();
        NpcPrefabIndex.ClearForTests();
        for (int i = _tearDown.Count - 1; i >= 0; i--)
        {
            if (_tearDown[i] != null)
                UnityEngine.Object.DestroyImmediate(_tearDown[i]);
        }
    }

    void AssumeGremlinIndexedAndLoadIntoModels()
    {
        Assert.That(
            NpcPrefabIndex.TryGetResourcesPath(GremlinMesh, out string resourcesPath),
            Is.True,
            "gremlin must be indexed");
        GameObject prefab = NpcPrefabResources.LoadGameObject(resourcesPath);
        Assert.IsNotNull(prefab, "gremlin prefab must load from Resources");
        Assert.IsNotNull(
            prefab.GetComponentInChildren<MonsterEntity>(true),
            "gremlin prefab needs MonsterEntity");
        _models.RegisterNpcPrefab(GremlinMesh, prefab);
    }

    void InjectWorld(string fieldName, object value)
    {
        FieldInfo field = typeof(World).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
        field.SetValue(World, value);
    }

    static void AssignPoolParent(ObjectPoolManager pool, Transform parent)
    {
        FieldInfo poolParent = typeof(ObjectPoolManager).GetField(
            "poolParent",
            BindingFlags.Instance | BindingFlags.NonPublic);
        poolParent?.SetValue(pool, parent);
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

    public sealed class InlineEventQueue : IEventQueue
    {
        public void QueueEvent(Action action) => action();
    }

    public sealed class DeferredApplyPump : IMainThreadApplyPump
    {
        readonly List<Action> _pending = new List<Action>();

        public int PendingCount => _pending.Count;

        public void QueueOnMainThread(Action action)
        {
            if (action != null)
                _pending.Add(action);
        }

        public void Drain()
        {
            if (_pending.Count == 0)
                return;

            Action[] batch = _pending.ToArray();
            _pending.Clear();
            for (int i = 0; i < batch.Length; i++)
                batch[i]();
        }
    }

    public sealed class RecordingGameEventBus : IGameEventBus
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