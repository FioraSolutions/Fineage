using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine.TestTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Users;
using UnityEngine.UIElements;

/// <summary>
/// #3019: camera RMB orbit / POV reset must respect UI press-ownership via
/// <see cref="L2GameUI.BlocksWorldPointerInput"/>, not the sticky <see cref="L2GameUI.MouseOverUI"/> flag alone.
/// </summary>
public sealed class Issue3019RightClickUiPressOwnershipEditModeTests
{
    const float PanelW = 1920f;
    const float PanelH = 1080f;

    static readonly BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;

    GameObject _inputGo;
    PlayerInput _playerInput;
    InputManager _input;
    Mouse _mouse;
    L2GameUI _ui;
    GameObject _uiGo;
    CameraController _camera;
    GameObject _camGo;
    GameObject _targetGo;
    IPanel _panel;
    PanelSettings _panelSettings;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        InputManager.UseDirectMousePolling = true;

        _mouse = InputSystem.AddDevice<Mouse>();
        InputSystem.AddDevice<Keyboard>();
        _mouse.MakeCurrent();

        _camGo = new GameObject("3019-cam");
        _camera = _camGo.AddComponent<CameraController>();
        _targetGo = new GameObject("3019-target");
        _targetGo.transform.rotation = Quaternion.Euler(0f, 77f, 0f);
        _camera.SetTarget(_targetGo);
        SetCameraHeading(_camera, 12f);
        CameraPacketServices.Bind(camera: _camera);

        _uiGo = new GameObject("3019-ui");
        _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
        _panelSettings.scaleMode = PanelScaleMode.ConstantPixelSize;
        _panel = CreateEditorPanel(_panelSettings);
        _ui = _uiGo.AddComponent<L2GameUI>();
        typeof(L2GameUI).GetMethod("Awake", F)?.Invoke(_ui, null);
        WireUiRoot(_ui, _panel);
        SystemUIPacketServices.Bind(ui: _ui);

        InputActionAsset asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/Scripts/Input/Inputs.inputactions");
        Assert.IsNotNull(asset, "Inputs.inputactions");

        _inputGo = new GameObject("3019-input");
        _playerInput = _inputGo.AddComponent<PlayerInput>();
        _playerInput.actions = asset;
        _input = _inputGo.AddComponent<InputManager>();
        typeof(InputManager).GetMethod("Awake", F)?.Invoke(_input, null);

        yield return null;

        InputActionMap inGameMap = _playerInput.actions.FindActionMap("InGame", throwIfNotFound: true);
        inGameMap.Enable();
        Assert.IsTrue(inGameMap.enabled, "InGame map must be enabled for synthetic mouse events");

        ResetMouseButtonsReleased(Vector2.zero);
    }

    [TearDown]
    public void TearDown()
    {
        InputManager.UseDirectMousePolling = false;

        typeof(InputManager).GetField("_instance", F)?.SetValue(null, null);
        typeof(ControllerPacketServices).GetField("_input", F)?.SetValue(null, null);
        typeof(CameraPacketServices).GetField("_camera", F)?.SetValue(null, null);
        typeof(SystemUIPacketServices).GetField("_ui", F)?.SetValue(null, null);

        if (_playerInput?.actions != null)
        {
            _playerInput.actions.FindActionMap("InGame", throwIfNotFound: false)?.Disable();
            _playerInput.DeactivateInput();
            _playerInput = null;
        }

        if (_inputGo != null)
            UnityEngine.Object.DestroyImmediate(_inputGo);
        if (_uiGo != null)
            UnityEngine.Object.DestroyImmediate(_uiGo);
        if (_camGo != null)
            UnityEngine.Object.DestroyImmediate(_camGo);
        if (_targetGo != null)
            UnityEngine.Object.DestroyImmediate(_targetGo);
        if (_panel != null)
        {
            _panel.visualTree.Clear();
            (_panel as IDisposable)?.Dispose();
            _panel = null;
        }
        if (_panelSettings != null)
            UnityEngine.Object.DestroyImmediate(_panelSettings);

        if (_mouse != null)
        {
            QueueMouseButtonsReleased(_mouse.position.ReadValue());
            InputSystem.RemoveDevice(_mouse);
        }
    }

    [Test]
    public void Rmb_down_on_ui_move_to_world_release_does_not_orbit_or_reset_pov()
    {
        _ui.MouseOverUI = true;
        float headingBefore = CameraHeading(_camera);

        PressRightButton(new Vector2(500f, 500f));
        _ui.MouseOverUI = false;
        DragRightButton(new Vector2(3f, 0f));
        ReleaseRightButton();

        Assert.IsFalse(_input.TurnCamera, "orbit must not start when RMB began over UI");
        Assert.AreEqual(headingBefore, CameraHeading(_camera), 0.001f, "POV must not reset when RMB began over UI");
    }

    [Test]
    public void Rmb_down_in_world_move_over_ui_drag_continues_world_style_release()
    {
        _ui.MouseOverUI = false;
        PressRightButton(new Vector2(200f, 200f));
        DragRightButton(new Vector2(4f, 0f));
        Assert.IsTrue(_input.TurnCamera, "orbit must start from world press");

        _ui.MouseOverUI = true;
        DragRightButton(new Vector2(4f, 0f));
        Assert.IsTrue(_input.TurnCamera, "orbit must continue after pointer moves over UI");

        float headingBefore = CameraHeading(_camera);
        ReleaseRightButton();
        Assert.AreEqual(headingBefore, CameraHeading(_camera), 0.001f, "orbit drag release must not POV-reset");
    }

    [Test]
    public void Rmb_down_on_ui_window_closes_before_release_no_pov_reset()
    {
        _ui.MouseOverUI = true;
        float headingBefore = CameraHeading(_camera);

        PressRightButton(new Vector2(600f, 600f));
        _ui.MouseOverUI = false;
        ReleaseRightButton();

        Assert.AreEqual(headingBefore, CameraHeading(_camera), 0.001f,
            "POV reset must stay suppressed when RMB press began over UI even if UI no longer blocks");
    }

    [Test]
    public void Scroll_zoom_blocked_over_ui_window_allowed_over_empty_transparent_hud()
    {
        VisualElement root = _panel.visualTree;
        root.Clear();
        var uiContainer = new VisualElement
        {
            name = "UIContainer",
            pickingMode = PickingMode.Ignore,
            style = { width = PanelW, height = PanelH, position = Position.Absolute }
        };
        root.Add(uiContainer);
        SetField(_ui, "_rootVisualContainer", uiContainer);
        LayoutPanel();

        var ignoreHud = new VisualElement
        {
            name = "TransparentHud",
            pickingMode = PickingMode.Ignore,
            style =
            {
                width = PanelW,
                height = PanelH,
                position = Position.Absolute,
                left = 0,
                top = 0
            }
        };
        uiContainer.Add(ignoreHud);

        var blockingWindow = new VisualElement
        {
            name = "InventoryWnd",
            pickingMode = PickingMode.Position,
            style =
            {
                width = 200f,
                height = 200f,
                position = Position.Absolute,
                left = 400f,
                top = 300f
            }
        };
        uiContainer.Add(blockingWindow);
        LayoutPanel();

        Assert.IsFalse(_ui.BlocksWorldPointerInput(),
            "empty transparent HUD must not block world pointer input");
        Assert.IsFalse(_ui.IsPointerOverPanel(), "Ignore picking must not count as over-panel");

        QueueScroll(120f, new Vector2(100f, 100f));
        Assert.AreNotEqual(0f, _input.ZoomAxis, "scroll should pass over empty HUD");

        QueueScroll(120f, new Vector2(450f, 350f));
        Assert.AreEqual(0f, _input.ZoomAxis, 0.001f, "scroll must be blocked over a real UI window");
        Assert.IsTrue(_ui.BlocksWorldPointerInput(), "pointer over inventory panel must block world input");
    }

    [Test]
    public void Focus_loss_while_rmb_held_in_world_resets_ownership()
    {
        _ui.MouseOverUI = false;
        PressRightButton(new Vector2(250f, 250f));
        DragRightButton(new Vector2(2f, 0f));
        Assert.IsTrue(_input.TurnCamera);
        Assert.AreEqual(RightClickPressOwner.World, RightClickOwnership().Owner);

        typeof(InputManager).GetMethod("OnApplicationFocus", F)?.Invoke(_input, new object[] { false });

        Assert.IsFalse(_input.TurnCamera, "focus loss must clear orbit");
        AssertOwnershipCleared();
    }

    [Test]
    public void Focus_loss_while_rmb_held_in_ui_resets_ownership()
    {
        _ui.MouseOverUI = true;
        PressRightButton(new Vector2(250f, 250f));

        Assert.AreEqual(RightClickPressOwner.Ui, RightClickOwnership().Owner);
        Assert.IsFalse(_input.TurnCamera);

        typeof(InputManager).GetMethod("OnApplicationFocus", F)?.Invoke(_input, new object[] { false });

        Assert.IsFalse(_input.TurnCamera);
        AssertOwnershipCleared();
    }

    [Test]
    public void Disable_while_rmb_held_clears_capture_state()
    {
        _ui.MouseOverUI = false;
        PressRightButton(new Vector2(250f, 250f));
        DragRightButton(new Vector2(2f, 0f));
        Assert.IsTrue(_input.TurnCamera);

        _input.enabled = false;
        // EditMode does not always dispatch Behaviour.OnDisable when toggling enabled on a test-created component.
        typeof(InputManager).GetMethod("OnDisable", F)?.Invoke(_input, null);
        Assert.IsFalse(_input.TurnCamera, "disable must clear orbit");
        AssertOwnershipCleared();
        _input.enabled = true;
    }

    RightClickPointerOwnership RightClickOwnership() =>
        GetField<RightClickPointerOwnership>(_input, "_rightClickPointerOwnership");

    void AssertOwnershipCleared()
    {
        RightClickPointerOwnership ownership = RightClickOwnership();
        Assert.AreEqual(RightClickPressOwner.None, ownership.Owner);
        Assert.IsFalse(ownership.OrbitDrag);
    }

    void PressRightButton(Vector2 screenPos)
    {
        StepMouse(screenPos, buttons: 0, delta: Vector2.zero);
        StepMouse(screenPos, buttons: 2, delta: Vector2.zero);
    }

    void DragRightButton(Vector2 delta)
    {
        Vector2 pos = _mouse.position.ReadValue() + delta;
        StepMouse(pos, buttons: 2, delta: delta);
    }

    void ReleaseRightButton()
    {
        Vector2 pos = _mouse.position.ReadValue();
        if (!_mouse.rightButton.isPressed)
            StepMouse(pos, buttons: 2, delta: Vector2.zero);
        StepMouse(pos, buttons: 0, delta: Vector2.zero);
    }

    void ResetMouseButtonsReleased(Vector2 position) => StepMouse(position, buttons: 0, delta: Vector2.zero);

    void QueueMouseButtonsReleased(Vector2 position)
    {
        MouseState state = new MouseState { position = position, delta = Vector2.zero };
        state = state.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left, false);
        state = state.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Right, false);
        InputSystem.QueueStateEvent(_mouse, state);
        InputSystem.Update();
    }

    void QueueScroll(float scrollY, Vector2 screenPos)
    {
        StepMouse(screenPos, buttons: 0, delta: Vector2.zero, scroll: new Vector2(0f, scrollY));
    }

    void StepMouse(Vector2 position, int buttons, Vector2 delta, Vector2? scroll = null)
    {
        MouseState state = new MouseState
        {
            position = position,
            delta = delta,
            scroll = scroll ?? _mouse.scroll.ReadValue()
        };
        state = state.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left, (buttons & 1) != 0);
        state = state.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Right, (buttons & 2) != 0);
        InputSystem.QueueStateEvent(_mouse, state);
        InputSystem.Update();
        InvokeUpdateInputs();
    }

    void InvokeUpdateInputs() =>
        typeof(InputManager).GetMethod("UpdateInputs", F)?.Invoke(_input, null);

    static float CameraHeading(CameraController camera) =>
        (float)typeof(CameraController).GetField("_x", F).GetValue(camera);

    static void SetCameraHeading(CameraController camera, float heading) =>
        typeof(CameraController).GetField("_x", F).SetValue(camera, heading);

    static IPanel CreateEditorPanel(PanelSettings settings)
    {
        Type panelType = typeof(IPanel).Assembly.GetType("UnityEngine.UIElements.Panel");
        Assert.IsNotNull(panelType, "UI Toolkit Panel type");
        MethodInfo create = panelType.GetMethod("CreateEditorPanel", F);
        Assert.IsNotNull(create, "Panel.CreateEditorPanel");
        IPanel panel = (IPanel)create.Invoke(null, new object[] { settings });
        panel.visualTree.style.width = PanelW;
        panel.visualTree.style.height = PanelH;
        return panel;
    }

    static void WireUiRoot(L2GameUI ui, IPanel panel)
    {
        VisualElement root = panel.visualTree;
        var uiContainer = new VisualElement
        {
            name = "UIContainer",
            pickingMode = PickingMode.Ignore,
            style = { width = PanelW, height = PanelH, position = Position.Absolute }
        };
        root.Add(uiContainer);
        SetField(ui, "_rootElement", root);
        SetField(ui, "_rootVisualContainer", uiContainer);
        SetField(ui, "_uiLoaded", true);
        LayoutPanel(panel);
    }

    void LayoutPanel() => LayoutPanel(_panel);

    static void LayoutPanel(IPanel panel)
    {
        MethodInfo applyStyles = panel.GetType().GetMethod("ApplyStyles", F);
        MethodInfo validateLayout = panel.GetType().GetMethod("ValidateLayout", F);
        applyStyles.Invoke(panel, null);
        validateLayout.Invoke(panel, null);
    }

    static void SetField(object target, string name, object value)
    {
        FieldInfo field = null;
        for (Type type = target.GetType(); type != null && field == null; type = type.BaseType)
            field = type.GetField(name, F);
        Assert.IsNotNull(field, $"field {name} on {target.GetType().Name}");
        field.SetValue(target, value);
    }

    static T GetField<T>(object target, string name)
    {
        FieldInfo field = null;
        for (Type type = target.GetType(); type != null && field == null; type = type.BaseType)
            field = type.GetField(name, F);
        Assert.IsNotNull(field, $"field {name} on {target.GetType().Name}");
        return (T)field.GetValue(target);
    }
}