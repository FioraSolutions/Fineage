using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>PlayMode probes for char-select → world handoff (#2779).</summary>
public sealed class WorldEntryHandoffPlayModeTests
{
    const string MenuScene = "Menu";

    GameObject _gameRoot;
    GameObject _stubs;
    SceneLoader _loader;
    HandoffPlayModeCharSelect _charSelect;

    [SetUp]
    public void SetUp()
    {
        WorldEntryHandoffDiagnostics.Reset();
        LoginPresentationGate.Reset();
        AppFlow.Reset();
    }

    [TearDown]
    public void TearDown()
    {
        if (_gameRoot != null)
            Object.Destroy(_gameRoot);
        if (_stubs != null)
            Object.Destroy(_stubs);
        LoginPacketServices.ClearLoginRuntime();
        WorldEntryHandoffDiagnostics.Reset();
        AppFlow.Reset();
        LoginPresentationGate.Reset();
    }

    [UnityTest]
    public IEnumerator Handoff_diagnostics_record_menu_state_at_SelectCharacter_send()
    {
        WorldEntryHandoffDiagnostics.NotifySelectCharacterSent(menuSceneLoaded: true);
        yield return null;
        Assert.AreEqual(1, WorldEntryHandoffDiagnostics.SelectCharacterSendCount);
        Assert.IsTrue(WorldEntryHandoffDiagnostics.MenuSceneLoadedAtLastSelectCharacterSend);
    }

    [UnityTest]
    [Timeout(120000)]
    public IEnumerator Start_handoff_records_SelectCharacter_while_Menu_is_loaded()
    {
        yield return BootMenuAndGameLoader();
        LoginPresentationGate.MarkWorldReady();

        AppFlow.EnterFrontEndLoading();
        AppFlow.SyncCharSelectPhase();
        AssertBeginEntering(_charSelect);

        Assert.IsNotNull(NetSession.TryGetBound(), "production NetSession required for handoff probe");

        var entry = new WorldEntryCharacter(1, "Probe", 0);
        Assert.IsTrue(_loader.TryStartWorldEntryFromCharSelect(entry));

        float deadline = Time.realtimeSinceStartup + 100f;
        while (WorldEntryHandoffDiagnostics.SelectCharacterSendCount == 0
               && Time.realtimeSinceStartup < deadline)
            yield return null;

        Assert.Greater(WorldEntryHandoffDiagnostics.SelectCharacterSendCount, 0);
        Assert.IsTrue(
            WorldEntryHandoffDiagnostics.MenuSceneLoadedAtLastSelectCharacterSend,
            "SelectCharacter must be sent before Menu.unity unloads");
    }

    [UnityTest]
    [Timeout(20000)]
    public IEnumerator CharSelect_network_phase_timeout_elapses_in_player_loop()
    {
        float start = Time.realtimeSinceStartup;
        while (!CharSelectNetworkPhase.HasTimedOut(Time.realtimeSinceStartup - start, stillEntering: true))
            yield return null;

        Assert.GreaterOrEqual(Time.realtimeSinceStartup - start, CharSelectEnterGuard.TimeoutSeconds);
    }

    IEnumerator BootMenuAndGameLoader()
    {
        Scene menu = SceneManager.GetSceneByName(MenuScene);
        if (!menu.IsValid() || !menu.isLoaded)
        {
            AsyncOperation op = SceneManager.LoadSceneAsync(MenuScene, LoadSceneMode.Single);
            while (op != null && !op.isDone)
                yield return null;
        }

        _stubs = new GameObject("WorldEntryHandoffStubs");
        _charSelect = _stubs.AddComponent<HandoffPlayModeCharSelect>();
        PinSingleton(_charSelect, typeof(CharSelectWindow));

        GameObject prefab = Resources.Load<GameObject>("Prefab/Game");
        Assert.IsNotNull(prefab, "Resources/Prefab/Game missing");
        _gameRoot = Object.Instantiate(prefab);

        float bootDeadline = Time.realtimeSinceStartup + 60f;
        while (Time.realtimeSinceStartup < bootDeadline)
        {
#pragma warning disable CS0618
            _loader = SceneLoader.Instance;
#pragma warning restore CS0618
            if (_loader != null && NetSession.TryGetBound() != null)
                break;
            yield return null;
        }

        Assert.IsNotNull(_loader, "SceneLoader missing from production Game prefab");
    }

    static void PinSingleton(Component component, System.Type holderType)
    {
        FieldInfo field = holderType.GetField("_instance", BindingFlags.Static | BindingFlags.NonPublic);
        Assert.IsNotNull(field, holderType.Name + "._instance missing");
        field.SetValue(null, component);
    }

    static void AssertBeginEntering(CharSelectWindow window)
    {
        FieldInfo enterField = typeof(CharSelectWindow).GetField(
            "_enterWorld",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(enterField, "CharSelectWindow._enterWorld missing");
        var guard = (CharSelectEnterGuard)enterField.GetValue(window);
        Assert.IsTrue(guard.TryBegin());
    }

    sealed class HandoffPlayModeCharSelect : CharSelectWindow
    {
        public override void ShowWindow() { }

        public override void HideWindow() { }
    }
}