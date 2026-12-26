using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// #2873 Target window: the right-side arrow is the gold chevron baked into the right end cap
/// (BackTex3 / BackExpTex3). ExpandBtn is an invisible hit area over that chevron: 8 px chevron strip (#2889),
/// rows 0..16, aligned to the cap (right: 1px), shown for every target, and never covering btnClose.
/// </summary>
public sealed class TargetWindowExpandArrow2873EditModeTests
{
    const int LocalObjectId = 42_001;
    const float WindowWidth = 176f;
    const float ChevronStripWidth = 8f;
    const float CapRightMargin = 1f;
    const float HitHeight = 17f;

    PanelSettings _owner;
    IPanel _panel;

    [SetUp]
    public void SetUp()
    {
        InterludeWindowLayout.ResetForEditModeTests();
        TargetKindResolver.ResolveLocalPlayerObjectId = () => LocalObjectId;
    }

    [TearDown]
    public void TearDown()
    {
        (_panel as System.IDisposable)?.Dispose();
        _panel = null;
        if (_owner != null)
            Object.DestroyImmediate(_owner);
        _owner = null;
    }

    [Test]
    public void ExpandBtn_hit_area_covers_right_cap_chevron_rows_only()
    {
        VisualElement root = Attach(LoadRoot(), 46f);
        VisualElement expand = root.Q<Button>("ExpandBtn");
        VisualElement cap = root.Q("BackTex3");

        Rect e = Rel(expand, root);
        Rect c = Rel(cap, root);
        // #2889: the hit area is the chevron strip only (8px at right: 1px, x 167..175), so it never
        // runs under btnClose (x 151..166). The gold chevron is at cap columns 12..18 (x 168..174).
        Assert.AreEqual(ChevronStripWidth, e.width, 0.5f, "hit area width = chevron strip width");
        Assert.AreEqual(WindowWidth - CapRightMargin, e.xMax, 0.5f, "hit area right edge aligns to the cap (right: 1px)");
        Assert.GreaterOrEqual(e.xMin, c.xMin, "hit area stays inside the right cap");
        Assert.AreEqual(c.xMax, e.xMax, 0.5f, "hit area right edge = cap right edge");
        Assert.LessOrEqual(e.xMin, 168f, "hit area starts at or before the gold chevron (x 168)");
        Assert.GreaterOrEqual(e.xMax, 174f, "hit area reaches the gold chevron end (x 174)");
        Assert.AreEqual(0f, e.yMin, 0.5f, "hit area starts at row 0");
        Assert.AreEqual(HitHeight, e.height, 0.5f, "hit area covers rows 0..16 only");
        Assert.LessOrEqual(e.yMin, 4f, "covers chevron top rows");
        Assert.GreaterOrEqual(e.yMax, 13f, "covers chevron bottom rows");
        Assert.GreaterOrEqual(e.xMin, 12f, "hit area must not reach the left frame rail");
    }

    [Test]
    public void ExpandBtn_is_invisible_in_normal_and_expanded_state()
    {
        VisualElement root = Attach(LoadRoot(), 46f);
        Button expand = root.Q<Button>("ExpandBtn");
        AssertInvisible(expand, "normal");

        root.AddToClassList("expanded");
        expand.AddToClassList("expanded");
        ForceLayout();
        AssertInvisible(expand, "expanded");
    }

    [Test]
    public void Pick_on_chevron_returns_ExpandBtn_compact_and_expanded()
    {
        VisualElement root = Attach(LoadRoot(), 46f);
        Button expand = root.Q<Button>("ExpandBtn");
        expand.style.display = DisplayStyle.Flex;
        ForceLayout();

        AssertPickedUnder(root, expand, new Vector2(170f, 8f), "compact plate chevron");

        root.AddToClassList("expanded");
        root.style.height = 76f;
        ForceLayout();
        Assert.AreEqual(76f, root.worldBound.height, 0.5f);
        AssertPickedUnder(root, expand, new Vector2(170f, 8f), "expanded plate chevron");
    }

    [Test]
    public void Pick_below_chevron_rows_on_right_cap_is_not_ExpandBtn()
    {
        VisualElement root = Attach(LoadRoot(), 46f);
        Button expand = root.Q<Button>("ExpandBtn");
        expand.style.display = DisplayStyle.Flex;
        ForceLayout();

        VisualElement picked = root.panel.Pick(root.LocalToWorld(new Vector2(170f, 30f)));
        Assert.IsFalse(IsSelfOrDescendant(picked, expand), "rows below 16 on the right cap stay draggable, picked " + Name(picked));
    }

    [Test]
    public void BtnClose_still_receives_its_own_clicks()
    {
        VisualElement root = Attach(LoadRoot(), 46f);
        Button expand = root.Q<Button>("ExpandBtn");
        Button close = root.Q<Button>("btnClose");
        expand.style.display = DisplayStyle.Flex;
        ForceLayout();

        Rect closeRect = Rel(close, root);
        Rect expandRect = Rel(expand, root);
        Assert.IsFalse(closeRect.Overlaps(expandRect), "#2889: ExpandBtn must not run under btnClose");

        Vector2 center = closeRect.center;
        VisualElement picked = root.panel.Pick(root.LocalToWorld(center));
        Assert.IsTrue(IsSelfOrDescendant(picked, close), "btnClose center " + center + " must pick btnClose, picked " + Name(picked));

        // The part of the chevron right of btnClose still expands.
        AssertPickedUnder(root, expand, new Vector2(172f, 8f), "chevron right of btnClose");
    }

    [Test]
    public void Click_on_chevron_expands_and_collapses_player_target_without_dragging()
    {
        using Harness h = Harness.Create(this);
        h.Bind(TargetDataFor(TargetKind.Player));
        Assert.AreEqual(DisplayStyle.Flex, h.Expand.style.display.value);

        Vector2 before = new Vector2(h.Root.layout.x, h.Root.layout.y);
        h.ClickChevron();
        Assert.IsTrue(h.Root.ClassListContains("expanded"), "first chevron click expands the player plate");
        Assert.AreEqual(76f, h.Root.worldBound.height, 0.5f);

        h.ClickChevron();
        Assert.IsFalse(h.Root.ClassListContains("expanded"), "second chevron click collapses the player plate");
        Assert.AreEqual(46f, h.Root.worldBound.height, 0.5f);

        Vector2 after = new Vector2(h.Root.layout.x, h.Root.layout.y);
        Assert.AreEqual(before, after, "chevron clicks must not move the window (no drag)");
    }

    [Test]
    public void Mob_without_properties_shows_ExpandBtn_click_keeps_46_then_player_opens_expanded()
    {
        using Harness h = Harness.Create(this);
        h.Bind(TargetDataFor(TargetKind.Mob));
        Assert.AreEqual(DisplayStyle.Flex, h.Expand.style.display.value, "mob without property icons still shows the chevron hit area");
        Assert.AreEqual(0, h.Root.Q("NpcInfo").childCount, "precondition: mob has no property icons");

        h.ClickChevron();
        Assert.IsTrue(h.Expanded, "click toggles the persistent expand state");
        Assert.IsFalse(h.Root.ClassListContains("expanded"), "mob without properties stays compact");
        Assert.AreEqual(46f, h.Root.worldBound.height, 0.5f);

        h.Bind(TargetDataFor(TargetKind.Player));
        Assert.IsTrue(h.Root.ClassListContains("expanded"), "player after expanded mob opens expanded (retail m_bExpand persists)");
        Assert.AreEqual(76f, h.Root.worldBound.height, 0.5f);
    }

    [Test]
    public void ExpandBtn_hidden_when_there_is_no_target()
    {
        using Harness h = Harness.Create(this);
        h.Bind(TargetDataFor(TargetKind.Player));
        h.Bind(null);
        Assert.AreEqual(DisplayStyle.None, h.Expand.style.display.value);
    }

    // ---------- helpers ----------

    static VisualElement LoadRoot()
    {
        VisualTreeAsset uxml = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/TargetWindow");
        Assert.IsNotNull(uxml, "TargetWindow.uxml must load from Resources");
        VisualElement root = uxml.Instantiate().Q("TargetStatusWnd");
        Assert.IsNotNull(root, "TargetStatusWnd root element");
        root.RemoveFromHierarchy();
        return root;
    }

    VisualElement Attach(VisualElement root, float height)
    {
        if (_panel == null)
        {
            System.Type panelType = typeof(IPanel).Assembly.GetType("UnityEngine.UIElements.Panel");
            Assert.IsNotNull(panelType, "UI Toolkit Panel type not found");
            MethodInfo createEditorPanel = panelType.GetMethod("CreateEditorPanel",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.IsNotNull(createEditorPanel, "UI Toolkit Panel.CreateEditorPanel not found");
            _owner = ScriptableObject.CreateInstance<PanelSettings>();
            ThemeStyleSheet theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(
                "Assets/Resources/Unity/UI Toolkit/UnityDefaultRuntimeTheme.tss");
            Assert.IsNotNull(theme, "Unity default runtime theme");
            _owner.themeStyleSheet = theme;
            _panel = (IPanel)createEditorPanel.Invoke(null, new object[] { _owner });
            _panel.visualTree.style.width = 640;
            _panel.visualTree.style.height = 480;
        }

        root.style.left = 100f;
        root.style.top = 20f;
        root.style.translate = new Translate(0f, 0f);
        root.style.height = height;
        StyleSheet sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss");
        Assert.IsNotNull(sheet, "L2StyleSheet.uss");
        if (!_panel.visualTree.styleSheets.Contains(sheet))
            _panel.visualTree.styleSheets.Add(sheet);
        _panel.visualTree.Add(root);
        ForceLayout();
        return root;
    }

    void ForceLayout()
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        MethodInfo applyStyles = _panel.GetType().GetMethod("ApplyStyles", flags);
        MethodInfo validateLayout = _panel.GetType().GetMethod("ValidateLayout", flags);
        Assert.IsNotNull(applyStyles, "UI Toolkit panel ApplyStyles not found");
        Assert.IsNotNull(validateLayout, "UI Toolkit panel ValidateLayout not found");
        applyStyles.Invoke(_panel, null);
        validateLayout.Invoke(_panel, null);
    }


    /// <summary>Editor panels queue sent events until their next update, which never comes in batchmode; dispatch immediately.</summary>
    static void SendImmediate(VisualElement target, EventBase evt)
    {
        MethodInfo send = null;
        foreach (MethodInfo mi in typeof(VisualElement).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic))
        {
            ParameterInfo[] ps = mi.GetParameters();
            if (mi.Name == "SendEvent" && ps.Length == 2 && ps[0].ParameterType == typeof(EventBase))
                send = mi;
        }
        Assert.IsNotNull(send, "VisualElement.SendEvent(EventBase, DispatchMode)");
        System.Type modeType = send.GetParameters()[1].ParameterType;
        send.Invoke(target, new object[] { evt, System.Enum.Parse(modeType, "Immediate") });
    }

    static Rect Rel(VisualElement e, VisualElement origin)
    {
        Rect a = e.worldBound;
        Rect o = origin.worldBound;
        return new Rect(a.x - o.x, a.y - o.y, a.width, a.height);
    }

    static void AssertInvisible(Button expand, string state)
    {
        Background bg = expand.resolvedStyle.backgroundImage;
        Assert.IsTrue(bg.texture == null && bg.sprite == null && bg.renderTexture == null && bg.vectorImage == null,
            "ExpandBtn must paint no art (" + state + ")");
        Assert.AreEqual(0f, expand.resolvedStyle.backgroundColor.a, 0.001f, "ExpandBtn background transparent (" + state + ")");
        Assert.AreEqual(0f, expand.resolvedStyle.borderTopWidth, 0.001f, "no border (" + state + ")");
        Assert.AreEqual(0f, expand.resolvedStyle.borderLeftWidth, 0.001f, "no border (" + state + ")");
    }

    void AssertPickedUnder(VisualElement root, VisualElement expected, Vector2 local, string context)
    {
        VisualElement picked = root.panel.Pick(root.LocalToWorld(local));
        Assert.IsTrue(IsSelfOrDescendant(picked, expected), context + ": pick at " + local + " returned " + Name(picked));
    }

    static bool IsSelfOrDescendant(VisualElement picked, VisualElement expected)
    {
        for (VisualElement v = picked; v != null; v = v.parent)
            if (v == expected)
                return true;
        return false;
    }

    static string Name(VisualElement e) => e == null ? "null" : (string.IsNullOrEmpty(e.name) ? e.GetType().Name : e.name);

    static TargetData TargetDataFor(TargetKind kind)
    {
        if (kind == TargetKind.None)
            return null;
        var identity = new EntityIdentity();
        switch (kind)
        {
            case TargetKind.Player:
                identity.Id = LocalObjectId + 99;
                identity.EntityType = EntityType.Player;
                identity.Name = "OtherPlayer";
                break;
            case TargetKind.Mob:
                identity.Id = 601;
                identity.EntityType = EntityType.Monster;
                identity.NpcId = 20433;
                identity.Name = "FesteringBat";
                break;
        }
        var data = new TargetData(null);
        SetField(data, "_identity", identity);
        return data;
    }

    static void SetField(object target, string fieldName, object value)
    {
        System.Type type = target.GetType();
        while (type != null)
        {
            FieldInfo fi = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            if (fi != null)
            {
                fi.SetValue(target, value);
                return;
            }
            type = type.BaseType;
        }
        Assert.Fail("Field '" + fieldName + "' not found on " + target.GetType().Name);
    }

    static object GetField(object target, string fieldName)
    {
        System.Type type = target.GetType();
        while (type != null)
        {
            FieldInfo fi = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            if (fi != null)
                return fi.GetValue(target);
            type = type.BaseType;
        }
        Assert.Fail("Field '" + fieldName + "' not found on " + target.GetType().Name);
        return null;
    }

    static void InvokePrivate(object target, string methodName, params object[] args)
    {
        MethodInfo mi = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        Assert.IsNotNull(mi, "Method '" + methodName + "' not found on " + target.GetType().Name);
        mi.Invoke(target, args);
    }

    sealed class Harness : System.IDisposable
    {
        readonly TargetWindowExpandArrow2873EditModeTests _owner;
        readonly GameObject _go;
        public readonly TargetWindow Window;
        public readonly VisualElement Root;
        public Button Expand => Root.Q<Button>("ExpandBtn");
        public bool Expanded => (bool)GetField(Window, "_expanded");

        Harness(TargetWindowExpandArrow2873EditModeTests owner, TargetWindow window, VisualElement root, GameObject go)
        {
            _owner = owner;
            Window = window;
            Root = root;
            _go = go;
        }

        public static Harness Create(TargetWindowExpandArrow2873EditModeTests owner)
        {
            VisualElement root = owner.Attach(LoadRoot(), 46f);
            InterludeHudLeftFrameRail.PaintRootGutter(root, "TargetStatusWnd");
            var go = new GameObject("TargetWindowExpandArrow2873");
            TargetWindow tw = go.AddComponent<TargetWindow>();
            SetField(tw, "_windowEle", root);
            Button expand = root.Q<Button>("ExpandBtn");
            SetField(tw, "_expandButton", expand);
            SetField(tw, "_propertiesRow", root.Q<VisualElement>("NpcInfo"));
            SetField(tw, "_effectsRow", root.Q<VisualElement>("EffectsRow"));
            SetField(tw, "_HPBarBG", root.Q<VisualElement>("barHP"));
            SetField(tw, "_HPBar", root.Q<VisualElement>("barHP__fill"));
            SetField(tw, "_clanRows", root.Q<VisualElement>("ClanRows"));

            // Same wiring as TargetWindow.Ui.Core.BuildWindow.
            root.AddManipulator(new DragManipulator(root, root));
            MethodInfo pressed = typeof(TargetWindow).GetMethod("OnExpandPressed", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(pressed, "OnExpandPressed");
            expand.RegisterCallback<MouseDownEvent>(evt => pressed.Invoke(tw, new object[] { evt }), TrickleDown.TrickleDown);

            var h = new Harness(owner, tw, root, go);
            h.Bind(null);
            owner.ForceLayout();
            return h;
        }

        public void Bind(TargetData data)
        {
            InvokePrivate(Window, "BindTarget", new object[] { data });
            _owner.ForceLayout();
        }

        public void ClickChevron()
        {
            _owner.ForceLayout();
            Vector2 world = Root.LocalToWorld(new Vector2(172f, 8f));
            VisualElement picked = Root.panel.Pick(world);
            Assert.IsNotNull(picked, "nothing picked at chevron");
            var sys = new UnityEngine.Event { type = EventType.MouseDown, button = 0, mousePosition = world, clickCount = 1 };
            using (MouseDownEvent mouse = MouseDownEvent.GetPooled(sys))
            {
                SendImmediate(picked, mouse);
            }
            var up = new UnityEngine.Event { type = EventType.MouseUp, button = 0, mousePosition = world, clickCount = 1 };
            using (PointerUpEvent pointerUp = PointerUpEvent.GetPooled(up))
            {
                SendImmediate(picked, pointerUp);
            }
            _owner.ForceLayout();
        }

        public void Dispose()
        {
            Root.RemoveFromHierarchy();
            if (_go != null)
                Object.DestroyImmediate(_go);
        }
    }
}

