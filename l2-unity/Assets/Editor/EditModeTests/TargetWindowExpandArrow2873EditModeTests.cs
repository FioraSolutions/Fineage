using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// #2889 Target window: the expand control is the frame expand button (NCFrameCtrl expand button,
/// Target_InfoButton art) at the top of the left rail: 16x16 at left 1px / top 5px, shown for every
/// target and hidden only without a target. PR #2880 had turned it into an invisible hit area over
/// the right end cap chevron; that chevron is the horizontal resize grip baked into BackTex3 /
/// BackExpTex3 and is left untouched.
/// </summary>
public sealed class TargetWindowExpandArrow2873EditModeTests
{
    const int LocalObjectId = 42_001;
    const float ButtonLeft = 1f;
    const float ButtonTop = 5f;
    const float ButtonSize = 16f;
    const string ArtDir = "Assets/Resources/Data/UI/Target/Interlude/";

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
            UnityEngine.Object.DestroyImmediate(_owner);
        _owner = null;
    }

    [Test]
    public void ExpandBtn_sits_on_top_of_left_rail_compact_and_expanded()
    {
        VisualElement root = Attach(LoadRoot(), 46f);
        Button expand = root.Q<Button>("ExpandBtn");
        Button close = root.Q<Button>("btnClose");
        expand.style.display = DisplayStyle.Flex;
        ForceLayout();

        Rect e = Rel(expand, root);
        Assert.AreEqual(ButtonLeft, e.xMin, 0.5f, "left: 1px");
        Assert.AreEqual(ButtonTop, e.yMin, 0.5f, "top: 5px");
        Assert.AreEqual(ButtonSize, e.width, 0.5f, "16 px wide");
        Assert.AreEqual(ButtonSize, e.height, 0.5f, "16 px tall");
        Assert.LessOrEqual(e.xMax, 17f + 0.5f, "button spans x 1..17");

        Rect c = Rel(close, root);
        Assert.AreEqual(c.center.y, e.center.y, 1f, "vertical center matches btnClose (compact)");
        Assert.IsFalse(c.Overlaps(e), "ExpandBtn must not overlap btnClose");

        root.AddToClassList("expanded");
        root.style.height = 76f;
        ForceLayout();
        Rect e2 = Rel(expand, root);
        Assert.AreEqual(ButtonLeft, e2.xMin, 0.5f, "left stays 1px when expanded");
        Assert.AreEqual(ButtonTop, e2.yMin, 0.5f, "top stays 5px when expanded");
        Assert.AreEqual(Rel(close, root).center.y, e2.center.y, 1f, "vertical center matches btnClose (expanded)");
    }

    [Test]
    public void ExpandBtn_paints_InfoButton_art_and_expanded_hover_keeps_expanded_art()
    {
        VisualElement root = Attach(LoadRoot(), 46f);
        Button expand = root.Q<Button>("ExpandBtn");
        expand.style.display = DisplayStyle.Flex;
        ForceLayout();

        Texture normal = LoadArt("Target_Interlude_InfoButton");
        Texture over = LoadArt("Target_Interlude_InfoButton_Over");
        Texture down = LoadArt("Target_Interlude_InfoButton_Down");

        Assert.AreSame(normal, ResolvedTexture(expand), "collapsed: Target_InfoButton");

        SetPseudo(expand, "Hover", true);
        ForceLayout();
        Assert.AreSame(over, ResolvedTexture(expand), "collapsed + hover: _Over");
        SetPseudo(expand, "Hover", false);

        expand.AddToClassList("expanded");
        ForceLayout();
        Assert.AreSame(down, ResolvedTexture(expand), "expanded: _Down (arrow points up)");

        SetPseudo(expand, "Hover", true);
        ForceLayout();
        Assert.AreSame(down, ResolvedTexture(expand), "expanded + hover must keep _Down, not swap to _Over");

        SetPseudo(expand, "Active", true);
        ForceLayout();
        Assert.AreSame(down, ResolvedTexture(expand), "expanded + hover + active must keep _Down");
    }

    [Test]
    public void Pick_on_left_rail_button_returns_ExpandBtn_and_right_chevron_does_not()
    {
        VisualElement root = Attach(LoadRoot(), 46f);
        Button expand = root.Q<Button>("ExpandBtn");
        Button close = root.Q<Button>("btnClose");
        expand.style.display = DisplayStyle.Flex;
        ForceLayout();

        AssertPickedUnder(root, expand, Rel(expand, root).center, "compact left rail button");

        VisualElement rightChevron = root.panel.Pick(root.LocalToWorld(new Vector2(171f, 8f)));
        Assert.IsFalse(IsSelfOrDescendant(rightChevron, expand), "right cap chevron is the resize grip, not ExpandBtn; picked " + Name(rightChevron));

        VisualElement pickedClose = root.panel.Pick(root.LocalToWorld(Rel(close, root).center));
        Assert.IsTrue(IsSelfOrDescendant(pickedClose, close), "btnClose center picks btnClose, picked " + Name(pickedClose));

        root.AddToClassList("expanded");
        root.style.height = 76f;
        ForceLayout();
        AssertPickedUnder(root, expand, Rel(expand, root).center, "expanded left rail button");
    }

    [TestCase(TargetKind.Player, "OtherPlayer")]
    [TestCase(TargetKind.Npc, "Adventure Guildsman")]
    [TestCase(TargetKind.Mob, "FesteringBat")]
    public void ExpandBtn_visible_for_every_target_and_does_not_overlap_name(TargetKind kind, string name)
    {
        using Harness h = Harness.Create(this);
        h.Bind(TargetDataFor(kind, name));
        Assert.AreEqual(DisplayStyle.Flex, h.Expand.style.display.value, kind + ": ExpandBtn visible");
        AssertNoOverlapWithName(h, kind + " compact");

        h.ClickExpand();
        Assert.IsTrue(h.Expanded, kind + ": click expands");
        AssertNoOverlapWithName(h, kind + " expanded");
    }

    [Test]
    public void ExpandBtn_does_not_overlap_long_target_name()
    {
        using Harness h = Harness.Create(this);
        h.Bind(TargetDataFor(TargetKind.Player, "WWWWWWWWWWWWWWWWWWWWWWWWWWWWWW"));
        AssertNoOverlapWithName(h, "long name");
    }

    [TestCase(TargetKind.Player)]
    [TestCase(TargetKind.Npc)]
    [TestCase(TargetKind.Mob)]
    public void Click_on_left_rail_button_toggles_expand_to_76_and_back_without_dragging(TargetKind kind)
    {
        using Harness h = Harness.Create(this);
        h.Bind(TargetDataFor(kind, null));
        Assert.AreEqual(46f, h.Root.worldBound.height, 0.5f);

        Vector2 before = new Vector2(h.Root.layout.x, h.Root.layout.y);
        h.ClickExpand();
        Assert.IsTrue(h.Expanded, "first click expands");
        Assert.IsTrue(h.Root.ClassListContains("expanded"), "first click grows the plate");
        Assert.IsTrue(h.Expand.ClassListContains("expanded"), "button shows expanded art state");
        Assert.AreEqual(76f, h.Root.worldBound.height, 0.5f, "expanded plate is 76 px for every target (retail expandExpHeight)");

        h.ClickExpand();
        Assert.IsFalse(h.Expanded, "second click collapses");
        Assert.IsFalse(h.Root.ClassListContains("expanded"));
        Assert.IsFalse(h.Expand.ClassListContains("expanded"));
        Assert.AreEqual(46f, h.Root.worldBound.height, 0.5f);

        Vector2 after = new Vector2(h.Root.layout.x, h.Root.layout.y);
        Assert.AreEqual(before, after, "expand clicks must not move the window (no drag)");
    }

    [Test]
    public void Expanded_state_persists_across_targets_and_keeps_76_on_target_without_extra_info()
    {
        using Harness h = Harness.Create(this);
        h.Bind(TargetDataFor(TargetKind.Player, null));
        h.ClickExpand();
        Assert.AreEqual(76f, h.Root.worldBound.height, 0.5f);

        h.Bind(TargetDataFor(TargetKind.Mob, null));
        Assert.AreEqual(0, h.Root.Q("NpcInfo").childCount, "precondition: mob has no property icons");
        Assert.IsTrue(h.Expanded, "retail m_bExpand persists across target changes");
        Assert.AreEqual(DisplayStyle.Flex, h.Expand.style.display.value);
        Assert.AreEqual(76f, h.Root.worldBound.height, 0.5f, "expanded frame stays 76 px on a target without extra info");
    }

    [Test]
    public void ExpandBtn_hidden_when_there_is_no_target()
    {
        using Harness h = Harness.Create(this);
        h.Bind(TargetDataFor(TargetKind.Player, null));
        Assert.AreEqual(DisplayStyle.Flex, h.Expand.style.display.value);
        h.Bind(null);
        Assert.AreEqual(DisplayStyle.None, h.Expand.style.display.value);
    }

    // ---------- helpers ----------

    void AssertNoOverlapWithName(Harness h, string context)
    {
        ForceLayout();
        Rect e = Rel(h.Expand, h.Root);
        Label name = h.Root.Q<Label>("UserName");
        Assert.IsNotNull(name);
        Rect label = Rel(name, h.Root);

        // RankName (xdat x=12, y=27, h=14) is not a separate element in the native layout; its rows
        // 27..41 are below the button (rows 5..21), so only the UserName text can meet the button.
        Label rank = h.Root.Q<Label>("RankName");
        if (rank != null && rank.resolvedStyle.display != DisplayStyle.None)
            Assert.IsFalse(Rel(rank, h.Root).Overlaps(e), context + ": ExpandBtn overlaps RankName");

        if (!label.Overlaps(e))
            return;

        // The label box starts at the rail edge (x=12) but the text is centered; compare glyph bounds.
        Vector2 size = name.MeasureTextSize(name.text ?? string.Empty, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined);
        float textWidth = Mathf.Min(size.x, label.width);
        float textLeft;
        switch (name.resolvedStyle.unityTextAlign)
        {
            case TextAnchor.UpperLeft:
            case TextAnchor.MiddleLeft:
            case TextAnchor.LowerLeft:
                textLeft = label.xMin;
                break;
            case TextAnchor.UpperRight:
            case TextAnchor.MiddleRight:
            case TextAnchor.LowerRight:
                textLeft = label.xMax - textWidth;
                break;
            default:
                textLeft = label.center.x - textWidth * 0.5f;
                break;
        }
        Rect text = new Rect(textLeft, label.yMin, textWidth, label.height);
        Assert.IsFalse(text.Overlaps(e), context + ": ExpandBtn " + e + " overlaps name text '" + name.text + "' " + text + " (label " + label + ")");
    }

    static Texture LoadArt(string stem)
    {
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtDir + stem + ".png");
        Assert.IsNotNull(tex, "missing art " + stem);
        return tex;
    }

    static Texture ResolvedTexture(VisualElement e)
    {
        Background bg = e.resolvedStyle.backgroundImage;
        return bg.texture != null ? bg.texture : (bg.sprite != null ? bg.sprite.texture : null);
    }

    static void SetPseudo(VisualElement element, string state, bool on)
    {
        Type pseudoStatesType = typeof(VisualElement).Assembly.GetType("UnityEngine.UIElements.PseudoStates");
        Assert.IsNotNull(pseudoStatesType, "PseudoStates type missing");
        PropertyInfo prop = typeof(VisualElement).GetProperty("pseudoStates", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.IsNotNull(prop, "VisualElement.pseudoStates property missing");
        int current = Convert.ToInt32(prop.GetValue(element));
        int bit = Convert.ToInt32(Enum.Parse(pseudoStatesType, state));
        int next = on ? (current | bit) : (current & ~bit);
        prop.SetValue(element, Enum.ToObject(pseudoStatesType, next));
    }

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

    static TargetData TargetDataFor(TargetKind kind, string name)
    {
        if (kind == TargetKind.None)
            return null;
        var identity = new EntityIdentity();
        switch (kind)
        {
            case TargetKind.Player:
                identity.Id = LocalObjectId + 99;
                identity.EntityType = EntityType.Player;
                identity.Name = name ?? "OtherPlayer";
                break;
            case TargetKind.Npc:
                identity.Id = 501;
                identity.EntityType = EntityType.NPC;
                identity.NpcId = 30001;
                identity.Name = name ?? "Adventure Guildsman";
                break;
            case TargetKind.Mob:
                identity.Id = 601;
                identity.EntityType = EntityType.Monster;
                identity.NpcId = 20433;
                identity.Name = name ?? "FesteringBat";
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
            var go = new GameObject("TargetWindowExpandArrow2889");
            TargetWindow tw = go.AddComponent<TargetWindow>();
            SetField(tw, "_windowEle", root);
            Button expand = root.Q<Button>("ExpandBtn");
            SetField(tw, "_expandButton", expand);
            SetField(tw, "_nameLabel", root.Q<Label>("UserName"));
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

        public void ClickExpand()
        {
            _owner.ForceLayout();
            Vector2 world = Expand.worldBound.center;
            VisualElement picked = Root.panel.Pick(world);
            Assert.IsNotNull(picked, "nothing picked at ExpandBtn");
            Assert.IsTrue(IsSelfOrDescendant(picked, Expand), "pick at ExpandBtn center returned " + Name(picked));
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
                UnityEngine.Object.DestroyImmediate(_go);
        }
    }
}
