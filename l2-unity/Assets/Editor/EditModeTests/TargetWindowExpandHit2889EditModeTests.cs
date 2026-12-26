using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// #2889 Target window stopped expanding on players/NPCs after #2880. #2880 made ExpandBtn a 19 px hit area
/// over the whole right cap (x 156..175) but declared it BEFORE TargetContent, so btnClose (x 151..166,
/// y 6..21), painted above it, covered the left part of the button: the centre of ExpandBtn picked btnClose.
/// ExpandBtn is now the chevron strip only: 8 px at right: 1px (x 167..175), rows 0..16.
/// Clicks are sent as real input does: panel.Pick, then PointerDownEvent, which raises the compatibility
/// MouseDownEvent, with the window DragManipulator attached.
/// </summary>
public sealed class TargetWindowExpandHit2889EditModeTests
{
    const int LocalObjectId = 42_001;
    const int LotteryTicketSellerNpcId = 30990; // Interlude property list 4416

    PanelSettings _owner;
    IPanel _panel;
    NpcgrpTable _prevNpcGrps;
    NpcDecoEffectsTable _prevNpcDeco;
    NpcNameTable _prevNpcNames;
    bool _tablesSaved;

    [SetUp]
    public void SetUp()
    {
        InterludeWindowLayout.ResetForEditModeTests();
        TargetKindResolver.ResolveLocalPlayerObjectId = () => LocalObjectId;
    }

    [TearDown]
    public void TearDown()
    {
        if (_tablesSaved)
        {
            TablePacketServices.RestoreNpcMetaBindings(_prevNpcGrps, _prevNpcDeco, _prevNpcNames);
            _tablesSaved = false;
        }
        (_panel as System.IDisposable)?.Dispose();
        _panel = null;
        if (_owner != null)
            Object.DestroyImmediate(_owner);
        _owner = null;
    }

    [Test]
    public void Pick_at_ExpandBtn_center_returns_ExpandBtn_compact_and_expanded()
    {
        VisualElement root = Attach(LoadRoot(), 46f);
        Button expand = root.Q<Button>("ExpandBtn");
        expand.style.display = DisplayStyle.Flex;
        ForceLayout();

        Assert.AreSame(expand, root.panel.Pick(expand.worldBound.center), "compact: centre of ExpandBtn must hit ExpandBtn");

        root.AddToClassList("expanded");
        root.style.height = 76f;
        ForceLayout();
        Assert.AreSame(expand, root.panel.Pick(expand.worldBound.center), "expanded: centre of ExpandBtn must hit ExpandBtn");
    }

    [Test]
    public void ExpandBtn_does_not_overlap_btnClose_and_btnClose_keeps_its_clicks()
    {
        VisualElement root = Attach(LoadRoot(), 46f);
        Button expand = root.Q<Button>("ExpandBtn");
        Button close = root.Q<Button>("btnClose");
        expand.style.display = DisplayStyle.Flex;
        ForceLayout();

        Rect e = Rel(expand, root);
        Rect c = Rel(close, root);
        Assert.IsFalse(c.Overlaps(e), "ExpandBtn " + e + " must not overlap btnClose " + c);
        Assert.GreaterOrEqual(e.xMin, c.xMax, "ExpandBtn starts right of btnClose");
        Assert.AreSame(close, root.panel.Pick(close.worldBound.center), "btnClose centre picks btnClose");
    }

    [Test]
    public void Real_click_on_chevron_expands_and_collapses_player_target()
    {
        using Harness h = Harness.Create(this);
        h.Bind(Player());
        Assert.AreEqual(DisplayStyle.Flex, h.Expand.style.display.value);
        Vector2 before = new Vector2(h.Root.layout.x, h.Root.layout.y);

        h.ClickExpandCenter();
        Assert.IsTrue(h.Expanded, "player: first chevron click sets expanded");
        Assert.IsTrue(h.Root.ClassListContains("expanded"), "player: plate expands");
        Assert.AreEqual(76f, h.Root.worldBound.height, 0.5f);

        h.ClickExpandCenter();
        Assert.IsFalse(h.Expanded, "player: second chevron click collapses");
        Assert.IsFalse(h.Root.ClassListContains("expanded"));
        Assert.AreEqual(46f, h.Root.worldBound.height, 0.5f);

        Assert.AreEqual(before, new Vector2(h.Root.layout.x, h.Root.layout.y), "chevron clicks must not drag the window");
    }

    [Test]
    public void Real_click_on_chevron_expands_and_collapses_npc_target_with_properties()
    {
        _prevNpcGrps = TablePacketServices.EditorNpcGrpsBinding;
        _prevNpcDeco = TablePacketServices.EditorNpcDecoEffectsBinding;
        _prevNpcNames = TablePacketServices.EditorNpcNamesBinding;
        _tablesSaved = true;
        var npcgrpTable = new NpcgrpTable();
        npcgrpTable.Initialize();
        TablePacketServices.RestoreNpcMetaBindings(npcgrpTable, _prevNpcDeco, _prevNpcNames);

        using Harness h = Harness.Create(this);
        var names = new SkillNameTable();
        names.Initialize();
        var grps = new SkillgrpTable();
        grps.Initialize();
        SetField(h.Window, "_skillNames", names);
        SetField(h.Window, "_skillGrps", grps);
        h.Bind(Npc(LotteryTicketSellerNpcId, "Lottery Ticket Seller"));
        Assert.AreEqual(TargetKind.Npc, h.Kind, "Lottery Ticket Seller resolves to NPC");
        Assert.AreEqual(DisplayStyle.Flex, h.Expand.style.display.value);
        int icons = h.Root.Q("NpcInfo").childCount;

        h.ClickExpandCenter();
        Assert.IsTrue(h.Expanded, "NPC: first chevron click sets expanded");
        if (icons > 0)
        {
            Assert.IsTrue(h.Root.ClassListContains("expanded"), "NPC with property icons: plate expands");
            Assert.AreEqual(76f, h.Root.worldBound.height, 0.5f);
            Assert.AreEqual(DisplayStyle.Flex, h.Root.Q("NpcInfo").resolvedStyle.display, "NPC property row visible");
        }
        else
        {
            Assert.Fail("NPC " + LotteryTicketSellerNpcId + " painted no property icons; cannot verify the expanded plate");
        }

        h.ClickExpandCenter();
        Assert.IsFalse(h.Expanded, "NPC: second chevron click collapses");
        Assert.IsFalse(h.Root.ClassListContains("expanded"));
        Assert.AreEqual(46f, h.Root.worldBound.height, 0.5f);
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
            _owner.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(
                "Assets/Resources/Unity/UI Toolkit/UnityDefaultRuntimeTheme.tss");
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

    static TargetData Player()
    {
        var identity = new EntityIdentity { Id = LocalObjectId + 99, EntityType = EntityType.Player, Name = "OtherPlayer" };
        var data = new TargetData(null);
        SetField(data, "_identity", identity);
        return data;
    }

    static TargetData Npc(int npcId, string name)
    {
        var identity = new EntityIdentity { Id = 500_001, EntityType = EntityType.NPC, NpcId = npcId, Name = name };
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
        readonly TargetWindowExpandHit2889EditModeTests _owner;
        readonly GameObject _go;
        public readonly TargetWindow Window;
        public readonly VisualElement Root;
        public Button Expand => Root.Q<Button>("ExpandBtn");
        public bool Expanded => (bool)GetField(Window, "_expanded");
        public TargetKind Kind => (TargetKind)GetField(Window, "_targetKind");

        Harness(TargetWindowExpandHit2889EditModeTests owner, TargetWindow window, VisualElement root, GameObject go)
        {
            _owner = owner;
            Window = window;
            Root = root;
            _go = go;
        }

        public static Harness Create(TargetWindowExpandHit2889EditModeTests owner)
        {
            VisualElement root = owner.Attach(LoadRoot(), 46f);
            InterludeHudLeftFrameRail.PaintRootGutter(root, "TargetStatusWnd");
            var go = new GameObject("TargetWindowExpandHit2889");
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
            expand.AddManipulator(new ButtonClickSoundManipulator(expand));
            MethodInfo pressed = typeof(TargetWindow).GetMethod("OnExpandPressed", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(pressed, "OnExpandPressed");
            Assert.AreEqual(typeof(MouseDownEvent), pressed.GetParameters()[0].ParameterType, "OnExpandPressed listens to MouseDownEvent");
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

        /// <summary>Real input order: pick, PointerDown, compatibility MouseDown, PointerUp.</summary>
        public void ClickExpandCenter()
        {
            _owner.ForceLayout();
            Vector2 world = Expand.worldBound.center;
            VisualElement picked = Root.panel.Pick(world);
            Assert.AreSame(Expand, picked, "pick at ExpandBtn centre " + world + " returned " + (picked == null ? "null" : picked.name));
            var down = new UnityEngine.Event { type = EventType.MouseDown, button = 0, mousePosition = world, clickCount = 1 };
            // PointerDown alone: UI Toolkit raises the compatibility MouseDownEvent from it (verified in the probe).
            using (PointerDownEvent pointerDown = PointerDownEvent.GetPooled(down))
                SendImmediate(picked, pointerDown);
            var up = new UnityEngine.Event { type = EventType.MouseUp, button = 0, mousePosition = world, clickCount = 1 };
            using (PointerUpEvent pointerUp = PointerUpEvent.GetPooled(up))
                SendImmediate(picked, pointerUp);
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
