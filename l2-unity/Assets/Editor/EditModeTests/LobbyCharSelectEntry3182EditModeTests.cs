using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

/// <summary>#3182 — char-select entry: hall before UI, entry generation, no forest overlay.</summary>
public sealed class LobbyCharSelectEntry3182EditModeTests
{
    const string CamerasPath = "Assets/Resources/Data/Maps/l2_lobby/Cameras.prefab";
    const BindingFlags InstanceAny = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    const BindingFlags StaticAny = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    readonly List<GameObject> _spawned = new List<GameObject>();
    GameObject _uiRoot;
    CountingCharSelectWindow _charSelect;
    LoginCameraManager _camera;
    GameManager _gameManager;
    CountingLoginUi _loginUi;

    [SetUp]
    public void SetUp()
    {
        LobbyCharSelectEntryPresentation.InvalidateActiveEntry();
        LobbyCharSelectHallPresentation.CancelHallWatchdog();

        GameObject gmGo = new GameObject("GameManager3182");
        _spawned.Add(gmGo);
        _gameManager = gmGo.AddComponent<GameManager>();
        _gameManager.GameState = GameState.CHAR_SELECT;

        GameObject rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CamerasPath);
        Assert.IsNotNull(rigPrefab, CamerasPath);
        GameObject rig = Object.Instantiate(rigPrefab);
        _spawned.Add(rig);
        _camera = rig.GetComponentInChildren<LoginCameraManager>(true);
        Assert.IsNotNull(_camera);
        PinLegacySingleton(_camera, typeof(LoginCameraManager));

        _uiRoot = new GameObject("CharSelectEntry3182Ui");
        _spawned.Add(_uiRoot);
        var serverWin = _uiRoot.AddComponent<ServerSelectWindow>();
        PinLegacySingleton(serverWin, typeof(ServerSelectWindow));
        serverWin.SetCharSelectEntryLock(true, "Loading characters…");

        _charSelect = _uiRoot.AddComponent<CountingCharSelectWindow>();
        PinLegacySingleton(_charSelect, typeof(CharSelectWindow));
        BuildMinimalWindowElement(_charSelect);

        var loginWin = _uiRoot.AddComponent<CountingLoginWindow>();
        PinLegacySingleton(loginWin, typeof(LoginWindow));
        var charCreate = _uiRoot.AddComponent<CharCreationWindow>();
        PinLegacySingleton(charCreate, typeof(CharCreationWindow));
        var license = _uiRoot.AddComponent<LicenseWindow>();
        PinLegacySingleton(license, typeof(LicenseWindow));

        _loginUi = _uiRoot.AddComponent<CountingLoginUi>();
        PinLegacySingleton(_loginUi, typeof(L2LoginUI));
        LobbyUiPacketServices.Bind(loginUi: _loginUi);

        IgnoreEditModeAudioBootstrap(() => _camera.SwitchCamera("Login"));
    }

    [TearDown]
    public void TearDown()
    {
        LobbyCharSelectEntryPresentation.InvalidateActiveEntry();
        LobbyCharSelectHallPresentation.CancelHallWatchdog();
        LoginLobbyPresentation.LeaveLoginFlow();
        LobbyUiPacketServices.Bind(loginUi: null);
        LoginPacketServices.ClearLoginRuntime();
        for (int i = _spawned.Count - 1; i >= 0; i--)
        {
            GameObject go = _spawned[i];
            if (go != null)
                Object.DestroyImmediate(go);
        }
        _spawned.Clear();
        ClientPresentationLighting.Apply(ClientPresentationLighting.Phase.None);
    }

    [Test]
    public void Net_order_defer_does_not_reveal_char_select_on_forest()
    {
        int entry = LobbyCharSelectEntryPresentation.BeginCharSelectEntry();
        LobbyCharSelectEntryPresentation.ContinueAfterAuthAllowed(entry, deferHallForRosterBuild: true);

        Assert.IsFalse(_charSelect.IsWindowVisible, "UI must stay hidden while hall is deferred");
        Assert.IsFalse(_camera.IsCharSelectCameraActive());
        AssertForestOverlayInvariant();

        LobbyCharSelectEntryPresentation.TryCompleteEntry(entry);
        Assert.IsTrue(_camera.IsCharSelectCameraActive());
        Assert.IsTrue(_charSelect.IsWindowVisible);
        Assert.AreEqual(1, _charSelect.ShowCount);
        AssertForestOverlayInvariant();
    }

    [Test]
    public void Empty_roster_notify_completes_without_watchdog_wait()
    {
        int entry = LobbyCharSelectEntryPresentation.BeginCharSelectEntry();
        LobbyCharSelectEntryPresentation.ContinueAfterAuthAllowed(entry, deferHallForRosterBuild: true);
        LobbyCharSelectHallPresentation.NotifyRosterBuildFinished(buildGeneration: 1, generationStillCurrent: true);

        Assert.IsTrue(_camera.IsCharSelectCameraActive());
        Assert.IsTrue(_charSelect.IsWindowVisible);
    }

    [Test]
    public void Hall_failure_returns_to_login_without_char_select_overlay()
    {
        PinLegacySingleton((LoginCameraManager)null, typeof(LoginCameraManager));
        int entry = LobbyCharSelectEntryPresentation.BeginCharSelectEntry();
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(".*LoginCameraManager missing.*"));
        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(".*character hall.*"));

        LobbyCharSelectEntryPresentation.TryCompleteEntry(entry);

        Assert.IsFalse(_charSelect.IsWindowVisible);
        Assert.AreEqual(1, _loginUi.ShowLoginCount);
        Assert.AreEqual(GameState.LOGIN_SCREEN, _gameManager.GameState);
    }

    [Test]
    public void Stale_entry_generation_ignores_roster_finished_callback()
    {
        int first = LobbyCharSelectEntryPresentation.BeginCharSelectEntry();
        LobbyCharSelectEntryPresentation.InvalidateActiveEntry();

        LobbyCharSelectEntryPresentation.OnRosterBuildFinished(first);
        Assert.IsFalse(_charSelect.IsWindowVisible);
        Assert.AreEqual(0, _charSelect.ShowCount);
    }

    [Test]
    public void Multiple_complete_triggers_reveal_and_show_once()
    {
        int entry = LobbyCharSelectEntryPresentation.BeginCharSelectEntry();
        LobbyCharSelectEntryPresentation.TryCompleteEntry(entry);
        LobbyCharSelectEntryPresentation.TryCompleteEntry(entry);
        LobbyCharSelectEntryPresentation.OnRosterBuildFinished(entry);

        Assert.AreEqual(1, _charSelect.ShowCount);
        Assert.AreEqual(1, _loginUi.RevealCount);
    }

    [Test]
    public void OnAuthAllowed_uses_coordinator_for_char_creation_back_and_zone_paths()
    {
        var flow = new LobbyFlowController();
        flow.Attach(_gameManager);
        _gameManager.GameState = GameState.CHAR_SELECT;

        flow.OnAuthAllowed();

        Assert.IsTrue(_camera.IsCharSelectCameraActive());
        Assert.IsTrue(_charSelect.IsWindowVisible);
        AssertForestOverlayInvariant();
    }

    void AssertForestOverlayInvariant()
    {
        bool forest = IsForestLoginCameraActive();
        bool visible = _charSelect != null && _charSelect.IsWindowVisible;
        Assert.IsFalse(
            LobbyCharSelectEntryPolicy.IsForestOverlayViolation(visible, forest),
            "CharSelectWindow must not be visible while Login forest camera is active");
    }

    bool IsForestLoginCameraActive()
    {
        Camera active = GetActiveCamera(_camera);
        return LoginLobbyPresentation.IsForestLoginCamera(active);
    }

    static Camera GetActiveCamera(LoginCameraManager manager)
    {
        if (manager == null)
            return null;
        FieldInfo field = typeof(LoginCameraManager).GetField("_activeCamera", InstanceAny);
        return (Camera)field.GetValue(manager);
    }

    static void BuildMinimalWindowElement(CharSelectWindow window)
    {
        var doc = window.gameObject.AddComponent<UnityEngine.UIElements.UIDocument>();
        var root = new UnityEngine.UIElements.VisualElement { name = "CharSelectRoot" };
        doc.rootVisualElement.Add(root);
        FieldInfo ele = typeof(L2Window).GetField("_windowEle", InstanceAny);
        ele.SetValue(window, root);
        FieldInfo hidden = typeof(L2Window).GetField("_isWindowHidden", InstanceAny);
        hidden.SetValue(window, true);
    }

    static void PinLegacySingleton(Component component, Type holderType)
    {
        FieldInfo field = holderType.GetField("_instance", StaticAny);
        field.SetValue(null, component);
    }

    static void IgnoreEditModeAudioBootstrap(Action action)
    {
        try { action(); }
        catch (InvalidOperationException e) when (e.Message.Contains("DontDestroyOnLoad")) { }
    }

    sealed class CountingCharSelectWindow : CharSelectWindow
    {
        public int ShowCount;

        public override void ShowWindow()
        {
            ShowCount++;
            base.ShowWindow();
        }
    }

    sealed class CountingLoginWindow : LoginWindow
    {
        public override void ShowWindow() { }

        public override void HideWindow() { }

        public override void ShowErrorText(string text) { }
    }

    sealed class CountingLoginUi : L2LoginUI
    {
        public int RevealCount;
        public int ShowLoginCount;

        public override void RevealCharSelectWindow()
        {
            RevealCount++;
            base.RevealCharSelectWindow();
        }

        public override void ShowLoginWindow()
        {
            ShowLoginCount++;
            base.ShowLoginWindow();
        }
    }
}