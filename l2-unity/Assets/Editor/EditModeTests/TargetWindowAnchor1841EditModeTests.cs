using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Refs #1841: TargetStatusWnd top-left anchor survives target/expand transitions and drag restore.</summary>
public sealed class TargetWindowAnchor1841EditModeTests
{
    const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    const int LocalObjectId = 52_001;
    const float PanelW = 1280f;
    const float PanelH = 720f;

    GameObject _go;
    TargetWindow _window;
    VisualElement _host;
    IPanel _panel;
    PanelSettings _panelSettings;

    [SetUp]
    public void SetUp()
    {
        InterludeWindowLayout.ResetForEditModeTests();
        TargetKindResolver.ResolveLocalPlayerObjectId = () => LocalObjectId;
        ClearPrefs();
    }

    [TearDown]
    public void TearDown()
    {
        ClearPrefs();
        RemovePanelHosts();
        if (_panelSettings != null)
            Object.DestroyImmediate(_panelSettings);
        if (_go != null)
            Object.DestroyImmediate(_go);
        _panel = null;
    }

    static void ClearPrefs()
    {
        PlayerPrefs.DeleteKey(TargetWindow.PrefLeft);
        PlayerPrefs.DeleteKey(TargetWindow.PrefTop);
    }

    [Test]
    public void Default_undragged_top_center_world_bound_at_552_compact_and_expanded()
    {
        EnsureBuilt();
        Bind(TargetKind.Mob);
        Assert.AreEqual(TargetWindow.TargetStatusWndWidthPx, WindowEle(_window).resolvedStyle.width, 0.5f);
        AssertParentX(552f, "compact default");
        Assert.AreEqual(46f, WindowEle(_window).resolvedStyle.height, 0.5f);

        Bind(TargetKind.Player, expanded: true);
        Assert.AreEqual(TargetWindow.TargetStatusWndWidthPx, WindowEle(_window).resolvedStyle.width, 0.5f);
        AssertParentX(552f, "expanded default (same width → stays centered)");
        Assert.AreEqual(76f, WindowEle(_window).resolvedStyle.height, 0.5f);
    }

    [Test]
    public void Monster_player_expanded_monster_keeps_identical_screen_position()
    {
        EnsureBuilt();
        Bind(TargetKind.Mob);
        Vector2 mobPos = TopLeftInParent(_window);

        Bind(TargetKind.Player, expanded: true);
        Vector2 playerPos = TopLeftInParent(_window);
        Assert.AreEqual(mobPos.x, playerPos.x, 0.5f);
        Assert.AreEqual(mobPos.y, playerPos.y, 0.5f);

        Bind(TargetKind.Mob);
        Assert.AreEqual(mobPos.x, TopLeftInParent(_window).x, 0.5f);
        Assert.AreEqual(mobPos.y, TopLeftInParent(_window).y, 0.5f);
    }

    [Test]
    public void Saved_drag_applied_on_first_layout_and_survives_expand_target_change_rebuild()
    {
        PlayerPrefs.SetFloat(TargetWindow.PrefLeft, 400f);
        PlayerPrefs.SetFloat(TargetWindow.PrefTop, 120f);
        EnsureBuilt();
        AssertParentX(400f, "first layout with saved prefs");
        AssertParentY(120f, "first layout with saved prefs");

        Bind(TargetKind.Player, expanded: true);
        AssertParentX(400f, "after expand");
        AssertParentY(120f, "after expand");

        Bind(TargetKind.Mob);
        AssertParentX(400f, "after target change");

        Object.DestroyImmediate(_go);
        _go = null;
        _window = null;
        EnsureBuilt();
        AssertParentX(400f, "after rebuild");
        AssertParentY(120f, "after rebuild");
    }

    [Test]
    public void Right_edge_saved_prefs_clamp_display_on_screen_without_overwriting_prefs()
    {
        const float savedLeft = 1200f;
        const float savedTop = 8f;
        PlayerPrefs.SetFloat(TargetWindow.PrefLeft, savedLeft);
        PlayerPrefs.SetFloat(TargetWindow.PrefTop, savedTop);
        EnsureBuilt();
        AssertParentX(1104f, "clamped display x");
        Assert.AreEqual(savedLeft, PlayerPrefs.GetFloat(TargetWindow.PrefLeft), 0.01f);

        Bind(TargetKind.Player, expanded: true);
        ForceLayout();
        Rect bounds = WindowEle(_window).worldBound;
        Assert.LessOrEqual(bounds.xMax, PanelW + 0.5f);
        Assert.GreaterOrEqual(bounds.xMin, -0.5f);
        Assert.AreEqual(savedLeft, PlayerPrefs.GetFloat(TargetWindow.PrefLeft), 0.01f);
    }

    [TestCase(1f)]
    [TestCase(1.5f)]
    public void Drag_start_does_not_jump_visible_position(float uiScale)
    {
        EnsureBuilt(uiScale, wireDrag: true);
        Bind(TargetKind.Mob);
        VisualElement root = WindowEle(_window);
        Vector2 before = TopLeftInParent(_window);

        InvokePrivate(_window, "OnTargetWindowDragStarted");
        ForceLayout();
        Assert.AreEqual(before.x, TopLeftInParent(_window).x, 0.5f, "drag start must not shift X at scale " + uiScale);
        Assert.AreEqual(before.y, TopLeftInParent(_window).y, 0.5f, "drag start must not shift Y at scale " + uiScale);

        // DragManipulator applies evt.position delta to style.left/top (parent-local pixels).
        const float pointerDelta = 12f;
        SimulateDragDelta(root, new Vector2(pointerDelta, 0f));
        Assert.AreEqual(before.x + pointerDelta, TopLeftInParent(_window).x, 0.75f,
            "pointer delta is panel space → same parent-local shift at scale " + uiScale);
    }

    [TestCase(1f)]
    [TestCase(1.5f)]
    public void Completed_drag_survives_restart_at_same_ui_scale(float uiScale)
    {
        EnsureBuilt(uiScale, wireDrag: true);
        Bind(TargetKind.Mob);
        Vector2 before = TopLeftInParent(_window);
        SimulateFullDrag(WindowEle(_window), new Vector2(55f, 33f));
        Vector2 afterDrag = TopLeftInParent(_window);
        Assert.AreEqual(before.x + 55f, afterDrag.x, 0.75f);
        Assert.AreEqual(before.y + 33f, afterDrag.y, 0.75f);
        Assert.AreEqual(afterDrag.x, PlayerPrefs.GetFloat(TargetWindow.PrefLeft), 0.75f);
        Assert.AreEqual(afterDrag.y, PlayerPrefs.GetFloat(TargetWindow.PrefTop), 0.75f);

        Object.DestroyImmediate(_go);
        _go = null;
        _window = null;
        EnsureBuilt(uiScale, wireDrag: true);
        AssertParentX(afterDrag.x, "restarted at scale " + uiScale);
        AssertParentY(afterDrag.y, "restarted at scale " + uiScale);
    }

    [Test]
    public void Resolution_change_keeps_default_centered_and_dragged_visible_without_pref_overwrite()
    {
        EnsureBuilt();
        Bind(TargetKind.Mob);
        AssertParentX(552f, "1280 default");

        _host.style.width = 1920f;
        ForceLayout();
        _window.ApplyScreenPosition();
        ForceLayout();
        AssertParentX(872f, "1920 default stays TOP_CENTER");

        PlayerPrefs.SetFloat(TargetWindow.PrefLeft, 1200f);
        PlayerPrefs.SetFloat(TargetWindow.PrefTop, 8f);
        SetPrivate(_window, "_prefsLoaded", false);
        SetPrivate(_window, "_hasSavedTopLeft", false);
        _window.ApplyScreenPosition();
        ForceLayout();
        AssertParentX(1200f, "1200 is in-range at 1920-wide host, not clamped");
        Assert.AreEqual(1200f, PlayerPrefs.GetFloat(TargetWindow.PrefLeft), 0.01f);

        _host.style.width = 900f;
        ForceLayout();
        _window.ApplyScreenPosition();
        ForceLayout();
        AssertParentX(724f, "900-wide host clamps 1200 saved to 724 for display");
        Assert.AreEqual(1200f, PlayerPrefs.GetFloat(TargetWindow.PrefLeft), 0.01f, "clamp must not rewrite prefs");

        _host.style.width = 1920f;
        ForceLayout();
        _window.ApplyScreenPosition();
        ForceLayout();
        AssertParentX(1200f, "restoring wide host restores unclamped saved position");
        Assert.AreEqual(1200f, PlayerPrefs.GetFloat(TargetWindow.PrefLeft), 0.01f);
    }

    void EnsureBuilt(float uiScale = 1f, bool wireDrag = false)
    {
        if (_panel == null)
        {
            System.Type panelType = typeof(IPanel).Assembly.GetType("UnityEngine.UIElements.Panel");
            MethodInfo createEditorPanel = panelType.GetMethod(
                "CreateEditorPanel",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            ThemeStyleSheet theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(
                "Assets/Resources/Unity/UI Toolkit/UnityDefaultRuntimeTheme.tss");
            _panelSettings.themeStyleSheet = theme;
            _panel = (IPanel)createEditorPanel.Invoke(null, new object[] { _panelSettings });
            _panel.visualTree.style.width = PanelW;
            _panel.visualTree.style.height = PanelH;
            StyleSheet sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(
                "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss");
            if (!_panel.visualTree.styleSheets.Contains(sheet))
                _panel.visualTree.styleSheets.Add(sheet);
        }

        RemovePanelHosts();

        _host = new VisualElement { name = "TargetAnchorHost" };
        _host.style.width = PanelW;
        _host.style.height = PanelH;
        if (uiScale > 1.001f)
            _host.style.scale = new Scale(new Vector3(uiScale, uiScale, 1f));
        _panel.visualTree.Add(_host);

        if (_go == null)
        {
            _go = new GameObject("TargetWindowAnchor1841");
            _window = _go.AddComponent<TargetWindow>();
        }

        _window.BuildForEditModeTests(_host, wireDrag);
        ForceLayout();
    }

    void RemovePanelHosts()
    {
        if (_panel == null)
            return;
        VisualElement tree = _panel.visualTree;
        for (int i = tree.childCount - 1; i >= 0; i--)
        {
            VisualElement child = tree[i];
            if (child.name == "TargetAnchorHost")
                child.RemoveFromHierarchy();
        }
        _host = null;
    }

    void Bind(TargetKind kind, bool expanded = false)
    {
        SetPrivate(_window, "_expanded", expanded);
        InvokePrivate(_window, "BindTarget", TargetDataFor(kind));
        ForceLayout();
    }

    static TargetData TargetDataFor(TargetKind kind)
    {
        if (kind == TargetKind.None)
            return null;
        var identity = new EntityIdentity();
        switch (kind)
        {
            case TargetKind.Player:
                identity.Id = LocalObjectId + 5;
                identity.EntityType = EntityType.Player;
                identity.Name = "ClanPlayer";
                identity.ClanId = 9001;
                break;
            case TargetKind.Mob:
                identity.Id = 9901;
                identity.EntityType = EntityType.Monster;
                identity.NpcId = 20433;
                identity.Name = "FesteringBat";
                break;
        }

        var data = new TargetData(null);
        SetPrivateField(data, "_identity", identity);
        return data;
    }

    void SimulateDragDelta(VisualElement root, Vector2 pointerDelta)
    {
        Vector2 center = root.worldBound.center;
        SendPointerDown(root, center);
        ForceLayout();
        SendPointerMove(root, center + pointerDelta);
        ForceLayout();
    }

    void SimulateFullDrag(VisualElement root, Vector2 pointerDelta)
    {
        Vector2 center = root.worldBound.center;
        SendPointerDown(root, center);
        ForceLayout();
        SendPointerMove(root, center + pointerDelta);
        ForceLayout();
        SendPointerUp(root, center + pointerDelta);
        ForceLayout();
    }

    static void SendPointerDown(VisualElement root, Vector2 panelPosition)
    {
        var down = new UnityEngine.Event { type = EventType.MouseDown, button = 0, mousePosition = panelPosition, clickCount = 1 };
        using (PointerDownEvent start = PointerDownEvent.GetPooled(down))
        {
            start.target = root;
            SendImmediate(root, start);
        }
    }

    static void SendPointerMove(VisualElement root, Vector2 panelPosition)
    {
        using (PointerMoveEvent move = PointerMoveEvent.GetPooled(
            new UnityEngine.Event { type = EventType.MouseMove, mousePosition = panelPosition }))
        {
            move.target = root;
            SendImmediate(root, move);
        }
    }

    static void SendPointerUp(VisualElement root, Vector2 panelPosition)
    {
        using (PointerUpEvent up = PointerUpEvent.GetPooled(
            new UnityEngine.Event { type = EventType.MouseUp, button = 0, mousePosition = panelPosition, clickCount = 1 }))
        {
            up.target = root;
            SendImmediate(root, up);
        }
    }

    static void SendImmediate(VisualElement target, EventBase evt)
    {
        MethodInfo send = null;
        foreach (MethodInfo mi in typeof(VisualElement).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic))
        {
            ParameterInfo[] ps = mi.GetParameters();
            if (mi.Name == "SendEvent" && ps.Length == 2 && ps[0].ParameterType == typeof(EventBase))
                send = mi;
        }
        Assert.IsNotNull(send, "VisualElement.SendEvent");
        System.Type modeType = send.GetParameters()[1].ParameterType;
        send.Invoke(target, new object[] { evt, System.Enum.Parse(modeType, "Immediate") });
    }

    void ForceLayout()
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        MethodInfo applyStyles = _panel.GetType().GetMethod("ApplyStyles", flags);
        MethodInfo validateLayout = _panel.GetType().GetMethod("ValidateLayout", flags);
        applyStyles.Invoke(_panel, null);
        validateLayout.Invoke(_panel, null);
    }

    void AssertParentX(float expected, string context) =>
        Assert.AreEqual(expected, TopLeftInParent(_window).x, 0.75f, context);

    void AssertParentY(float expected, string context) =>
        Assert.AreEqual(expected, TopLeftInParent(_window).y, 0.75f, context);

    static Vector2 TopLeftInParent(TargetWindow window)
    {
        VisualElement ele = WindowEle(window);
        VisualElement parent = ele.parent;
        Assert.IsNotNull(parent, "TargetStatusWnd parent");
        Rect world = ele.worldBound;
        Vector2 local = parent.WorldToLocal(new Vector2(world.xMin, world.yMin));
        return local;
    }

    static VisualElement WindowEle(TargetWindow window) =>
        (VisualElement)typeof(L2Window).GetField("_windowEle", F).GetValue(window);

    static void SetPrivate(object target, string name, object value) =>
        SetPrivateField(target, name, value);

    static void SetPrivateField(object target, string fieldName, object value)
    {
        System.Type type = target.GetType();
        while (type != null)
        {
            FieldInfo fi = type.GetField(fieldName, F);
            if (fi != null)
            {
                fi.SetValue(target, value);
                return;
            }
            type = type.BaseType;
        }
        Assert.Fail("Field '" + fieldName + "' not found on " + target.GetType().Name);
    }

    static void InvokePrivate(object target, string methodName, params object[] args)
    {
        System.Type[] argTypes = new System.Type[args.Length];
        for (int i = 0; i < args.Length; i++)
            argTypes[i] = args[i]?.GetType() ?? typeof(object);
        MethodInfo mi = target.GetType().GetMethod(methodName, F, null, argTypes, null);
        if (mi == null && args.Length == 1 && args[0] == null)
        {
            mi = target.GetType().GetMethod(
                methodName,
                F,
                null,
                new[] { typeof(TargetData) },
                null);
        }
        Assert.IsNotNull(mi, "Method '" + methodName + "' not found on " + target.GetType().Name);
        mi.Invoke(target, args);
    }
}