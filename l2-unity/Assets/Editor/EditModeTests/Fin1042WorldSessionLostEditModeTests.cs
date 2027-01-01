using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// FIN-1042: unexpected zone disconnect runs unified session-lost reset once, shows the reason,
/// and returns to a clean char-select or login flow.
/// </summary>
public sealed class Fin1042WorldSessionLostEditModeTests
{
    const BindingFlags InstanceAny = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    const BindingFlags StaticAny = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    static Type SessionType => typeof(NetSession);

    readonly List<GameObject> _sessionHosts = new List<GameObject>();
    GameObject _lobbyUiStubs;
    LobbyFlowWorldSessionLostTestHost _gameHost;
    LobbyFlowController _flow;
    Fin1042SceneLoader _scenes;

    [SetUp]
    public void SetUp()
    {
        ConnectionHealth.ResetForTests();
        ClearPendingWorldSessionLostMessage();
        SkillCooldownState.Clear();
        AppFlow.Reset();
        DestroySessionHosts();

        _lobbyUiStubs = WireOnReloginStubs();
        _gameHost = new GameObject("Fin1042-GameHost").AddComponent<LobbyFlowWorldSessionLostTestHost>();
        _scenes = new Fin1042SceneLoader();
        _flow = new LobbyFlowController();
        _flow.Attach(_gameHost);
        SetPrivate(_flow, "_scenes", _scenes);
    }

    [TearDown]
    public void TearDown()
    {
        DestroySessionHosts();
        if (_gameHost != null)
            UnityEngine.Object.DestroyImmediate(_gameHost.gameObject);
        if (_lobbyUiStubs != null)
            UnityEngine.Object.DestroyImmediate(_lobbyUiStubs);
        ConnectionHealth.ResetForTests();
        ClearPendingWorldSessionLostMessage();
        LoginPacketServices.ClearLoginRuntime();
        AppFlow.Reset();
    }

    [Test]
    public void NotifyWorldSessionLost_runs_reset_once_when_signals_repeat()
    {
        Component session = CreateBareSession();
        SetProp(session, "SessionObjectId", 42);

        uint genBefore = WorldSessionGeneration.Current;
        Invoke(session, "NotifyWorldSessionLost", "eof");
        uint genAfterFirst = WorldSessionGeneration.Current;

        Invoke(session, "NotifyWorldSessionLost", "duplicate_login");
        Assert.AreEqual(genAfterFirst, WorldSessionGeneration.Current, "second signal must not rerun teardown");
        Assert.Greater(genAfterFirst, genBefore);
        Assert.AreEqual(0, (int)GetProp(session, "SessionObjectId"));
        Assert.AreEqual(0, SkillCooldownState.ActiveCount);
    }

    [Test]
    public void Duplicate_login_reason_surfaces_on_disconnect_banner()
    {
        Component session = CreateBareSession();
        Invoke(session, "NotifyWorldSessionLost", "duplicate_login");
        Assert.AreEqual(
            "Another user has logged in with this account.",
            ConnectionHealth.BannerText);
        Assert.AreEqual(
            "Another user has logged in with this account.",
            ZoneCloseReasonLines.ForPlayer("duplicate_login"));
    }

    [Test]
    public void Disconnect_while_loading_world_entry_force_reloads_and_normalizes_to_char_select_when_lobby_alive()
    {
        Component session = CreateAndBindSession(lobbyAlive: true);
        AppFlow.BeginWorldEntryAttempt();
        SetPrivate(_flow, "_worldEntryRequested", true);
        _gameHost.GameState = GameState.IN_GAME;

        SimulateWorldSessionLostThroughFlow(session, "eof");

        Assert.IsTrue(_scenes.ForceReloadCalled);
        Assert.IsFalse(_scenes.LoadMenuCalled);
        Assert.AreEqual(GameState.CHAR_SELECT, _gameHost.GameState);
        Assert.IsFalse(AppFlow.IsWorldEntryInProgress);
    }

    [Test]
    public void Disconnect_while_dead_in_game_loads_menu_and_char_select_when_lobby_alive()
    {
        Component session = CreateAndBindSession(lobbyAlive: true);
        _gameHost.GameState = GameState.IN_GAME;
        GameObject entityGo = new GameObject("Fin1042-dead-entity");
        Entity entity = entityGo.AddComponent<Entity>();
        typeof(Entity).GetProperty("Identity", InstanceAny).SetValue(entity, new EntityIdentity { Id = 99 });
        EntityActionPendingDeath.Queue(entity, alreadyCorpse: true, source: "fin1042-test");
        Assert.IsTrue(EntityActionPendingDeath.HasQueued(entity));

        SimulateWorldSessionLostThroughFlow(session, "eof");

        Assert.IsTrue(_scenes.LoadMenuCalled);
        Assert.AreEqual(GameState.CHAR_SELECT, _gameHost.GameState);
        Assert.IsFalse(EntityActionPendingDeath.HasQueued(entity));
        UnityEngine.Object.DestroyImmediate(entityGo);
    }

    [Test]
    public void Disconnect_during_local_cast_clears_cast_lock_and_loads_menu()
    {
        const int localObjectId = 1042042;
        Component session = CreateAndBindSession(lobbyAlive: true);
        _gameHost.GameState = GameState.IN_GAME;
        GameObject playerGo = new GameObject("Fin1042-local-player");
        PlayerEntity player = playerGo.AddComponent<PlayerEntity>();
        typeof(Entity).GetProperty("Identity", InstanceAny).SetValue(player, new EntityIdentity { Id = localObjectId });
        FieldInfo localPlayerField = typeof(DomainPacketServices).GetField("_localPlayer", StaticAny);
        object previousPlayer = localPlayerField.GetValue(null);
        localPlayerField.SetValue(null, player);
        try
        {
            CastLease.Begin(localObjectId, 60000);
            Assert.IsTrue(MagicSkillPresentation.IsLocalCastLocked);

            SimulateWorldSessionLostThroughFlow(session, "eof");

            Assert.IsFalse(MagicSkillPresentation.IsLocalCastLocked);
            Assert.IsTrue(_scenes.LoadMenuCalled);
            Assert.AreEqual(GameState.CHAR_SELECT, _gameHost.GameState);
        }
        finally
        {
            localPlayerField.SetValue(null, previousPlayer);
            UnityEngine.Object.DestroyImmediate(playerGo);
        }
    }

    [Test]
    public void Disconnect_on_char_select_with_dead_lobby_relogins_cleanly()
    {
        Component session = CreateAndBindSession(lobbyAlive: false);
        _gameHost.GameState = GameState.CHAR_SELECT;

        SimulateWorldSessionLostThroughFlow(session, "eof");

        Assert.AreEqual(GameState.LOGIN_SCREEN, _gameHost.GameState);
        Assert.IsFalse(_scenes.ForceReloadCalled);
        Assert.IsFalse(_scenes.LoadMenuCalled);
    }

    [Test]
    public void After_char_select_disconnect_player_can_begin_fresh_login_attempt()
    {
        Component session = CreateAndBindSession(lobbyAlive: true);
        _gameHost.GameState = GameState.CHAR_SELECT;

        SimulateWorldSessionLostThroughFlow(session, "eof");
        Assert.AreEqual(GameState.CHAR_SELECT, _gameHost.GameState);
        Assert.That(ConnectionHealth.BannerText, Is.Not.Empty);

        ConnectionHealth.OnLoginAttempt();
        Assert.AreEqual("", ConnectionHealth.BannerText);
        Assert.IsFalse(ConnectionHealth.BlocksActions);
    }

    Component CreateAndBindSession(bool lobbyAlive)
    {
        Component session = CreateBareSession();
        NetworkingPacketServices.Bind(session: (NetSession)session);
        WireLobbyAliveOnSession(session, lobbyAlive);
        return session;
    }

    void SimulateWorldSessionLostThroughFlow(Component session, string transportReason)
    {
        Invoke(session, "NotifyWorldSessionLost", transportReason);
        _flow.OnDisconnect();
    }

    static void WireLobbyAliveOnSession(Component session, bool lobbyAlive)
    {
        object lobbyFlow = GetPrivate(session, "_lobbyFlow");
        Assert.IsNotNull(lobbyFlow);
        NetTransport lobby = CreateFakeConnectedTransport();
        if (!lobbyAlive)
        {
            lobby.Dispose();
            lobby = null;
        }

        SetPrivate(lobbyFlow, "_lobby", lobbyAlive ? lobby : null);
    }

    Component CreateBareSession()
    {
        var go = new GameObject("Fin1042-NetSession");
        _sessionHosts.Add(go);
        Component session = go.AddComponent(SessionType);
        SessionType.GetMethod("Awake", InstanceAny).Invoke(session, null);
        return session;
    }

    static GameObject WireOnReloginStubs()
    {
        var root = new GameObject("Fin1042-OnReloginStubs");
        PinLegacySingleton(root.AddComponent<LoginCameraManager>(), typeof(LoginCameraManager));
        PinLegacySingleton(root.AddComponent<Fin1042StubLoginWindow>(), typeof(LoginWindow));
        PinLegacySingleton(root.AddComponent<Fin1042StubCharSelectWindow>(), typeof(CharSelectWindow));
        PinLegacySingleton(root.AddComponent<Fin1042StubCharCreationWindow>(), typeof(CharCreationWindow));
        PinLegacySingleton(root.AddComponent<Fin1042StubLicenseWindow>(), typeof(LicenseWindow));
        PinLegacySingleton(root.AddComponent<Fin1042StubServerSelectWindow>(), typeof(ServerSelectWindow));
        PinLegacySingleton(root.AddComponent<L2LoginUI>(), typeof(L2LoginUI));
        return root;
    }

    static void PinLegacySingleton(Component component, Type holderType)
    {
        FieldInfo field = holderType.GetField("_instance", BindingFlags.Static | BindingFlags.NonPublic);
        Assert.IsNotNull(field, holderType.Name + "._instance missing");
        field.SetValue(null, component);
    }

    void DestroySessionHosts()
    {
        FieldInfo instanceField = SessionType.GetField("_instance", StaticAny);
        object previous = instanceField.GetValue(null);
        if (previous is Component previousSession && previousSession != null)
            UnityEngine.Object.DestroyImmediate(previousSession.gameObject);
        instanceField.SetValue(null, null);

        for (int i = 0; i < _sessionHosts.Count; i++)
        {
            if (_sessionHosts[i] != null)
                UnityEngine.Object.DestroyImmediate(_sessionHosts[i]);
        }

        _sessionHosts.Clear();
    }

    static void ClearPendingWorldSessionLostMessage()
    {
        FieldInfo field = SessionType.GetField("_pendingWorldSessionLostPlayerMessage", StaticAny);
        Assert.IsNotNull(field, "NetSession._pendingWorldSessionLostPlayerMessage");
        field.SetValue(null, null);
    }

    static NetTransport CreateFakeConnectedTransport()
    {
        var transport = new NetTransport(_ => { }, null);
        typeof(NetTransport).GetField("_stream", InstanceAny).SetValue(transport, new System.IO.MemoryStream());
        return transport;
    }

    static void SetPrivate(object target, string name, object value)
    {
        FieldInfo field = target.GetType().GetField(name, InstanceAny);
        Assert.IsNotNull(field, "field " + name);
        field.SetValue(target, value);
    }

    static void SetProp(object target, string name, object value)
    {
        PropertyInfo property = target.GetType().GetProperty(name, InstanceAny);
        Assert.IsNotNull(property, "property " + name);
        property.SetValue(target, value);
    }

    static object GetProp(object target, string name) =>
        target.GetType().GetProperty(name, InstanceAny).GetValue(target);

    static object GetPrivate(object target, string name) =>
        target.GetType().GetField(name, InstanceAny).GetValue(target);

    static void Invoke(object target, string name, object arg0, object arg1)
    {
        MethodInfo method = target.GetType().GetMethod(name, InstanceAny, null, new[] { arg0.GetType(), arg1.GetType() }, null);
        Assert.IsNotNull(method, "method " + name);
        method.Invoke(target, new[] { arg0, arg1 });
    }

    static void Invoke(object target, string name, object arg)
    {
        MethodInfo method = target.GetType().GetMethod(name, InstanceAny, null, new[] { arg.GetType() }, null);
        Assert.IsNotNull(method, "method " + name);
        method.Invoke(target, new[] { arg });
    }

    sealed class LobbyFlowWorldSessionLostTestHost : MonoBehaviour, IGameManager
    {
        public int ProtocolVersion => 0;
        public bool IsSwitchingServer { get; set; }
        public bool WorldSpawnReady { get; set; }
        public GameState GameState { get; set; }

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
        public void OnRelogin() => GameState = GameState.LOGIN_SCREEN;
        public void OnDisconnect() { }
        public void QuitGame() { }
    }

    sealed class Fin1042SceneLoader : ISceneLoader
    {
        public bool ForceReloadCalled;
        public bool LoadMenuCalled;

        public string GameScene => "Game";

        public WorldClientLoadState WorldClientLoadState => WorldClientLoadState.LoadingTile;

        public void LoadMenu() => LoadMenuCalled = true;

        public void ForceReloadFrontEndSingle() => ForceReloadCalled = true;

        public bool TryStartWorldEntryFromCharSelect(WorldEntryCharacter character) => true;

        public void ReportPreSpawnWorldEntryFailure(string message, CharSelectNetworkPhaseResult outcome) { }

        public void BeginWorldEntryAfterSpawn() { }

        public void CancelActiveWorldLoad() { }

        public void LoadSWMap() { }

        public void SwitchScene(string sceneName, Action<AsyncOperation> onComplete) { }

        public System.Collections.IEnumerator WaitUntilActiveWorldLoadComplete()
        {
            yield break;
        }
    }

    sealed class Fin1042StubLoginWindow : LoginWindow
    {
        public override void ShowWindow() { }
        public override void HideWindow() { }
    }

    sealed class Fin1042StubCharSelectWindow : CharSelectWindow
    {
        public override void ShowWindow() { }
        public override void HideWindow() { }
    }

    sealed class Fin1042StubCharCreationWindow : CharCreationWindow
    {
        public override void ShowWindow() { }
        public override void HideWindow() { }
    }

    sealed class Fin1042StubLicenseWindow : LicenseWindow
    {
        public override void ShowWindow() { }
        public override void HideWindow() { }
    }

    sealed class Fin1042StubServerSelectWindow : ServerSelectWindow
    {
        public override void ShowWindow() { }
        public override void HideWindow() { }
    }
}