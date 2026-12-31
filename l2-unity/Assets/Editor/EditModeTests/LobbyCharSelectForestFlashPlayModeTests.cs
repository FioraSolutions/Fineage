using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

/// <summary>#3182 PlayMode — frame-by-frame forest overlay guard during real roster apply order.</summary>
public sealed class LobbyCharSelectForestFlashPlayModeTests
{
    const string CamerasPath = "Assets/Resources/Data/Maps/l2_lobby/Cameras.prefab";
    const BindingFlags InstanceAny = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    const BindingFlags StaticAny = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    readonly List<GameObject> _spawned = new List<GameObject>();

    [UnitySetUp]
    public IEnumerator EnterPlay()
    {
        yield return new EnterPlayMode();
    }

    [UnityTearDown]
    public IEnumerator ExitPlay()
    {
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator SetLobbyCharacters_before_OnAuthAllowed_never_overlays_forest()
    {
        LobbyCharSelectEntryPresentation.InvalidateActiveEntry();
        LobbyCharSelectHallPresentation.CancelHallWatchdog();

        GameObject gmGo = new GameObject("GM");
        _spawned.Add(gmGo);
        GameManager gm = gmGo.AddComponent<GameManager>();
        gm.GameState = GameState.SERVER_LIST;

        GameObject rigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CamerasPath);
        GameObject rig = Object.Instantiate(rigPrefab);
        _spawned.Add(rig);
        LoginCameraManager camera = rig.GetComponentInChildren<LoginCameraManager>(true);
        Pin(typeof(LoginCameraManager), camera);

        GameObject ui = new GameObject("Ui");
        _spawned.Add(ui);
        var charSelect = ui.AddComponent<TrackableCharSelectWindow>();
        Pin(typeof(CharSelectWindow), charSelect);
        BuildWindow(charSelect);
        var server = ui.AddComponent<ServerSelectWindow>();
        Pin(typeof(ServerSelectWindow), server);
        server.ShowWindow();
        ui.AddComponent<L2LoginUI>();
        Pin(typeof(L2LoginUI), ui.GetComponent<L2LoginUI>());

        GameObject selectorGo = new GameObject("Selector");
        _spawned.Add(selectorGo);
        CharacterSelector selector = selectorGo.AddComponent<CharacterSelector>();
        Pin(typeof(CharacterSelector), selector);
        App.InjectGameObject(selectorGo);

        var flow = new LobbyFlowController();
        flow.Attach(gm);
        LobbyUiPacketServices.Bind(loginUi: ui.GetComponent<L2LoginUI>());

        selector.SetLobbyCharacters(new LobbyCharacter[0], 0);
        Assert.IsTrue(selector.IsLobbyRosterPresentationPending());

        gm.GameState = GameState.CHAR_SELECT;
        flow.OnAuthAllowed();

        for (int frame = 0; frame < 120; frame++)
        {
            AssertOverlay(charSelect, camera);
            if (charSelect.IsWindowVisible && camera.IsCharSelectCameraActive())
                yield break;
            yield return null;
        }

        Assert.IsTrue(charSelect.IsWindowVisible);
        Assert.IsTrue(camera.IsCharSelectCameraActive());
        AssertOverlay(charSelect, camera);

        foreach (GameObject go in _spawned)
        {
            if (go != null)
                Object.Destroy(go);
        }

        _spawned.Clear();
    }

    static void AssertOverlay(TrackableCharSelectWindow charSelect, LoginCameraManager camera)
    {
        FieldInfo activeField = typeof(LoginCameraManager).GetField("_activeCamera", InstanceAny);
        var active = (Camera)activeField.GetValue(camera);
        bool forest = LoginLobbyPresentation.IsForestLoginCamera(active);
        Assert.IsFalse(
            LobbyCharSelectEntryPolicy.IsForestOverlayViolation(charSelect.IsWindowVisible, forest));
    }

    static void BuildWindow(CharSelectWindow window)
    {
        var doc = window.gameObject.AddComponent<UnityEngine.UIElements.UIDocument>();
        var root = new UnityEngine.UIElements.VisualElement();
        doc.rootVisualElement.Add(root);
        typeof(L2Window).GetField("_windowEle", InstanceAny).SetValue(window, root);
        typeof(L2Window).GetField("_isWindowHidden", InstanceAny).SetValue(window, true);
    }

    static void Pin(System.Type type, Component component) =>
        type.GetField("_instance", StaticAny).SetValue(null, component);

    sealed class TrackableCharSelectWindow : CharSelectWindow { }
}