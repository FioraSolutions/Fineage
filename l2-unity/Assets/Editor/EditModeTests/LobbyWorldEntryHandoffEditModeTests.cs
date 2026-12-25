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

    static GameObject WireOnReloginStubs()
    {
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
    public void IsWorldEntry_still_valid_while_world_entry_attempt_active()
    {
        LoginPresentationGate.MarkWorldReady();
        int attempt = AppFlow.BeginWorldEntryAttempt();
        SetPrivateField(_flow, "_worldEntryRequested", true);
        _flow.OnCharacterSelect();
        bool stillValid = InvokeIsWorldEntryStillValid(_flow);
        Assert.IsTrue(stillValid, "world entry should remain valid while attempt " + attempt + " is active");
    }

    [Test]
    public void OnDisconnect_cancels_pending_world_entry_and_force_reloads_front_end()
    {
        AppFlow.BeginWorldEntryAttempt();
        SetPrivateField(_flow, "_worldEntryRequested", true);
        _host.GameState = GameState.IN_GAME;

        _flow.OnDisconnect();

        Assert.IsTrue(_scenes.ForceReloadCalled);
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
        public bool ForceReloadCalled;
        public bool BeginAfterSpawnCalled;

        public string GameScene => "Game";

        public WorldClientLoadState WorldClientLoadState => WorldClientLoadState.LoadingTile;

        public void LoadMenu() { }

        public void ForceReloadFrontEndSingle() => ForceReloadCalled = true;

        public bool TryStartWorldEntryFromCharSelect(WorldEntryCharacter character) => true;

        public void ReportPreSpawnWorldEntryFailure(
            string message,
            CharSelectNetworkPhaseResult outcome) { }

        public void BeginWorldEntryAfterSpawn() => BeginAfterSpawnCalled = true;

        public void CancelActiveWorldLoad() { }

        public void LoadSWMap() { }

        public void SwitchScene(string sceneName, System.Action<AsyncOperation> onComplete) { }

        public IEnumerator WaitUntilActiveWorldLoadComplete()
        {
            yield break;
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