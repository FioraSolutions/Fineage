using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Lobby→world handoff: world-entry validity and zone disconnect during pending entry (#2771 U1).
/// </summary>
public sealed class LobbyWorldEntryHandoffEditModeTests
{
    GameObject _hostObject;
    GameObject _lobbyUiStubs;
    LobbyFlowWorldEntryTestHost _host;
    LobbyFlowController _flow;
    LobbyFlowTestSceneLoader _scenes;

    [SetUp]
    public void SetUp()
    {
        LoginPresentationGate.Reset();
        AppFlow.Reset();
        AppFlow.EnterFrontEndLoading();
        AppFlow.SyncCharSelectPhase();
        _lobbyUiStubs = WireOnReloginStubs();
        _hostObject = new GameObject("LobbyFlowTestHost");
        _host = _hostObject.AddComponent<LobbyFlowWorldEntryTestHost>();
        _host.GameState = GameState.CHAR_SELECT;
        _flow = new LobbyFlowController();
        _flow.Attach(_host);
        _scenes = new LobbyFlowTestSceneLoader();
        SetPrivateField(_flow, "_scenes", _scenes);
    }

    [TearDown]
    public void TearDown()
    {
        if (_hostObject != null)
            Object.DestroyImmediate(_hostObject);
        if (_lobbyUiStubs != null)
            Object.DestroyImmediate(_lobbyUiStubs);
        LoginPacketServices.ClearLoginRuntime();
        LoginPresentationGate.Reset();
        AppFlow.Reset();
    }

    /// <summary>OnDisconnect during char-select routes to OnRelogin; production has login camera + UI wired.</summary>
    static GameObject WireOnReloginStubs()
    {
        // EditMode does not run MonoBehaviour.Awake; legacy Instance fallbacks stay null without pinning.
        var root = new GameObject("LobbyHandoffOnReloginStubs");
        PinLegacySingleton(root.AddComponent<LoginCameraManager>(), typeof(LoginCameraManager));
        PinLegacySingleton(root.AddComponent<HandoffStubLoginWindow>(), typeof(LoginWindow));
        PinLegacySingleton(root.AddComponent<HandoffStubCharSelectWindow>(), typeof(CharSelectWindow));
        PinLegacySingleton(root.AddComponent<HandoffStubCharCreationWindow>(), typeof(CharCreationWindow));
        PinLegacySingleton(root.AddComponent<HandoffStubLicenseWindow>(), typeof(LicenseWindow));
        PinLegacySingleton(root.AddComponent<HandoffStubServerSelectWindow>(), typeof(ServerSelectWindow));
        PinLegacySingleton(root.AddComponent<L2LoginUI>(), typeof(L2LoginUI));
        return root;
    }

    static void PinLegacySingleton(Component component, System.Type holderType)
    {
        FieldInfo field = holderType.GetField("_instance", BindingFlags.Static | BindingFlags.NonPublic);
        Assert.IsNotNull(field, holderType.Name + "._instance missing");
        field.SetValue(null, component);
    }

    [Test]
    public void IsWorldEntry_still_valid_after_intentional_lobby_close_during_char_select()
    {
        LoginPresentationGate.MarkWorldReady();
        _flow.OnCharacterSelect();
        bool stillValid = InvokeIsWorldEntryStillValid(_flow);
        Assert.IsTrue(
            stillValid,
            "DisposeLobby before OnCharacterSelect leaves IsLobbyConnected false; entry must not abort");
    }

    [Test]
    public void OnDisconnect_cancels_pending_world_entry_during_world_load()
    {
        LoginPresentationGate.MarkWorldReady();
        _flow.OnCharacterSelect();

        Assert.IsTrue(_scenes.LoadSwMapCalled, "world entry should start Game.unity load");
        Assert.IsTrue(_scenes.WorldLoadWaitEntered, "world entry should wait for load completion");
        Assert.AreEqual(GameState.IN_GAME, _host.GameState);

        _flow.OnDisconnect();

        Assert.IsFalse(InvokeIsWorldEntryStillValid(_flow), "disconnect clears pending world entry");
    }

    static bool InvokeIsWorldEntryStillValid(LobbyFlowController flow)
    {
        MethodInfo method = typeof(LobbyFlowController).GetMethod(
            "IsWorldEntryStillValid",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(method, "IsWorldEntryStillValid missing");
        return (bool)method.Invoke(flow, null);
    }

    static void SetPrivateField(object target, string name, object value)
    {
        FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, "field " + name + " missing on " + target.GetType().Name);
        field.SetValue(target, value);
    }

    sealed class LobbyFlowWorldEntryTestHost : MonoBehaviour, IGameManager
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
        public void OnRelogin() { }
        public void OnDisconnect() { }
        public void QuitGame() { }
    }

    sealed class LobbyFlowTestSceneLoader : ISceneLoader
    {
        public bool WorldLoadWaitEntered;
        public bool LoadSwMapCalled;
        bool _worldLoadPending;

        public string GameScene => "Game";

        public GameHudPreloadState GameHudPreloadState => GameHudPreloadState.InProgress;

        public bool IsGameHudPreloadComplete => false;

        public void LoadMenu() { }

        public void LoadSWMap()
        {
            LoadSwMapCalled = true;
            _worldLoadPending = true;
        }

        public void CancelActiveWorldLoad() => _worldLoadPending = false;

        public void SwitchScene(string sceneName, System.Action<AsyncOperation> onComplete) { }

        public IEnumerator WaitUntilGameHudPreloadComplete()
        {
            yield break;
        }

        public IEnumerator WaitUntilActiveWorldLoadComplete()
        {
            WorldLoadWaitEntered = true;
            while (_worldLoadPending)
                yield return null;
        }
    }

    sealed class HandoffStubLoginWindow : LoginWindow
    {
        public override void ShowWindow() { }

        public override void HideWindow() { }
    }

    sealed class HandoffStubCharSelectWindow : CharSelectWindow
    {
        public override void ShowWindow() { }

        public override void HideWindow() { }
    }

    sealed class HandoffStubCharCreationWindow : CharCreationWindow
    {
        public override void ShowWindow() { }

        public override void HideWindow() { }
    }

    sealed class HandoffStubLicenseWindow : LicenseWindow
    {
        public override void ShowWindow() { }

        public override void HideWindow() { }
    }

    sealed class HandoffStubServerSelectWindow : ServerSelectWindow
    {
        public override void ShowWindow() { }

        public override void HideWindow() { }
    }
}