using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Fineage.Net.Contract;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;
using VContainer.Unity;

/// <summary>#2825: game-scope static *PacketServices teardown and Unity-safe interface getters.</summary>
public sealed class GameScopePacketServicesTeardown2825EditModeTests
{
    IObjectResolver _savedGameContainer;

    static readonly (Type Type, string[] PreservedStaticFields)[] AuditTypes =
    {
        (
            typeof(NetworkingPacketServices),
            new[] { "_manager", "_login", "_events", "_session", "_loginWindow" }),
        (typeof(WorldApplyPacketServices), Array.Empty<string>()),
        (typeof(ItemPacketServices), Array.Empty<string>()),
        (typeof(AnimationPacketServices), Array.Empty<string>()),
        (
            typeof(LocatorApplyIncomingPacketServices),
            new[] { "_game", "_login", "_manager", "_loginWindow", "_charSelect", "_characters" }),
        (typeof(QueueApplyIncomingPacketServices), new[] { "_events", "_applyQueue" }),
        (typeof(CombatPacketServices), Array.Empty<string>()),
        (typeof(ServicePacketServices), Array.Empty<string>()),
        (typeof(StatsConverterPacketServices), Array.Empty<string>()),
        (typeof(ActionAvailabilityPacketServices), Array.Empty<string>()),
        (typeof(ControllerPacketServices), Array.Empty<string>()),
        (typeof(GamePacketServices), new[] { "_bus", "_manager" }),
        (typeof(DomainPacketServices), Array.Empty<string>()),
    };

    [SetUp]
    public void SetUp() => TearDownAll();

    [UnitySetUp]
    public IEnumerator PlayModeSetUp()
    {
        yield return new EnterPlayMode();
        _savedGameContainer = App.GameContainer;
        App.GameContainer = null;
    }

    [UnityTearDown]
    public IEnumerator PlayModeTearDown()
    {
        GameLifetimeScope[] scopes = UnityEngine.Object.FindObjectsByType<GameLifetimeScope>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < scopes.Length; i++)
        {
            if (scopes[i] != null)
                UnityEngine.Object.Destroy(scopes[i].gameObject);
        }

        (App.GameContainer as IDisposable)?.Dispose();
        App.GameContainer = _savedGameContainer;
        yield return new ExitPlayMode();
    }

    [TearDown]
    public void TearDownAll()
    {
        NetworkingPacketServices.UnbindGameScope();
        WorldApplyPacketServices.UnbindGameScope();
        ItemPacketServices.UnbindGameScope();
        AnimationPacketServices.UnbindGameScope();
        LocatorApplyIncomingPacketServices.UnbindGameScope();
        QueueApplyIncomingPacketServices.UnbindGameScope();
        CombatPacketServices.UnbindGameScope();
        ServicePacketServices.UnbindGameScope();
        StatsConverterPacketServices.UnbindGameScope();
        ActionAvailabilityPacketServices.UnbindGameScope();
        ControllerPacketServices.UnbindGameScope();
        GamePacketServices.UnbindGameScope();
        DomainPacketServices.UnbindGameScope();
        ApplyServices.Reset();
        EventProcessor.ClearGameScopeWorldApplyWire();
    }

    static GameLifetimeScope CreateScope(string name)
    {
        var go = new GameObject(name);
        go.SetActive(false);
        GameLifetimeScope scope = go.AddComponent<GameLifetimeScope>();
        scope.autoRun = false;
        go.SetActive(true);
        return scope;
    }

    /// <summary>Inactive host so <see cref="World.Awake"/> does not call <see cref="DiBootstrap.EnsureGameScope"/>.</summary>
    static World CreateInactiveWorld(string name)
    {
        var go = new GameObject(name);
        go.SetActive(false);
        return go.AddComponent<World>();
    }

    /// <summary>
    /// Same Install / app+game container build as <see cref="GameLifetimeScopeCycleEditModeTests"/> so
    /// <see cref="GameScopePacketServicesRegistry.BindGameScope"/> populates audited static fields.
    /// </summary>
    sealed class BuiltGameScopeFixture : IDisposable
    {
        public GameObject Root { get; }
        public GameLifetimeScope Scope { get; }

        readonly GameObject _appGo;
        readonly GameObject _gameGo;
        readonly Container _appContainer;
        readonly IScopedObjectResolver _gameContainer;

        BuiltGameScopeFixture(
            GameObject root,
            GameObject appGo,
            GameObject gameGo,
            Container appContainer,
            IScopedObjectResolver gameContainer,
            GameLifetimeScope scope)
        {
            Root = root;
            _appGo = appGo;
            _gameGo = gameGo;
            _appContainer = appContainer;
            _gameContainer = gameContainer;
            Scope = scope;
        }

        public static BuiltGameScopeFixture Create(string gameScopeObjectName)
        {
            var root = new GameObject("GameScopeTeardownAuditRoot");
            L2GameUI gameUi = root.AddComponent<L2GameUI>();
            SystemUIPacketServices.Bind(ui: gameUi);
            root.AddComponent<EffectManager>();
            root.AddComponent<MoveAllCharacters>();
            root.AddComponent<NameplatesManager>();
            root.AddComponent<InputManager>();
            root.AddComponent<ClickManager>();
            root.AddComponent<TargetManager>();
            root.AddComponent<CameraController>();
            root.AddComponent<CharacterInfoWindow>();
            root.AddComponent<CharacterBuilder>();
            root.AddComponent<Geodata>();
            root.AddComponent<WorldCombat>();
            root.AddComponent<ObjectPoolManager>();
            root.AddComponent<GravityNpc>();
            root.AddComponent<DeadManager>();
            root.AddComponent<PlayerEntity>();
            root.SetActive(false);
            root.AddComponent<World>();

            var appGo = new GameObject("AppLifetimeScope");
            appGo.SetActive(false);
            appGo.AddComponent<EventProcessor>();
            appGo.AddComponent<SceneLoader>();
            appGo.AddComponent<LoginClient>();
            appGo.AddComponent<GameClient>();
            appGo.AddComponent<GameManager>();
            AppLifetimeScope app = appGo.AddComponent<AppLifetimeScope>();
            app.autoRun = false;

            var gameGo = new GameObject(gameScopeObjectName);
            gameGo.SetActive(false);
            GameLifetimeScope game = gameGo.AddComponent<GameLifetimeScope>();
            game.autoRun = false;

            var appBuilder = new ContainerBuilder();
            appBuilder.Register<IZoneSessionClipAudio>(_ => NoOpZoneSessionClipAudio.Instance, Lifetime.Singleton);
            app.Install(appBuilder);
            object builtApp = appBuilder.Build();
            Assert.IsInstanceOf<Container>(
                builtApp,
                "AppLifetimeScope.Install did not build a VContainer.Container for teardown audit.");
            var appContainer = (Container)builtApp;

            IScopedObjectResolver gameContainer = appContainer.CreateScope(game.Install);
            gameGo.SetActive(true);

            DomainPacketServices.Bind(localPlayer: root.GetComponent<PlayerEntity>());

            return new BuiltGameScopeFixture(root, appGo, gameGo, appContainer, gameContainer, game);
        }

        public void Dispose()
        {
            _gameContainer?.Dispose();
            _appContainer?.Dispose();
            if (_gameGo != null)
                UnityEngine.Object.DestroyImmediate(_gameGo);
            if (_appGo != null)
                UnityEngine.Object.DestroyImmediate(_appGo);
            if (Root != null)
                UnityEngine.Object.DestroyImmediate(Root);

            NetSession[] sessions = UnityEngine.Object.FindObjectsByType<NetSession>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < sessions.Length; i++)
            {
                if (sessions[i] != null)
                    UnityEngine.Object.DestroyImmediate(sessions[i].gameObject);
            }

            if (App.GameContainer == _gameContainer)
                App.GameContainer = null;
            if (App.Container == _appContainer)
                App.Container = null;
        }
    }

    [Test]
    public void Animation_packet_services_clear_via_unbind_not_fake_null()
    {
        AnimationPacketServices.Bind(animations: new AnimationManager());
        Assert.IsNotNull(AnimationPacketServices.Animations);
        AnimationPacketServices.UnbindGameScope();
        Assert.IsTrue(ReferenceEquals((object)AnimationPacketServices.Animations, null));
    }

    [Test]
    public void Interface_typed_domain_sink_getter_returns_csharp_null_after_destroy()
    {
        var go = new GameObject("domain");
        IWorldDomainSink sink = go.AddComponent<TestWorldDomainSinkHost>();
        NetworkingPacketServices.Bind(domain: sink);

        UnityEngine.Object.DestroyImmediate(go);
        Assert.IsTrue(ReferenceEquals((object)NetworkingPacketServices.Domain, null));
    }

    [Test]
    public void Teardown_clears_registered_game_scope_static_fields()
    {
        using BuiltGameScopeFixture fixture = BuiltGameScopeFixture.Create("teardown-audit");
        AssertAllAuditedStaticFieldsPopulated();

        GameScopePacketServicesRegistry.TeardownIfOwner(fixture.Scope);

        AssertNoGameScopeStaticFields(fixture.Scope);
        Assert.IsNull(ApplyServices.Inventory);
        Assert.IsNull(ApplyServices.Status);
    }

    [Test]
    public void Destroying_game_lifetime_scope_clears_static_fields_without_manual_teardown()
    {
        BuiltGameScopeFixture fixture = BuiltGameScopeFixture.Create("destroy-path");
        try
        {
            AssertAllAuditedStaticFieldsPopulated();

            UnityEngine.Object.DestroyImmediate(fixture.Scope.gameObject);

            AssertNoGameScopeStaticFields(fixture.Scope);
        }
        finally
        {
            fixture.Dispose();
        }
    }

    [Test]
    public void Teardown_on_partial_build_clears_game_scope_static_fields()
    {
        GameLifetimeScope scope = CreateScope("incomplete");
        GameScopeBindingOwner.BeginScope(scope);
        World world = CreateInactiveWorld("w");
        GameObject worldGo = world.gameObject;
        NetworkingPacketServices.Bind(world: world);
        IWorldDomainSink domain = CreateDomainSink(world);
        NetworkingPacketServices.Bind(domain: domain);

        GameScopePacketServicesRegistry.TeardownIfOwner(scope);

        Assert.IsTrue(ReferenceEquals(GetStaticField(typeof(NetworkingPacketServices), "_world"), null));
        Assert.IsTrue(ReferenceEquals((object)NetworkingPacketServices.Domain, null));
        UnityEngine.Object.DestroyImmediate(scope.gameObject);
        UnityEngine.Object.DestroyImmediate(worldGo);
    }

    [Test]
    public void Teardown_called_twice_is_safe()
    {
        GameLifetimeScope scope = CreateScope("twice");
        int id = GameScopeBindingOwner.BeginScope(scope);
        World world = CreateInactiveWorld("w");
        GameObject worldGo = world.gameObject;
        NetworkingPacketServices.Bind(world: world);
        GameScopeBindingOwner.MarkBuildCompleted(scope, id);

        Assert.DoesNotThrow(() => GameScopePacketServicesRegistry.TeardownIfOwner(scope));
        Assert.DoesNotThrow(() => GameScopePacketServicesRegistry.TeardownIfOwner(scope));

        UnityEngine.Object.DestroyImmediate(scope.gameObject);
        UnityEngine.Object.DestroyImmediate(worldGo);
    }

    [Test]
    public void Overlapping_scopes_old_teardown_leaves_new_bindings()
    {
        GameLifetimeScope older = CreateScope("older");
        int oldId = GameScopeBindingOwner.BeginScope(older);
        World oldWorld = CreateInactiveWorld("old-world");
        GameObject oldGo = oldWorld.gameObject;
        NetworkingPacketServices.Bind(world: oldWorld);
        GameScopeBindingOwner.MarkBuildCompleted(older, oldId);

        GameLifetimeScope newer = CreateScope("newer");
        int newId = GameScopeBindingOwner.BeginScope(newer);
        World newWorld = CreateInactiveWorld("new-world");
        GameObject newGo = newWorld.gameObject;
        NetworkingPacketServices.Bind(world: newWorld);
        GameScopeBindingOwner.MarkBuildCompleted(newer, newId);

        GameScopePacketServicesRegistry.TeardownIfOwner(older);

        Assert.IsTrue(ReferenceEquals(GetStaticField(typeof(NetworkingPacketServices), "_world"), newWorld));

        GameScopePacketServicesRegistry.TeardownIfOwner(newer);
        Assert.IsTrue(ReferenceEquals(GetStaticField(typeof(NetworkingPacketServices), "_world"), null));

        UnityEngine.Object.DestroyImmediate(older.gameObject);
        UnityEngine.Object.DestroyImmediate(newer.gameObject);
        UnityEngine.Object.DestroyImmediate(oldGo);
        UnityEngine.Object.DestroyImmediate(newGo);
    }

    [Test]
    public void App_ddol_fields_preserved_after_game_scope_teardown()
    {
        var sessionGo = new GameObject("session");
        var session = sessionGo.AddComponent<NetSession>();
        var eventsGo = new GameObject("events");
        var events = eventsGo.AddComponent<EventProcessor>();

        var loginGo = new GameObject("login-win");
        var loginWindow = loginGo.AddComponent<LoginWindow>();
        var charGo = new GameObject("char");
        var charSelect = charGo.AddComponent<CharSelectWindow>();
        var selectorGo = new GameObject("selector");
        var selector = selectorGo.AddComponent<CharacterSelector>();

        NetworkingPacketServices.Bind(session: session, events: events, loginWindow: loginWindow);
        LocatorApplyIncomingPacketServices.Bind(
            loginWindow: loginWindow,
            charSelect: charSelect,
            characters: selector);
        object sessionBefore = GetStaticField(typeof(NetworkingPacketServices), "_session");
        object eventsBefore = GetStaticField(typeof(NetworkingPacketServices), "_events");
        object loginWindowBefore = GetStaticField(typeof(LocatorApplyIncomingPacketServices), "_loginWindow");
        object charSelectBefore = GetStaticField(typeof(LocatorApplyIncomingPacketServices), "_charSelect");

        GameLifetimeScope scope = CreateScope("ddol");
        int id = GameScopeBindingOwner.BeginScope(scope);
        World world = CreateInactiveWorld("w");
        GameObject worldGo = world.gameObject;
        NetworkingPacketServices.Bind(world: world);
        LocatorApplyIncomingPacketServices.Bind(gameWorld: world);
        GameScopeBindingOwner.MarkBuildCompleted(scope, id);
        GameScopePacketServicesRegistry.TeardownIfOwner(scope);

        Assert.IsTrue(ReferenceEquals(sessionBefore, GetStaticField(typeof(NetworkingPacketServices), "_session")));
        Assert.IsTrue(ReferenceEquals(eventsBefore, GetStaticField(typeof(NetworkingPacketServices), "_events")));
        Assert.IsTrue(ReferenceEquals(loginWindowBefore, GetStaticField(typeof(LocatorApplyIncomingPacketServices), "_loginWindow")));
        Assert.IsTrue(ReferenceEquals(charSelectBefore, GetStaticField(typeof(LocatorApplyIncomingPacketServices), "_charSelect")));
        Assert.IsTrue(ReferenceEquals(GetStaticField(typeof(LocatorApplyIncomingPacketServices), "_gameWorld"), null));

        UnityEngine.Object.DestroyImmediate(sessionGo);
        UnityEngine.Object.DestroyImmediate(eventsGo);
        UnityEngine.Object.DestroyImmediate(loginGo);
        UnityEngine.Object.DestroyImmediate(charGo);
        UnityEngine.Object.DestroyImmediate(selectorGo);
        UnityEngine.Object.DestroyImmediate(scope.gameObject);
        UnityEngine.Object.DestroyImmediate(worldGo);
    }

    [Test]
    public void Fault_isolation_one_throwing_step_still_clears_other_fields()
    {
        GameLifetimeScope scope = CreateScope("fault");
        int id = GameScopeBindingOwner.BeginScope(scope);
        World world = CreateInactiveWorld("w");
        GameObject worldGo = world.gameObject;
        NetworkingPacketServices.Bind(world: world);
        LocatorApplyIncomingPacketServices.Bind(gameWorld: world);
        GameScopeBindingOwner.MarkBuildCompleted(scope, id);

        LogAssert.Expect(LogType.Exception, new Regex("fault-test"));
        LogAssert.Expect(LogType.Error, new Regex("Teardown completed with 1 failing step"));

        GameScopePacketServicesRegistry.TeardownIfOwner(
            scope,
            (stepIndex, stepName, unbind) =>
            {
                if (stepName == "GameRuntimeBindApplyIncomingPacketServices")
                    throw new InvalidOperationException("fault-test");
                unbind();
            });
        Assert.IsTrue(ReferenceEquals(GetStaticField(typeof(NetworkingPacketServices), "_world"), null));

        UnityEngine.Object.DestroyImmediate(scope.gameObject);
        UnityEngine.Object.DestroyImmediate(worldGo);
    }

    [UnityTest]
    public IEnumerator PlayMode_game_scoped_queue_dropped_lobby_queue_runs_after_teardown()
    {
        var host = new GameObject("events");
        EventProcessor events = host.AddComponent<EventProcessor>();
        NetworkingPacketServices.Bind(events: events);
        QueueApplyIncomingPacketServices.Bind(
            applyQueue: new PacketApplyQueue(new EventProcessorApplyPump(events)),
            events: events);

        bool gameRan = false;
        bool lobbyRan = false;
        QueueApplyIncomingPacketServices.Queue(() => gameRan = true);
        QueueApplyIncomingPacketServices.QueueLobby(() => lobbyRan = true);

        GameLifetimeScope scope = CreateScope("queue-play");
        int id = GameScopeBindingOwner.BeginScope(scope);
        GameScopeBindingOwner.MarkBuildCompleted(scope, id);
        GameScopePacketServicesRegistry.TeardownIfOwner(scope);

        for (int i = 0; i < 4 && (!gameRan || !lobbyRan); i++)
        {
            events.SendMessage("Update");
            yield return null;
        }

        Assert.IsFalse(gameRan);
        Assert.IsTrue(lobbyRan);

        UnityEngine.Object.Destroy(host);
        UnityEngine.Object.Destroy(scope.gameObject);
        yield return null;
    }

    [UnityTest]
    public IEnumerator PlayMode_restart_cycle_preserves_lobby_and_rebinds_world()
    {
        var eventsGo = new GameObject("events");
        EventProcessor events = eventsGo.AddComponent<EventProcessor>();
        var charGo = new GameObject("char-select");
        var charSelect = charGo.AddComponent<CharSelectWindow>();
        var selectorGo = new GameObject("selector");
        var selector = selectorGo.AddComponent<CharacterSelector>();
        NetworkingPacketServices.Bind(events: events);
        LocatorApplyIncomingPacketServices.Bind(charSelect: charSelect, characters: selector);
        QueueApplyIncomingPacketServices.Bind(events: events);

        GameLifetimeScope scopeA = CreateScope("cycle-a");
        int idA = GameScopeBindingOwner.BeginScope(scopeA);
        World worldA = CreateInactiveWorld("world-a");
        GameObject goA = worldA.gameObject;
        NetworkingPacketServices.Bind(world: worldA);
        LocatorApplyIncomingPacketServices.Bind(gameWorld: worldA);
        GameScopeBindingOwner.MarkBuildCompleted(scopeA, idA);
        Assert.IsTrue(ReferenceEquals((object)NetworkingPacketServices.GameWorld, worldA));

        UnityEngine.Object.Destroy(scopeA.gameObject);
        yield return null;

        Assert.IsTrue(ReferenceEquals(GetStaticField(typeof(LocatorApplyIncomingPacketServices), "_charSelect"), charSelect));
        Assert.IsTrue(ReferenceEquals(GetStaticField(typeof(NetworkingPacketServices), "_world"), null));

        var roster = new CharacterRosterMsg
        {
            Characters = new[]
            {
                new CharacterSummaryNet
                {
                    CharacterId = 42,
                    Name = "Round2Test",
                    ClassId = 0,
                    Level = 1,
                },
            },
        };
        NetLobbyFlow lobbyFlow = CreateLobbyFlow();
        QueueApplyIncomingPacketServices.QueueLobby(() => lobbyFlow.ApplyCharacterRoster(roster));

        GameLifetimeScope scopeBump = CreateScope("queue-roster-bump");
        int bumpId = GameScopeBindingOwner.BeginScope(scopeBump);
        GameScopeBindingOwner.MarkBuildCompleted(scopeBump, bumpId);
        GameScopePacketServicesRegistry.TeardownIfOwner(scopeBump);

        for (int i = 0; i < 4; i++)
        {
            events.SendMessage("Update");
            yield return null;
        }

        Assert.AreEqual(1, GetLobbyCharacterCount(charSelect));

        UnityEngine.Object.Destroy(scopeBump.gameObject);

        GameLifetimeScope scopeB = CreateScope("cycle-b");
        int idB = GameScopeBindingOwner.BeginScope(scopeB);
        World worldB = CreateInactiveWorld("world-b");
        GameObject goB = worldB.gameObject;
        NetworkingPacketServices.Bind(world: worldB);
        LocatorApplyIncomingPacketServices.Bind(gameWorld: worldB);
        GameScopeBindingOwner.MarkBuildCompleted(scopeB, idB);

        Assert.IsTrue(ReferenceEquals((object)NetworkingPacketServices.GameWorld, worldB));

        UnityEngine.Object.Destroy(scopeB.gameObject);
        yield return null;
        UnityEngine.Object.Destroy(eventsGo);
        UnityEngine.Object.Destroy(charGo);
        UnityEngine.Object.Destroy(selectorGo);
        UnityEngine.Object.Destroy(goA);
        UnityEngine.Object.Destroy(goB);
        yield return null;
    }

    [UnityTest]
    public IEnumerator PlayMode_double_restart_rebinds_controller_game_domain_paths()
    {
        for (int round = 0; round < 2; round++)
        {
            RestartHarness harness = RestartHarness.CreateForRound(round);
            AssertRestartPathsAlive(harness, round);

            GameLifetimeScope scope = CreateScope("restart-" + round);
            int id = GameScopeBindingOwner.BeginScope(scope);
            GameScopeBindingOwner.MarkBuildCompleted(scope, id);
            GameScopePacketServicesRegistry.TeardownIfOwner(scope);

            UnityEngine.Object.Destroy(scope.gameObject);
            harness.DestroyWorld();
            yield return null;

            harness.SimulateSecondGameStart();
            AssertRestartPathsAlive(harness, round);
            harness.Dispose();
            yield return null;
        }

        yield return null;
    }

    [UnityTest]
    public IEnumerator PlayMode_late_world_packet_after_teardown_does_not_throw()
    {
        World world = CreateInactiveWorld("late-world");
        GameObject worldGo = world.gameObject;
        GameLifetimeScope scope = CreateScope("late-packet");
        int id = GameScopeBindingOwner.BeginScope(scope);
        NetworkingPacketServices.Bind(world: world);
        ControllerPacketServices.Bind(gameWorld: world);
        GameScopeBindingOwner.MarkBuildCompleted(scope, id);

        bool queued = false;
        ControllerPacketServices.Queue(() => queued = true);
        GameScopePacketServicesRegistry.TeardownIfOwner(scope);
        UnityEngine.Object.Destroy(worldGo);
        yield return null;

        LogAssert.NoUnexpectedReceived();
        Assert.IsTrue(ReferenceEquals((object)ControllerPacketServices.GameWorld, null));
        Assert.IsTrue(ReferenceEquals((object)NetworkingPacketServices.GameWorld, null));

        Assert.DoesNotThrow(() =>
        {
            ControllerPacketServices.Queue(() =>
            {
                Assert.IsTrue(ReferenceEquals((object)ControllerPacketServices.GameWorld, null));
            });
        });

        var eventsGo = new GameObject("late-events");
        EventProcessor events = eventsGo.AddComponent<EventProcessor>();
        NetworkingPacketServices.Bind(events: events);
        for (int i = 0; i < 4 && !queued; i++)
        {
            events.SendMessage("Update");
            yield return null;
        }

        Assert.IsFalse(queued, "game-scoped queue must be dropped after teardown");

        UnityEngine.Object.Destroy(scope.gameObject);
        UnityEngine.Object.Destroy(eventsGo);
        yield return null;
    }

    static void AssertRestartPathsAlive(RestartHarness harness, int round)
    {
        Assert.IsNotNull(ControllerPacketServices.Player, "round " + round + " movement pawn");
        Assert.IsNotNull(ControllerPacketServices.Targets, "round " + round + " targeting");
        Assert.IsNotNull(ControllerPacketServices.Input, "round " + round + " input");
        Assert.IsNotNull(DomainPacketServices.LocalPlayer, "round " + round + " local player");
        Assert.IsNotNull(GamePacketServices.GameWorld, "round " + round + " game world");
        Assert.IsNotNull(GamePacketServices.Bus, "round " + round + " event bus");
        Assert.IsNotNull(InventoryPacketServices.Inventory, "round " + round + " inventory");
        Assert.IsNotNull(MessagePacketServices.Chat, "round " + round + " chat");
    }

    sealed class RestartHarness
    {
        GameObject _root;
        GameObject _busGo;

        public static RestartHarness CreateForRound(int round)
        {
            var harness = new RestartHarness();
            harness.Build($"restart-root-{round}");
            return harness;
        }

        void Build(string name)
        {
            _root = new GameObject(name);
            _root.SetActive(false);
            World world = _root.AddComponent<World>();
            PlayerController player = _root.AddComponent<PlayerController>();
            player.Initialize();
            TargetManager targets = _root.AddComponent<TargetManager>();
            InputManager input = _root.AddComponent<InputManager>();
            ClickManager clicks = _root.AddComponent<ClickManager>();
            MoveAllCharacters moves = _root.AddComponent<MoveAllCharacters>();
            EffectManager effects = _root.AddComponent<EffectManager>();
            BufferPanel buffer = _root.AddComponent<BufferPanel>();
            DeadWindow dead = _root.AddComponent<DeadWindow>();
            PositionValidationController position = _root.AddComponent<PositionValidationController>();
            PlayerInventory inventory = _root.AddComponent<PlayerInventory>();
            PlayerEntity local = _root.AddComponent<PlayerEntity>();
            AnimationManager anim = new AnimationManager();
            _busGo = new GameObject("restart-bus");
            _busGo.transform.SetParent(_root.transform);
            EventBus bus = _busGo.AddComponent<EventBus>();

            InventoryPacketServices.Bind(inventory: inventory);
            MessagePacketServices.Bind(chat: _root.AddComponent<ChatWindow>());

            ControllerPacketServices.Bind(
                gameWorld: world,
                player: player,
                targets: targets,
                input: input,
                clicks: clicks,
                animations: anim,
                moves: moves,
                effects: effects,
                buffer: buffer,
                dead: dead,
                bus: bus,
                positionValidation: position);
            GamePacketServices.Bind(gameWorld: world, bus: bus, animations: anim);
            DomainPacketServices.Bind(localPlayer: local);
        }

        public void SimulateSecondGameStart()
        {
            Build(_root != null ? _root.name : "restart-root-rebind");
        }

        public void DestroyWorld()
        {
            if (_root != null)
                UnityEngine.Object.Destroy(_root);
            _root = null;
            _busGo = null;
        }

        public void Dispose()
        {
            DestroyWorld();
        }
    }

    static IWorldDomainSink CreateDomainSink(World world) =>
        new WorldDomainSink(
            new WorldPacketApply(null, null, null, null, null, null, null, null, null),
            world,
            null);

    static void AssertAllAuditedStaticFieldsPopulated()
    {
        foreach ((Type type, string[] preserved) in AuditTypes)
        {
            FieldInfo[] fields = type.GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            var preservedSet = new HashSet<string>(preserved, StringComparer.Ordinal);
            foreach (FieldInfo field in fields)
            {
                if (preservedSet.Contains(field.Name))
                    continue;
                if (!field.FieldType.IsClass && !field.FieldType.IsInterface)
                    continue;
                object value = field.GetValue(null);
                Assert.IsNotNull(value, type.Name + "." + field.Name + " must be populated before teardown audit");
            }
        }
    }

    static NetLobbyFlow CreateLobbyFlow() =>
        new NetLobbyFlow(
            () => 0,
            _ => { },
            () => { },
            _ => { },
            () => { },
            _ => Task.CompletedTask,
            () => null,
            () => false,
            () => false,
            null,
            null,
            null,
            null);

    static int GetLobbyCharacterCount(CharSelectWindow window)
    {
        FieldInfo field = typeof(CharSelectWindow).GetField(
            "_lobbyCharacters",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field);
        if (field.GetValue(window) is IList list)
            return list.Count;
        return 0;
    }

    static object GetStaticField(Type type, string name)
    {
        FieldInfo field = type.GetField(name, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        Assert.IsNotNull(field, "Missing static field " + type.Name + "." + name);
        return field.GetValue(null);
    }

    static void AssertNoGameScopeStaticFields(GameLifetimeScope scope)
    {
        foreach ((Type type, string[] preserved) in AuditTypes)
        {
            FieldInfo[] fields = type.GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            var preservedSet = new HashSet<string>(preserved, StringComparer.Ordinal);
            foreach (FieldInfo field in fields)
            {
                if (preservedSet.Contains(field.Name))
                    continue;
                if (!field.FieldType.IsClass && !field.FieldType.IsInterface)
                    continue;
                object value = field.GetValue(null);
                if (value == null)
                    continue;
                Assert.Fail(
                    scope.name
                    + " teardown left "
                    + type.Name
                    + "."
                    + field.Name
                    + " non-null");
            }
        }
    }
}