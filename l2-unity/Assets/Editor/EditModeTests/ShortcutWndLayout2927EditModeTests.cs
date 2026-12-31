using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>#2927: ShortcutWnd position/orientation persistence, migration and clamping.</summary>
public sealed class ShortcutWndLayout2927EditModeTests
{
    const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    const float PanelW = 1280f;
    const float PanelH = 720f;
    const float HW = 504f, HH = 46f, VW = 46f, VH = 504f;

    GameObject _go;
    SkillbarWindow _window;

    static void ClearPrefs()
    {
        PlayerPrefs.DeleteKey(SkillbarWindow.PrefLeft);
        PlayerPrefs.DeleteKey(SkillbarWindow.PrefTop);
        PlayerPrefs.DeleteKey(SkillbarWindow.PrefMenuWidthMigrated);
        PlayerPrefs.DeleteKey(SkillbarWindow.PrefLocked);
        PlayerPrefs.DeleteKey(SkillbarWindow.PrefVertical);
        PlayerPrefs.DeleteKey(SkillbarWindow.PrefExpandedCount);
        PlayerPrefs.DeleteKey(SkillbarWindow.PrefAnchorRight);
        PlayerPrefs.DeleteKey(SkillbarWindow.PrefAnchorBottom);
        PlayerPrefs.DeleteKey(SkillbarWindow.PrefLayoutV2);
    }

    [SetUp]
    public void SetUp()
    {
        ClearPrefs();
        _go = new GameObject("ShortcutWnd2927Host");
        _window = _go.AddComponent<SkillbarWindow>();
        SkillbarPacketServices.Bind(skillbar: _window, shortcuts: null, inventory: null);
    }

    [TearDown]
    public void TearDown()
    {
        ClearPrefs();
        SkillbarPacketServices.Bind(skillbar: null, shortcuts: null, inventory: null);
        if (_go != null)
            Object.DestroyImmediate(_go);
    }

    static VisualElement Host(float w = PanelW, float h = PanelH)
    {
        var host = new VisualElement();
        if (w > 0f) host.style.width = w;
        if (h > 0f) host.style.height = h;
        return host;
    }

    static void Legacy(int vertical, float left, float top, int expanded = 0)
    {
        PlayerPrefs.SetInt(SkillbarWindow.PrefVertical, vertical);
        PlayerPrefs.SetFloat(SkillbarWindow.PrefLeft, left);
        PlayerPrefs.SetFloat(SkillbarWindow.PrefTop, top);
        PlayerPrefs.SetInt(SkillbarWindow.PrefMenuWidthMigrated, 1);
        PlayerPrefs.SetInt(SkillbarWindow.PrefExpandedCount, expanded);
    }

    static void V2(int vertical, float right, float bottom, int expanded = 0)
    {
        PlayerPrefs.SetInt(SkillbarWindow.PrefLayoutV2, 1);
        PlayerPrefs.SetInt(SkillbarWindow.PrefVertical, vertical);
        PlayerPrefs.SetFloat(SkillbarWindow.PrefAnchorRight, right);
        PlayerPrefs.SetFloat(SkillbarWindow.PrefAnchorBottom, bottom);
        PlayerPrefs.SetInt(SkillbarWindow.PrefExpandedCount, expanded);
    }

    static VisualElement Ele(SkillbarWindow w) => (VisualElement)typeof(L2Window).GetField("_windowEle", F).GetValue(w);
    static float Left(SkillbarWindow w) => Ele(w).style.left.value.value;
    static float Top(SkillbarWindow w) => Ele(w).style.top.value.value;
    static float SavedRight() => PlayerPrefs.GetFloat(SkillbarWindow.PrefAnchorRight, float.NaN);
    static float SavedBottom() => PlayerPrefs.GetFloat(SkillbarWindow.PrefAnchorBottom, float.NaN);

    SkillbarWindow NewWindow(out GameObject go)
    {
        go = new GameObject("ShortcutWnd2927Host2");
        var w = go.AddComponent<SkillbarWindow>();
        SkillbarPacketServices.Bind(skillbar: w, shortcuts: null, inventory: null);
        return w;
    }

    /// <summary>Attach the window element the way BuildWindow does before its first layout pass.</summary>
    VisualElement AttachBeforeFirstLayout(VisualElement root)
    {
        typeof(SkillbarWindow).GetMethod("LoadAssets", F).Invoke(_window, null);
        var tpl = (VisualTreeAsset)typeof(L2Window).GetField("_windowTemplate", F).GetValue(_window);
        var ele = tpl.Instantiate()[0];
        root.Add(ele);
        typeof(L2Window).GetField("_windowEle", F).SetValue(_window, ele);
        typeof(SkillbarWindow).GetField("_skillbarContainerHorizontal", F).SetValue(_window, ele.Q<VisualElement>("SkillbarContainerHorizontal"));
        typeof(SkillbarWindow).GetField("_skillbarContainerVertical", F).SetValue(_window, ele.Q<VisualElement>("SkillbarContainerVertical"));
        _window.LoadPersistedState();
        _window.SetOrientation(_window.Vertical, false);
        return ele;
    }

    static int CountBars(VisualElement windowEle)
    {
        int n = 0;
        windowEle.Query<VisualElement>("SkillBar1").ForEach(_ => n++);
        return n;
    }

    [Test]
    public void Saved_horizontal_bottom_center_restores_same_rect()
    {
        Legacy(0, 430f, 670f);
        _window.BuildForEditModeTests(Host());
        Assert.IsFalse(_window.Vertical);
        Assert.AreEqual(430f, Left(_window), 0.01f);
        Assert.AreEqual(670f, Top(_window), 0.01f);
        Assert.IsTrue(PlayerPrefs.HasKey(SkillbarWindow.PrefLeft), "legacy keys are not deleted");
    }

    [Test]
    public void Migration_valid_vertical_saved_position_keeps_vertical_rect()
    {
        // Vertical bar docked at the right edge, bottom: left = 1280-46, top = 720-504.
        Legacy(1, 1234f, 216f);
        _window.BuildForEditModeTests(Host());
        Assert.IsTrue(_window.Vertical);
        Assert.AreEqual(1234f, Left(_window), 0.01f);
        Assert.AreEqual(216f, Top(_window), 0.01f);
        Assert.AreEqual(1280f, SavedRight(), 0.01f);
        Assert.AreEqual(720f, SavedBottom(), 0.01f);
    }

    [Test]
    public void Migration_mismatched_vertical_pref_with_horizontal_bottom_position_uses_horizontal_rect()
    {
        Legacy(1, 430f, 670f, expanded: 1);
        _window.BuildForEditModeTests(Host());
        Assert.IsTrue(_window.Vertical, "saved orientation is kept");
        Assert.AreEqual(934f, SavedRight(), 0.01f, "anchor from the horizontal rectangle 430+504");
        Assert.AreEqual(716f, SavedBottom(), 0.01f, "anchor from the horizontal rectangle 670+46");
        Assert.AreEqual(934f - VW, Left(_window), 0.01f);
        Assert.AreEqual(716f - VH, Top(_window), 0.01f);
        Assert.IsTrue(PlayerPrefs.HasKey(SkillbarWindow.PrefLeft) && PlayerPrefs.HasKey(SkillbarWindow.PrefTop), "legacy keys are not deleted");
        Assert.Greater(Left(_window), 0f);
    }

    [Test]
    public void Migration_waits_until_panel_size_is_known()
    {
        Legacy(1, 430f, 670f);
        var host = Host(0f, 0f);
        _window.BuildForEditModeTests(host);
        Assert.AreEqual(0, PlayerPrefs.GetInt(SkillbarWindow.PrefLayoutV2, 0), "no migration without panel size");
        Assert.AreEqual(Visibility.Hidden, Ele(_window).style.visibility.value, "not shown at (0,0) before layout");

        host.style.width = PanelW;
        host.style.height = PanelH;
        _window.ApplyLayout();
        Assert.AreEqual(1, PlayerPrefs.GetInt(SkillbarWindow.PrefLayoutV2, 0));
        Assert.AreEqual(934f, SavedRight(), 0.01f);
        Assert.AreEqual(716f, SavedBottom(), 0.01f);
        Assert.AreEqual(Visibility.Visible, Ele(_window).style.visibility.value);
    }

    [Test]
    public void Rotate_before_first_layout_keeps_saved_anchor()
    {
        Legacy(0, 430f, 670f);
        var root = Host();
        AttachBeforeFirstLayout(root);

        _window.ToggleRotate();
        Assert.IsTrue(_window.Vertical);
        Assert.AreEqual(1, PlayerPrefs.GetInt(SkillbarWindow.PrefVertical));
        Assert.AreEqual(430f, PlayerPrefs.GetFloat(SkillbarWindow.PrefLeft), 0.01f, "rotate must not write legacy left");
        Assert.AreEqual(670f, PlayerPrefs.GetFloat(SkillbarWindow.PrefTop), 0.01f, "rotate must not write legacy top");

        _window.ApplyLayout();
        Assert.AreEqual(934f, SavedRight(), 0.01f);
        Assert.AreEqual(716f, SavedBottom(), 0.01f);
        Assert.AreEqual(934f - VW, Left(_window), 0.01f);
        Assert.AreEqual(716f - VH, Top(_window), 0.01f);
        Assert.AreNotEqual(0f, Left(_window) + Top(_window), "not stuck at (0,0)");
    }

    [Test]
    public void Rotate_twice_at_left_edge_returns_to_same_position()
    {
        // Vertical bar at the left edge: BottomRight = (46, 720).
        V2(1, VW, PanelH);
        _window.BuildForEditModeTests(Host());
        Assert.AreEqual(0f, Left(_window), 0.01f);
        float top0 = Top(_window);

        _window.ToggleRotate();
        Assert.IsFalse(_window.Vertical);
        Assert.AreEqual(0f, Left(_window), 0.01f, "horizontal at left edge is clamped for display");
        Assert.AreEqual(VW, SavedRight(), 0.01f, "rotation never rewrites the anchor");
        Assert.AreEqual(PanelH, SavedBottom(), 0.01f);

        _window.ToggleRotate();
        Assert.IsTrue(_window.Vertical);
        Assert.AreEqual(0f, Left(_window), 0.01f);
        Assert.AreEqual(top0, Top(_window), 0.01f);
        Assert.AreEqual(VW, SavedRight(), 0.01f);

        // Same after a restart between the rotations.
        _window.ToggleRotate();
        var w2 = NewWindow(out var go2);
        try
        {
            w2.BuildForEditModeTests(Host());
            w2.ToggleRotate();
            Assert.IsTrue(w2.Vertical);
            Assert.AreEqual(0f, Left(w2), 0.01f);
            Assert.AreEqual(top0, Top(w2), 0.01f);
            Assert.AreEqual(VW, SavedRight(), 0.01f);
        }
        finally { Object.DestroyImmediate(go2); }
    }

    [Test]
    public void Rotate_roundtrip_bottom_center_returns_to_bottom()
    {
        Legacy(0, 430f, 670f);
        _window.BuildForEditModeTests(Host());
        _window.ToggleRotate();
        Assert.AreEqual(934f - VW, Left(_window), 0.01f);
        Assert.AreEqual(716f - VH, Top(_window), 0.01f);
        _window.ToggleRotate();
        Assert.AreEqual(430f, Left(_window), 0.01f);
        Assert.AreEqual(670f, Top(_window), 0.01f);
    }

    [Test]
    public void Parent_shrink_clamps_display_and_enlarge_restores_position()
    {
        Legacy(0, 430f, 670f);
        var host = Host();
        _window.BuildForEditModeTests(host);
        float right0 = SavedRight(), bottom0 = SavedBottom();

        host.style.width = 600f;
        host.style.height = 400f;
        _window.ApplyLayout();
        Assert.AreEqual(600f - HW, Left(_window), 0.01f, "clamped into the smaller panel");
        Assert.AreEqual(400f - HH, Top(_window), 0.01f);
        Assert.AreEqual(right0, SavedRight(), 0.01f, "clamping never rewrites the anchor");
        Assert.AreEqual(bottom0, SavedBottom(), 0.01f);

        host.style.width = PanelW;
        host.style.height = PanelH;
        _window.ApplyLayout();
        Assert.AreEqual(430f, Left(_window), 0.01f);
        Assert.AreEqual(670f, Top(_window), 0.01f);
    }

    [Test]
    public void Vertical_left_edge_with_one_expanded_bar_keeps_both_columns_inside()
    {
        V2(1, VW, PanelH, expanded: 1);
        _window.BuildForEditModeTests(Host());
        Assert.IsTrue(_window.Vertical);
        Assert.AreEqual(1, _window.ExpandedSkillbarCount);
        float visibleLeft = Left(_window) - VW;
        Assert.GreaterOrEqual(visibleLeft, 0f, "extra column grows left and must stay on screen");
        Assert.LessOrEqual(Left(_window) + VW, PanelW);

        // Expanding re-clamps: start at left edge collapsed, then expand.
        ClearPrefs();
        var w2 = NewWindow(out var go2);
        try
        {
            V2(1, VW, PanelH, expanded: 0);
            w2.BuildForEditModeTests(Host());
            Assert.AreEqual(0f, Left(w2), 0.01f);
            w2.AddSkillbar();
            Assert.AreEqual(1, w2.ExpandedSkillbarCount);
            Assert.GreaterOrEqual(Left(w2) - VW, 0f, "expand re-clamps");
            Assert.AreEqual(VW, SavedRight(), 0.01f, "expand does not rewrite the anchor");
            w2.ResetSkillbar();
            Assert.AreEqual(0f, Left(w2), 0.01f, "collapse returns to the saved anchor");
        }
        finally { Object.DestroyImmediate(go2); }
    }

    [Test]
    public void Horizontal_top_edge_with_expanded_rows_keeps_all_rows_inside()
    {
        V2(0, 934f, HH, expanded: 2);
        _window.BuildForEditModeTests(Host());
        Assert.IsFalse(_window.Vertical);
        Assert.GreaterOrEqual(Top(_window) - 2 * HH, 0f, "extra rows grow upward and must stay on screen");
    }

    [Test]
    public void Drag_end_saves_bottom_right_for_current_orientation()
    {
        V2(1, 1280f, 720f);
        _window.BuildForEditModeTests(Host());
        var ele = Ele(_window);
        ele.style.left = 300f;
        ele.style.top = 100f;
        _window.PersistPosition();
        Assert.AreEqual(300f + VW, SavedRight(), 0.01f);
        Assert.AreEqual(100f + VH, SavedBottom(), 0.01f);
    }

    [Test]
    public void No_saved_layout_uses_default_dock_not_origin()
    {
        _window.BuildForEditModeTests(Host());
        Assert.AreEqual(PanelW - InterludeHudLeftFrameRail.MenuWndWidthPx - HW, Left(_window), 0.01f);
        Assert.AreEqual(PanelH - HH, Top(_window), 0.01f);
        Assert.IsFalse(PlayerPrefs.HasKey(SkillbarWindow.PrefAnchorRight), "default dock is not saved as a user anchor");
    }

    [Test]
    public void Offscreen_saved_anchor_is_clamped_not_deleted()
    {
        V2(0, 5000f, 5000f);
        _window.BuildForEditModeTests(Host());
        Assert.AreEqual(PanelW - HW, Left(_window), 0.01f);
        Assert.AreEqual(PanelH - HH, Top(_window), 0.01f);
        Assert.AreEqual(5000f, SavedRight(), 0.01f);
        Assert.AreEqual(5000f, SavedBottom(), 0.01f);
    }

    [Test]
    public void Layout_applied_synchronously_before_first_frame()
    {
        Legacy(0, 430f, 670f);
        _window.BuildForEditModeTests(Host());
        Assert.AreEqual(430f, Left(_window), 0.01f);
        Assert.AreEqual(670f, Top(_window), 0.01f);
        Assert.AreEqual(Visibility.Visible, Ele(_window).style.visibility.value);
    }

    [Test]
    public void Show_with_known_parent_size_applies_layout_immediately()
    {
        Legacy(0, 430f, 670f);
        var host = Host(0f, 0f);
        _window.BuildForEditModeTests(host);
        Assert.AreEqual(Visibility.Hidden, Ele(_window).style.visibility.value);
        host.style.width = PanelW;
        host.style.height = PanelH;
        _window.ShowWindow();
        Assert.AreEqual(Visibility.Visible, Ele(_window).style.visibility.value);
        Assert.AreEqual(430f, Left(_window), 0.01f);
        Assert.AreEqual(670f, Top(_window), 0.01f);
    }

    [Test]
    public void Repeated_build_on_same_root_does_not_duplicate_bars_or_reset_position()
    {
        Legacy(0, 430f, 670f);
        var host = Host();
        _window.BuildForEditModeTests(host);
        var ele = Ele(_window);
        int bars = CountBars(ele);
        _window.BuildForEditModeTests(host);
        Assert.AreSame(ele, Ele(_window));
        Assert.AreEqual(bars, CountBars(Ele(_window)));
        Assert.AreEqual(1, host.childCount);
        Assert.AreEqual(430f, Left(_window), 0.01f);
        Assert.AreEqual(670f, Top(_window), 0.01f);
    }

    [Test]
    public void Build_on_new_root_after_restart_does_full_build()
    {
        Legacy(0, 430f, 670f);
        var host = Host();
        _window.BuildForEditModeTests(host);
        int bars = CountBars(Ele(_window));
        Assert.Greater(bars, 0);

        // Restart -> Character Select: old UI root goes away, a new root is built.
        host.Clear();
        var newHost = Host();
        _window.BuildForEditModeTests(newHost);
        Assert.AreEqual(1, newHost.childCount, "window attached to the new root");
        Assert.AreSame(newHost, Ele(_window).parent);
        Assert.AreEqual(bars, CountBars(Ele(_window)), "bars rebuilt for the new character");
        Assert.AreEqual(430f, Left(_window), 0.01f);
        Assert.AreEqual(670f, Top(_window), 0.01f);
    }

    [Test]
    public void BuildWindow_coroutine_on_new_root_rebuilds_and_on_same_root_skips()
    {
        Legacy(0, 430f, 670f);
        var host = Host();
        _window.BuildForEditModeTests(host);
        var ele = Ele(_window);
        int bars = CountBars(ele);

        RunBuildWindow(host);
        Assert.AreSame(ele, Ele(_window), "same root: no rebuild");
        Assert.AreEqual(bars, CountBars(Ele(_window)));

        host.Clear();
        var newHost = Host();
        RunBuildWindow(newHost);
        Assert.AreNotSame(ele, Ele(_window), "new root: full rebuild");
        Assert.AreSame(newHost, Ele(_window).parent);
        Assert.AreEqual(430f, Left(_window), 0.01f);
    }

    void RunBuildWindow(VisualElement root)
    {
        var m = typeof(SkillbarWindow).GetMethod("BuildWindow", F);
        var e = (IEnumerator)m.Invoke(_window, new object[] { root });
        int guard = 0;
        while (e.MoveNext() && guard++ < 20) { }
    }

    // ---------- Claude review round 2 ----------

    IPanel _panel;
    PanelSettings _panelSettings;

    IPanel CreatePanel()
    {
        System.Type panelType = typeof(IPanel).Assembly.GetType("UnityEngine.UIElements.Panel");
        Assert.IsNotNull(panelType, "UI Toolkit Panel type not found");
        MethodInfo create = panelType.GetMethod("CreateEditorPanel", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.IsNotNull(create, "Panel.CreateEditorPanel not found");
        _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
        ThemeStyleSheet theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>("Assets/Resources/Unity/UI Toolkit/UnityDefaultRuntimeTheme.tss");
        Assert.IsNotNull(theme, "Unity default runtime theme");
        _panelSettings.themeStyleSheet = theme;
        IPanel panel = (IPanel)create.Invoke(null, new object[] { _panelSettings });
        panel.visualTree.style.width = PanelW;
        panel.visualTree.style.height = PanelH;
        StyleSheet sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss");
        Assert.IsNotNull(sheet, "L2StyleSheet.uss");
        panel.visualTree.styleSheets.Add(sheet);
        return panel;
    }

    void ForceLayout()
    {
        MethodInfo applyStyles = _panel.GetType().GetMethod("ApplyStyles", F);
        MethodInfo validateLayout = _panel.GetType().GetMethod("ValidateLayout", F);
        Assert.IsNotNull(applyStyles, "ApplyStyles");
        Assert.IsNotNull(validateLayout, "ValidateLayout");
        applyStyles.Invoke(_panel, null);
        validateLayout.Invoke(_panel, null);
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
        Assert.IsNotNull(send, "SendEvent(EventBase, DispatchMode)");
        send.Invoke(target, new object[] { evt, System.Enum.Parse(send.GetParameters()[1].ParameterType, "Immediate") });
    }

    static void Pointer(VisualElement handle, EventType type, Vector2 pos)
    {
        var e = new UnityEngine.Event { type = type, button = 0, mousePosition = pos };
        EventBase evt = type == EventType.MouseDown ? (EventBase)PointerDownEvent.GetPooled(e)
            : type == EventType.MouseUp ? PointerUpEvent.GetPooled(e)
            : PointerMoveEvent.GetPooled(e);
        using (evt)
        {
            evt.target = handle;
            SendImmediate(handle, evt);
        }
    }

    [Test]
    public void Drag_on_real_panel_follows_mouse_across_layout_passes_and_saves_new_anchor()
    {
        Legacy(0, 430f, 670f);
        _panel = CreatePanel();
        try
        {
            var host = Host();
            _panel.visualTree.Add(host);
            _window.BuildForEditModeTests(host);
            ForceLayout();
            var ele = Ele(_window);
            Assert.AreEqual(430f, ele.layout.x, 0.5f, "initial laid-out left");
            Assert.AreEqual(670f, ele.layout.y, 0.5f, "initial laid-out top");

            VisualElement handle = null;
            ele.Query<VisualElement>("DragArea").ForEach(d => { if (handle == null && d.worldBound.width > 0f && d.worldBound.height > 0f) handle = d; });
            Assert.IsNotNull(handle, "visible DragArea");
            Vector2 start = handle.worldBound.center;

            Pointer(handle, EventType.MouseDown, start);
            Pointer(handle, EventType.MouseDrag, start + new Vector2(-100f, -50f));
            ForceLayout();
            Assert.AreEqual(330f, ele.layout.x, 0.5f, "bar follows mouse after first layout pass");
            Assert.AreEqual(620f, ele.layout.y, 0.5f, "bar follows mouse after first layout pass");

            Pointer(handle, EventType.MouseDrag, start + new Vector2(-200f, -120f));
            ForceLayout();
            Assert.AreEqual(230f, ele.layout.x, 0.5f, "bar follows mouse after second layout pass");
            Assert.AreEqual(550f, ele.layout.y, 0.5f, "bar follows mouse after second layout pass");

            Pointer(handle, EventType.MouseUp, start + new Vector2(-200f, -120f));
            ForceLayout();
            Assert.AreEqual(230f, ele.layout.x, 0.5f, "bar stays at dragged location after pointer up");
            Assert.AreEqual(550f, ele.layout.y, 0.5f, "bar stays at dragged location after pointer up");
            Assert.AreEqual(230f + HW, SavedRight(), 0.5f, "drag end saves new BottomRight anchor");
            Assert.AreEqual(550f + HH, SavedBottom(), 0.5f, "drag end saves new BottomRight anchor");
        }
        finally
        {
            _panel.visualTree.Clear();
            (_panel as System.IDisposable)?.Dispose();
            Object.DestroyImmediate(_panelSettings);
            _panel = null;
        }
    }

    [Test]
    public void Show_before_saved_state_loaded_does_not_migrate_with_default_orientation()
    {
        Legacy(1, 100f, 100f);
        var root = Host();
        typeof(SkillbarWindow).GetMethod("LoadAssets", F).Invoke(_window, null);
        var tpl = (VisualTreeAsset)typeof(L2Window).GetField("_windowTemplate", F).GetValue(_window);
        var ele = tpl.Instantiate()[0];
        root.Add(ele);
        typeof(L2Window).GetField("_windowEle", F).SetValue(_window, ele);

        _window.ShowWindow();
        Assert.AreEqual(0, PlayerPrefs.GetInt(SkillbarWindow.PrefLayoutV2, 0), "no migration before LoadPersistedState");
        Assert.IsFalse(PlayerPrefs.HasKey(SkillbarWindow.PrefAnchorRight), "no anchor written before LoadPersistedState");
        Assert.AreEqual(Visibility.Hidden, ele.style.visibility.value, "window stays hidden until state is loaded");

        _window.LoadPersistedState();
        _window.SetOrientation(_window.Vertical, false);
        _window.ApplyLayout();
        Assert.IsTrue(_window.Vertical);
        Assert.AreEqual(146f, SavedRight(), 0.01f, "vertical rect 100+46");
        Assert.AreEqual(604f, SavedBottom(), 0.01f, "vertical rect 100+504");
        Assert.AreEqual(100f, Left(_window), 0.01f);
        Assert.AreEqual(100f, Top(_window), 0.01f);
        Assert.AreEqual(Visibility.Visible, ele.style.visibility.value);
    }

    [Test]
    public void Drag_end_reclamps_expanded_vertical_column_immediately()
    {
        V2(1, 1280f, 720f, expanded: 1);
        _window.BuildForEditModeTests(Host());
        var ele = Ele(_window);
        ele.style.left = 10f;
        ele.style.top = 100f;
        _window.PersistPosition();
        Assert.AreEqual(10f + VW, SavedRight(), 0.01f, "drag end saves the dragged anchor");
        Assert.GreaterOrEqual(Left(_window) - VW, 0f, "expanded column re-clamped right after drag end");
    }

    [Test]
    public void ApplyLayout_zeros_translate_when_conflicting_uss_class_present()
    {
        const float expectedLeft = 430f;
        const float expectedTop = 670f;
        Legacy(0, expectedLeft, expectedTop);
        _panel = CreatePanel();
        try
        {
            var host = Host();
            _panel.visualTree.Add(host);
            _window.BuildForEditModeTests(host);
            ForceLayout();
            var ele = Ele(_window);
            Assert.AreEqual(expectedLeft, Left(_window), 0.01f);
            Assert.AreEqual(expectedTop, Top(_window), 0.01f);

            // USS translate (e.g. TargetWnd) is applied after layout; worldBound catches a -50% shift.
            ele.AddToClassList("il-native-target-window");
            _window.ApplyLayout();
            ForceLayout();

            Assert.AreNotEqual(StyleKeyword.Null, ele.style.translate.keyword, "pixel placement must set explicit zero translate");
            Assert.AreEqual(0f, ele.style.translate.value.x.value, 0.01f);
            Assert.AreEqual(0f, ele.style.translate.value.y.value, 0.01f);
            Assert.AreEqual(expectedLeft, ele.worldBound.x, 0.5f, "visible left must match saved left/top without USS translate bleed");
            Assert.AreEqual(expectedTop, ele.worldBound.y, 0.5f, "visible top must match saved left/top without USS translate bleed");
            Assert.AreEqual(StyleKeyword.Auto, ele.style.right.keyword, "pixel placement must clear USS right anchor");
            Assert.AreEqual(StyleKeyword.Auto, ele.style.bottom.keyword, "pixel placement must clear USS bottom anchor");
        }
        finally
        {
            _panel.visualTree.Clear();
            (_panel as System.IDisposable)?.Dispose();
            Object.DestroyImmediate(_panelSettings);
            _panel = null;
        }
    }
}
