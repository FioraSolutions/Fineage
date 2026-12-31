using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using VContainer;

/// <summary>
/// Issue #2719: relog / menu return must tear down world bodies and async NPC spawn state.
/// Uses real <see cref="WorldPacketApply.UpdateNpc"/>, <see cref="NpcModelStore"/>, and <see cref="SceneLoader.LoadMenu"/>.
/// </summary>
public sealed class Issue2719RelogEditModeTests
{
    const int SharedMobObjectId = 2719_001;
    const int GremlinNpcId = 20001;
    const string GremlinMesh = "LineageMonsters.gremlin_m00";

    static readonly BindingFlags InstanceAny = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    RelogWorldHarness _harness;
    GameObject _sessionGo;

    [SetUp]
    public void SetUp()
    {
        _harness = RelogWorldHarness.Create();
        StorageNpc.getInstance().ClearKnownlist();
    }

    [TearDown]
    public void TearDown()
    {
        if (_sessionGo != null)
            UnityEngine.Object.DestroyImmediate(_sessionGo);
        _sessionGo = null;
        _harness?.Dispose();
        _harness = null;
        StorageNpc.getInstance().ClearKnownlist();
    }

    [UnityTest]
    public IEnumerator Same_mob_id_after_relog_teardown_gets_new_active_body()
    {
        Assert.IsTrue(
            NpcPrefabIndex.TryGetResourcesPath(GremlinMesh, out _),
            "gremlin must be indexed");

        using TeardownFailureLogTrap logTrap = new TeardownFailureLogTrap();
        _harness.WarmGremlinPrefabSync();
        _harness.Apply.UpdateNpc(MakeGremlinInfo(SharedMobObjectId, Vector3.zero));
        yield return WaitForNpcSpawned(_harness.World, SharedMobObjectId);
        MonsterEntity first = _harness.World.GetEntityNoLockSync(SharedMobObjectId) as MonsterEntity;
        Assert.IsNotNull(first);
        GameObject firstBody = first.gameObject;

        _harness.ResetActiveWorldViaNetSession();
        yield return null;
        logTrap.AssertNoTeardownFailures();
        Assert.IsTrue(firstBody == null, "teardown must destroy the prior mob body");
        Assert.AreEqual(0, _harness.Entities.NpcCount);

        _harness.Apply.UpdateNpc(MakeGremlinInfo(SharedMobObjectId, Vector3.zero));
        yield return WaitForNpcSpawned(_harness.World, SharedMobObjectId);
        MonsterEntity second = _harness.World.GetEntityNoLockSync(SharedMobObjectId) as MonsterEntity;
        Assert.IsNotNull(second);
        Assert.AreNotSame(firstBody, second.gameObject);
        Assert.IsTrue(second.gameObject.activeInHierarchy);
        Assert.AreEqual(1, _harness.Entities.NpcCount);
    }

    [Test]
    public void Handoff_connect_start_does_not_teardown_entities_or_bump_session_generation()
    {
        Assert.IsTrue(
            NpcPrefabIndex.TryGetResourcesPath(GremlinMesh, out _),
            "gremlin must be indexed");

        _harness.WarmGremlinPrefabSync();
        _harness.Apply.UpdateNpc(MakeGremlinInfo(SharedMobObjectId, Vector3.zero));
        int npcCountBefore = _harness.Entities.NpcCount;
        Assert.Greater(npcCountBefore, 0);

        uint genBefore = WorldSessionGeneration.Current;
        _sessionGo = new GameObject("2719-handoff-session");
        NetSession session = _sessionGo.AddComponent<NetSession>();
        MethodInfo clearHandoff = typeof(NetSession).GetMethod(
            "ClearZoneLobbyAtHandoffConnectStart",
            InstanceAny);
        Assert.IsNotNull(clearHandoff, "NetSession.ClearZoneLobbyAtHandoffConnectStart");
        clearHandoff.Invoke(session, null);

        Assert.AreEqual(npcCountBefore, _harness.Entities.NpcCount);
        Assert.AreEqual(genBefore, WorldSessionGeneration.Current);
    }

    [UnityTest]
    public IEnumerator Restart_during_async_npc_load_finishes_with_exactly_one_body()
    {
        Assert.IsTrue(
            NpcPrefabIndex.TryGetResourcesPath(GremlinMesh, out _),
            "gremlin must be indexed");

        using TeardownFailureLogTrap logTrap = new TeardownFailureLogTrap();
        uint genBefore = WorldSessionGeneration.Current;
        _harness.Apply.UpdateNpc(MakeGremlinInfo(SharedMobObjectId, Vector3.zero));
        Assert.IsTrue(_harness.World.IsNpcSpawnPending(SharedMobObjectId));

        _harness.BeginZoneLobbyRestart();
        logTrap.AssertNoTeardownFailures();
        Assert.Greater(WorldSessionGeneration.Current, genBefore);
        Assert.IsFalse(_harness.World.IsNpcSpawnPending(SharedMobObjectId));
        Assert.AreEqual(0, _harness.Entities.NpcCount);

        _harness.Apply.UpdateNpc(MakeGremlinInfo(SharedMobObjectId, Vector3.zero));
        Assert.IsTrue(_harness.World.IsNpcSpawnPending(SharedMobObjectId));

        _harness.WarmGremlinPrefabSync();
        yield return WaitForNpcSpawned(_harness.World, SharedMobObjectId);
        logTrap.AssertNoTeardownFailures();
        Assert.AreEqual(1, _harness.Entities.NpcCount);
        Assert.IsNotNull(_harness.World.GetEntityNoLockSync(SharedMobObjectId));
    }

    [UnityTest]
    public IEnumerator LoadMenu_during_handoff_still_clears_entity_registry()
    {
        Assert.IsTrue(
            NpcPrefabIndex.TryGetResourcesPath(GremlinMesh, out _),
            "gremlin must be indexed");

        using TeardownFailureLogTrap logTrap = new TeardownFailureLogTrap();
        _harness.WarmGremlinPrefabSync();
        _harness.Apply.UpdateNpc(MakeGremlinInfo(SharedMobObjectId, Vector3.zero));
        yield return WaitForNpcSpawned(_harness.World, SharedMobObjectId);
        Assert.Greater(_harness.Entities.NpcCount, 0);

        _sessionGo = new GameObject("2719-NetSession");
        NetSession session = _sessionGo.AddComponent<NetSession>();
        FieldInfo handoff = typeof(NetSession).GetField("_handoffConnectInFlight", InstanceAny);
        handoff.SetValue(session, true);

        SceneLoader loader = _harness.BindSceneLoaderForLoadMenu();
        loader.LoadMenu();

        logTrap.AssertNoTeardownFailures();
        Assert.AreEqual(0, _harness.Entities.NpcCount);
    }

    static NpcInfoDto MakeGremlinInfo(int objectId, Vector3 position)
    {
        var identity = new EntityIdentity
        {
            Id = objectId,
            NpcId = GremlinNpcId,
            Name = "gremlin",
            EntityType = EntityType.Monster,
            IsRunning = true
        };
        identity.Position = position;
        // Interlude gremlin (npc 20001) template speeds — same bases NpcInfo sends before moveMultiplier.
        const int gremlinBaseWalkUu = 20;
        const int gremlinBaseRunUu = 50;
        const float moveMultiplier = 1f;
        var stats = new Stats
        {
            MaxHp = 100,
            Level = 1,
            PAtkSpd = 253,
            BaseWalkingSpeed = gremlinBaseWalkUu,
            BaseRunSpeed = gremlinBaseRunUu,
            WalkRealSpeed = gremlinBaseWalkUu * moveMultiplier,
            RunRealSpeed = gremlinBaseRunUu * moveMultiplier
        };
        return NpcInfoDto.FromKnownlist(
            identity,
            new NpcStatusInterlude(),
            stats,
            null);
    }

    sealed class TeardownFailureLogTrap : IDisposable
    {
        readonly List<string> _teardownFailures = new List<string>();

        public TeardownFailureLogTrap()
        {
            Application.logMessageReceived += OnLog;
        }

        void OnLog(string condition, string stackTrace, LogType type)
        {
            if (condition != null && condition.Contains("TeardownActiveWorldEntities failed"))
                _teardownFailures.Add(condition);
        }

        public void AssertNoTeardownFailures()
        {
            Assert.IsEmpty(
                _teardownFailures,
                "TeardownActiveWorldEntities failed during test: " + string.Join("; ", _teardownFailures));
        }

        public void Dispose()
        {
            Application.logMessageReceived -= OnLog;
        }
    }

    static IEnumerator WaitForNpcSpawned(World world, int objectId, float timeoutSeconds = 45f)
    {
        float deadline = Time.realtimeSinceStartup + timeoutSeconds;
        while (Time.realtimeSinceStartup < deadline)
        {
            if (world.GetEntityNoLockSync(objectId) != null)
                yield break;
            yield return null;
        }

        Assert.IsNotNull(
            world.GetEntityNoLockSync(objectId),
            "npc " + objectId + " did not spawn in time (pending=" + world.IsNpcSpawnPending(objectId) + ")");
    }

    sealed class InlinePump : IMainThreadApplyPump
    {
        public void QueueOnMainThread(Action action) => action();
    }

    sealed class NullVisibilityRoster : IVisibilityRoster
    {
        public int TrackedPawnCount => 0;

        public void Register(int entityId, Transform root, bool isLocalPlayer = false) { }

        public void Unregister(int entityId) { }
    }

    sealed class NullMoveRoster : IMoveRoster
    {
        public bool IsMoving(int objId) => false;

        public void Forget(int objId) { }

        public void ReplayUserGait(int objId) { }
    }

    sealed class NullAnimationRoster : IAnimationRoster
    {
        public void UnregisterController(EntityHandle expected) { }

        public void RetireUnanimated(int objectId) { }
    }

    sealed class NullEntityActionRoster : IEntityActionRoster
    {
        public void Remove(IWorldEntity entity) { }
    }

    sealed class NoOpUiLoading : IUiLoading
    {
        public void StartLoading() { }
    }

    sealed class NoOpLobbySession : ILobbySession
    {
        public void Attach(IGameManager game) { }

        public void LogIn() { }

        public void LogOut() { }

        public void OnLoginServerConnected() { }

        public void OnLoginServerAuthAllowed() { }

        public void OnLoginServerPlayOk() { }

        public void OnConnectingToGameServer() { }

        public void OnReceivedServerList(byte lastServer, List<ServerData> serverData, Dictionary<int, int> charsOnServers) { }

        public void OnAuthAllowed() { }

        public void OnCharacterSelect() { }

        public void OnCreateUser(List<PlayerTemplates> playerTemplates) { }

        public void OnCreateUserFail(string text) { }

        public void OnWorldSceneLoaded() { }

        public void OnWorldLoading() { }

        public void OnRelogin() { }

        public void OnDisconnect() { }

        public void OnGameserverSelected() { }

        public void OnStartingGame() { }

        public void OnGameLaunched() { }

        public void CancelPendingStartupTransitions() { }
    }

    sealed class RelogWorldHarness : System.IDisposable
    {
        readonly EditModeNpcMetaTablesBootstrap.SavedBindings _savedNpcMeta;
        readonly ModelTable _savedModelsBinding;
        readonly IObjectResolver _savedGameContainer;
        readonly PacketApplyQueue _savedApplyQueue;

        public World World { get; }
        public WorldPacketApply Apply { get; }
        public WorldEntityRegistry<Entity> Entities { get; }
        public NpcModelStore ModelStore { get; }
        readonly ModelTable _models;
        public GameObject WorldGo { get; }
        public GameObject ManagerGo { get; }

        RelogWorldHarness(
            World world,
            WorldPacketApply apply,
            WorldEntityRegistry<Entity> entities,
            NpcModelStore store,
            ModelTable models,
            GameObject worldGo,
            GameObject managerGo,
            EditModeNpcMetaTablesBootstrap.SavedBindings savedNpcMeta,
            ModelTable savedModelsBinding,
            IObjectResolver savedGameContainer,
            PacketApplyQueue savedApplyQueue)
        {
            World = world;
            Apply = apply;
            Entities = entities;
            ModelStore = store;
            _models = models;
            WorldGo = worldGo;
            ManagerGo = managerGo;
            _savedNpcMeta = savedNpcMeta;
            _savedModelsBinding = savedModelsBinding;
            _savedGameContainer = savedGameContainer;
            _savedApplyQueue = savedApplyQueue;
        }

        public static RelogWorldHarness Create()
        {
            PacketApplyQueue savedApplyQueue = (PacketApplyQueue)typeof(QueueApplyIncomingPacketServices)
                .GetField("_applyQueue", BindingFlags.Static | BindingFlags.NonPublic)
                .GetValue(null);

            IObjectResolver savedGameContainer = App.GameContainer;
            App.GameContainer = null;
            QueueApplyIncomingPacketServices.Bind(applyQueue: new PacketApplyQueue(new InlinePump()));
            EditModeNpcMetaTablesBootstrap.SavedBindings savedNpcMeta =
                EditModeNpcMetaTablesBootstrap.CaptureBindings();
            ModelTable models = new ModelTable();
            ModelTable savedModelsBinding = TablePacketServices.Models;
            TablePacketServices.Bind(models: models);
            EditModeNpcMetaTablesBootstrap.BindFreshAndInitialize();
            AnimTweenTable.Instance.Initialize();
            InterludeAnimResourceTakeTable.EnsureLoaded();
            models.BuildNpcMaterialCatalog();
            NpcModelStore store = new NpcModelStore(models);

            GameObject managerGo = new GameObject("gm-2719");
            GameManager manager = managerGo.AddComponent<GameManager>();
            manager.WorldSpawnReady = true;
            manager.WireGameUi(new NoOpUiLoading());
            var lobby = new NoOpLobbySession();
            lobby.Attach(manager);
            Inject(manager, "_lobbyFlow", lobby);

            GameObject worldGo = new GameObject("world-2719");
            var monstersRoot = new GameObject("Monsters");
            monstersRoot.transform.SetParent(worldGo.transform, false);
            World world = worldGo.AddComponent<World>();
            WorldEntityRegistry<Entity> entities = new WorldEntityRegistry<Entity>();

            Inject(world, "_entities", entities);
            Inject(world, "_models", models);
            Inject(world, "_npcModelStore", store);
            Inject(world, "_npcGrps", TablePacketServices.NpcGrps);
            Inject(world, "_npcNames", TablePacketServices.NpcNames);
            Inject(world, "_monstersContainer", monstersRoot);

            var monsterSpawner = new MonsterSpawner(null, new NpcDecoService(new NpcDecoCatalog()));
            Inject(world, "_monsterSpawner", monsterSpawner);
            Inject(world, "_animations", new AnimationManager());
            Inject(world, "_visibility", new NullVisibilityRoster());
            Inject(world, "_moveRoster", new NullMoveRoster());
            Inject(world, "_animationRoster", new NullAnimationRoster());
            Inject(world, "_entityActions", new NullEntityActionRoster());

            PacketApplyQueue packetQueue = new PacketApplyQueue(new InlinePump());
            WorldPacketApply apply = new WorldPacketApply(
                null,
                null,
                null,
                null,
                new MonsterWorldApply(null),
                null,
                manager,
                packetQueue,
                null);
            Inject(world, "_worldApply", apply);

            GamePacketServices.Bind(world, null, manager, null);
            WorldApplyPacketServices.Bind(gameWorld: world, manager: manager, worldApply: apply);

            return new RelogWorldHarness(
                world,
                apply,
                entities,
                store,
                models,
                worldGo,
                managerGo,
                savedNpcMeta,
                savedModelsBinding,
                savedGameContainer,
                savedApplyQueue);
        }

        public void WarmGremlinPrefabSync()
        {
            if (!NpcPrefabIndex.TryGetResourcesPath(GremlinMesh, out string resourcesPath))
                return;
            GameObject prefab = NpcPrefabResources.LoadGameObject(resourcesPath);
            if (prefab != null)
                _models.RegisterNpcPrefab(GremlinMesh, prefab);
        }

        public void ResetActiveWorldViaNetSession()
        {
            var sessionGo = new GameObject("2719-reset-session");
            NetSession session = sessionGo.AddComponent<NetSession>();
            MethodInfo reset = typeof(NetSession).GetMethod(
                "ResetActiveWorldClientState",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(reset, "NetSession.ResetActiveWorldClientState");
            reset.Invoke(session, null);
            UnityEngine.Object.DestroyImmediate(sessionGo);
        }

        public void BeginZoneLobbyRestart()
        {
            var sessionGo = new GameObject("2719-zone-restart-session");
            NetSession session = sessionGo.AddComponent<NetSession>();
            session.BeginZoneLobbyRestartToCharacterSelect();
            UnityEngine.Object.DestroyImmediate(sessionGo);
        }

        public SceneLoader BindSceneLoaderForLoadMenu()
        {
            var loaderGo = new GameObject("scene-loader-2719");
            SceneLoader loader = loaderGo.AddComponent<SceneLoader>();
            Inject(loader, "_menuScene", SceneManager.GetActiveScene().name);
            Inject(loader, "_lobbyScene", SceneManager.GetActiveScene().name);
            Inject(loader, "_gameManager", ManagerGo.GetComponent<GameManager>());
            return loader;
        }

        public void Dispose()
        {
            WorldApplyPacketServices.Bind(gameWorld: null, manager: null, worldApply: null);
            GamePacketServices.Bind(null, null, null, null);
            QueueApplyIncomingPacketServices.Bind(applyQueue: _savedApplyQueue);
            WorldPacketApplyPendingNpcPacketsEditModeTests.DestroyGameLifetimeScope();
            App.GameContainer = _savedGameContainer;
            TablePacketServices.RestoreModelsBinding(_savedModelsBinding);
            EditModeNpcMetaTablesBootstrap.RestoreBindings(_savedNpcMeta);
            NpcPrefabIndex.ClearForTests();
            if (WorldGo != null)
                UnityEngine.Object.DestroyImmediate(WorldGo);
            if (ManagerGo != null)
                UnityEngine.Object.DestroyImmediate(ManagerGo);
            GameObject loader = GameObject.Find("scene-loader-2719");
            if (loader != null)
                UnityEngine.Object.DestroyImmediate(loader);
        }

        static void Inject(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, InstanceAny);
            field.SetValue(target, value);
        }
    }
}