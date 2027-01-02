using System;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// FIN-1013 / P0-6 PR B: <see cref="NetNpcWindows.Tick"/> wired from <see cref="NetSession"/> and
/// <see cref="L2GameUI.BlocksWorldPointerInput"/> reconciles sticky <see cref="L2UI.MouseOverUI"/> via live pick.
/// </summary>
public sealed class Fin1013NpcTickPointerPickEditModeTests
{
    const float PanelW = 1920f;
    const float PanelH = 1080f;
    static readonly BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;

    GameObject _worldGo;
    World _world;
    L2GameUI _ui;
    GameObject _uiGo;
    IPanel _panel;
    PanelSettings _panelSettings;

    [SetUp]
    public void SetUp()
    {
        NetNpcSession.Reset();
        _worldGo = new GameObject("fin1013-world");
        _world = _worldGo.AddComponent<World>();
        WorldApplyPacketServices.Bind(gameWorld: _world, manager: null, worldApply: null);

        _uiGo = new GameObject("fin1013-ui");
        _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
        _panelSettings.scaleMode = PanelScaleMode.ConstantPixelSize;
        _panel = CreateEditorPanel(_panelSettings);
        _ui = _uiGo.AddComponent<L2GameUI>();
        typeof(L2GameUI).GetMethod("Awake", F)?.Invoke(_ui, null);
        WireUiRoot(_ui, _panel);
    }

    [TearDown]
    public void TearDown()
    {
        WorldApplyPacketServices.Bind(gameWorld: null, manager: null, worldApply: null);
        if (_uiGo != null)
            UnityEngine.Object.DestroyImmediate(_uiGo);
        if (_worldGo != null)
            UnityEngine.Object.DestroyImmediate(_worldGo);
        if (_panel != null)
        {
            _panel.visualTree.Clear();
            (_panel as IDisposable)?.Dispose();
            _panel = null;
        }

        if (_panelSettings != null)
            UnityEngine.Object.DestroyImmediate(_panelSettings);
        NetNpcSession.Reset();
    }

    [Test]
    public void NetSession_Update_calls_NetNpcWindows_Tick()
    {
        string src = File.ReadAllText("Assets/Scripts/Networking/Net/NetSession.Lifecycle.cs");
        StringAssert.Contains("NetNpcWindows.Tick()", src);
    }

    [Test]
    public void Tick_closes_npc_dialog_when_active_npc_is_missing_from_world()
    {
        NetNpcSession.OpenDialog(9001);
        Assert.IsTrue(NetNpcSession.WindowsOpen);

        NetNpcWindows.Tick();

        Assert.IsFalse(NetNpcSession.WindowsOpen, "missing NPC entity must close open NPC windows");
    }

    [Test]
    public void BlocksWorldPointerInput_clears_sticky_MouseOverUI_when_pick_is_empty_hud()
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

        _ui.MouseOverUI = true;
        Assert.IsFalse(_ui.IsPointerOverPanel(), "test pre: live pick must be empty HUD");

        Assert.IsFalse(_ui.BlocksWorldPointerInput(),
            "stale MouseOverUI must not block world pointer when live pick is empty");
        Assert.IsFalse(_ui.MouseOverUI, "sync must clear sticky MouseOverUI after empty pick");
    }

    [Test]
    public void BlocksWorldPointerInput_still_blocks_over_real_window_after_sync()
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
        var blockingWindow = new VisualElement
        {
            name = "ShopWnd",
            pickingMode = PickingMode.Position,
            style =
            {
                width = 160f,
                height = 160f,
                position = Position.Absolute,
                left = 0f,
                top = 0f
            }
        };
        uiContainer.Add(blockingWindow);
        SetField(_ui, "_rootVisualContainer", uiContainer);
        LayoutPanel();

        _ui.MouseOverUI = false;
        Assert.IsTrue(_ui.BlocksWorldPointerInput(), "live pick over shop window must block world pointer");
        Assert.IsTrue(_ui.MouseOverUI, "sync must set MouseOverUI when pick hits a blocking panel");
    }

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
}