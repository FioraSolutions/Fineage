using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

/// <summary>
/// #2936 Expanded TargetStatusWnd: NpcInfo property/race/trait icons must show Interlude tooltips on hover.
/// </summary>
public sealed class TargetWindowPropertyTooltips2936EditModeTests
{
    const int SilhouetteNpcId = 14527;
    const int FesteringBatNpcId = 20433;
    const string StyleSheetAssetPath = "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";

    PanelSettings _panelSettings;
    IPanel _panel;
    L2ToolTip _prevToolTip;
    bool _hadToolTip;

    [SetUp]
    public void SetUp()
    {
        InterludeWindowLayout.ResetForEditModeTests();

        var skillNames = new SkillNameTable();
        skillNames.Initialize();
        var skillGrps = new SkillgrpTable();
        skillGrps.Initialize();
        var npcGrps = new NpcgrpTable();
        npcGrps.Initialize();
        TablePacketServices.Bind(skillNames: skillNames, skillGrps: skillGrps, npcGrps: npcGrps);

        _hadToolTip = HudCorePacketServices.ToolTip != null;
        _prevToolTip = HudCorePacketServices.ToolTip;
    }

    [TearDown]
    public void TearDown()
    {
        if (_hadToolTip)
            HudCorePacketServices.Bind(toolTip: _prevToolTip);
        else
            HudCorePacketServices.Bind(toolTip: null);

        TablePacketServices.Bind(skillNames: null, skillGrps: null, npcGrps: null);

        (_panel as System.IDisposable)?.Dispose();
        _panel = null;
        if (_panelSettings != null)
            Object.DestroyImmediate(_panelSettings);
        _panelSettings = null;
    }

    static VisualElement LoadTargetWnd()
    {
        VisualTreeAsset template = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/TargetWindow");
        Assert.IsNotNull(template);
        VisualElement root = template.Instantiate().Q("TargetStatusWnd");
        Assert.IsNotNull(root);
        root.RemoveFromHierarchy();
        return root;
    }

    [Test]
    public void Native_NpcInfo_row_picks_pointer_and_property_helpers_keep_row_on_top()
    {
        VisualElement root = LoadTargetWnd();
        InterludeHudLeftFrameRail.PaintRootGutter(root, "TargetStatusWnd");
        VisualElement npcInfo = root.Q("NpcInfo");
        Assert.AreEqual(PickingMode.Position, npcInfo.pickingMode, "NpcInfo must pick for property icon hover");

        string propHelpers = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/UI/Game/TargetWindow.Properties.Helpers.cs"));
        StringAssert.Contains("EnsurePropertyRowReceivesPointerHover", propHelpers);
        StringAssert.Contains("ResetPropertyRowPointerState", propHelpers);
        StringAssert.Contains("DismissNpcInfoTooltips", propHelpers);
        StringAssert.Contains("BringToFront", propHelpers);
        StringAssert.Contains("pickingMode = PickingMode.Position", propHelpers);

        string uxml = File.ReadAllText(Path.Combine(Application.dataPath, "Resources/Data/UI/_Elements/Game/TargetWindow.uxml"));
        StringAssert.Contains("name=\"NpcInfo\" picking-mode=\"Position\"", uxml);
    }

    [Test]
    public void Expanded_silhouette_property_icon_has_interlude_tooltip_text()
    {
        SkillNameData race = TablePacketServices.SkillNames.GetName(4416, 9);
        Assert.IsNotNull(race);
        Assert.AreEqual("Demons", race.Name);
        StringAssert.Contains("curse of darkness", race.Desc);

        string tip = TargetWindow.BuildPropertyTooltip(race, 4416, 9, SilhouetteNpcId);
        Assert.IsFalse(string.IsNullOrWhiteSpace(tip));
        StringAssert.StartsWith("Demons\n", tip);
    }

    [Test]
    public void Festering_bat_icons_expose_tooltip_manipulators_with_non_empty_text()
    {
        using HoverHarness h = HoverHarness.Create(this, expanded: true);
        h.BindMob(FesteringBatNpcId, "FesteringBat");

        Assert.Greater(h.NpcInfo.childCount, 0, "Festering Bat must paint property icons when expanded");
        for (int i = 0; i < h.NpcInfo.childCount; i++)
        {
            VisualElement icon = h.NpcInfo[i];
            Assert.AreEqual(PickingMode.Position, icon.pickingMode, "property icon " + i + " must pick");
            TooltipManipulator tip = FindTooltipManipulator(icon);
            Assert.IsNotNull(tip, "property icon " + i + " must register TooltipManipulator");
            Assert.IsFalse(string.IsNullOrWhiteSpace(ReflectTooltipText(tip)), "property icon " + i + " tooltip text must be non-empty");
        }
    }

    [UnityTest]
    public IEnumerator Hover_over_expanded_property_icon_shows_L2ToolTip_with_interlude_title()
    {
        using HoverHarness h = HoverHarness.Create(this, expanded: true);
        h.BindSummon(SilhouetteNpcId, "Silhouette");
        Assert.Greater(h.NpcInfo.childCount, 0, "Silhouette summon must paint NpcInfo icons");

        VisualElement icon = h.NpcInfo[0];
        string expected = TargetWindow.BuildPropertyTooltip(
            TablePacketServices.SkillNames.GetName(4416, 9), 4416, 9, SilhouetteNpcId);
        Assert.IsFalse(string.IsNullOrWhiteSpace(expected));

        L2ToolTip tip = HudCorePacketServices.ToolTip;
        VisualElement tipEle = typeof(L2Window).GetField("_windowEle", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.GetValue(tip) as VisualElement;
        Assert.IsNotNull(tipEle, "L2ToolTip root");
        Label title = tipEle.Q<Label>("Title");
        Assert.IsNotNull(title, "L2ToolTip Title");
        tip.ForceHide();

        h.PickAtIconMustHitPropertyIcon(icon);

        using (PointerEnterEvent enter = PointerEnterEvent.GetPooled())
        {
            enter.target = icon;
            SendImmediate(icon, enter);
        }
        using (MouseOverEvent over = MouseOverEvent.GetPooled())
        {
            over.target = icon;
            SendImmediate(icon, over);
        }

        for (int i = 0; i < 8; i++)
            yield return null;

        Assert.IsTrue(tip.IsWindowVisible, "hover on expanded NpcInfo icon must show L2ToolTip");
        Assert.AreEqual(expected, title.text);
    }

    [Test]
    public void Target_properties_row_uss_layout_unchanged()
    {
        string uss = File.ReadAllText(StyleSheetAssetPath);
        string block = Rule(uss, ".target-window .target-properties-row");
        StringAssert.Contains("width: 158px", block);
        StringAssert.Contains("height: 33px", block);
        StringAssert.Contains("flex-wrap: wrap", block);
        StringAssert.Contains("margin-right: 3px", Rule(uss, ".target-window .target-property-icon"));
    }

    [UnityTest]
    public IEnumerator Property_tooltip_hides_when_target_is_cleared()
    {
        using HoverHarness h = HoverHarness.Create(this, expanded: true);
        L2ToolTip tip = HudCorePacketServices.ToolTip;
        h.BindSummon(SilhouetteNpcId, "Silhouette");
        yield return h.HoverFirstPropertyIconCoroutine();
        Assert.IsTrue(tip.IsWindowVisible, "precondition: tooltip visible while hovering property icon");

        h.BindTarget(null);
        yield return null;

        Assert.IsFalse(tip.IsWindowVisible, "clearing target must dismiss the property tooltip");
        Assert.AreEqual(PickingMode.Ignore, h.NpcInfo.pickingMode, "empty NpcInfo must not pick pointer events");
    }

    [UnityTest]
    public IEnumerator Property_tooltip_hides_when_swapping_to_target_without_property_icons()
    {
        using HoverHarness h = HoverHarness.Create(this, expanded: true);
        L2ToolTip tip = HudCorePacketServices.ToolTip;
        h.BindMob(FesteringBatNpcId, "FesteringBat");
        yield return h.HoverFirstPropertyIconCoroutine();
        Assert.IsTrue(tip.IsWindowVisible);

        h.BindMob(99_999, "UnknownNpc");
        yield return null;

        Assert.IsFalse(tip.IsWindowVisible, "swap to mob without NpcInfo icons must hide tooltip");
        Assert.AreEqual(0, h.NpcInfo.childCount);
        Assert.AreEqual(PickingMode.Ignore, h.NpcInfo.pickingMode);
    }

    [UnityTest]
    public IEnumerator Property_tooltip_hides_when_TargetStatusWnd_hides()
    {
        using HoverHarness h = HoverHarness.Create(this, expanded: true);
        L2ToolTip tip = HudCorePacketServices.ToolTip;
        h.BindSummon(SilhouetteNpcId, "Silhouette");
        yield return h.HoverFirstPropertyIconCoroutine();
        Assert.IsTrue(tip.IsWindowVisible);

        h.Window.HideWindow();
        yield return null;

        Assert.IsFalse(tip.IsWindowVisible, "hiding TargetStatusWnd must dismiss property tooltip");
    }

    static string Rule(string uss, string selector)
    {
        int start = uss.IndexOf(selector + " {", System.StringComparison.Ordinal);
        Assert.GreaterOrEqual(start, 0, "missing USS rule " + selector);
        int end = uss.IndexOf('}', start);
        return uss.Substring(start, end - start);
    }

    static string ReflectTooltipText(TooltipManipulator manipulator)
    {
        FieldInfo fi = typeof(TooltipManipulator).GetField("_text", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(fi, "_text on TooltipManipulator");
        return fi.GetValue(manipulator) as string ?? string.Empty;
    }

    static TooltipManipulator FindTooltipManipulator(VisualElement element)
    {
        FieldInfo field = typeof(VisualElement).GetField("m_Manipulators", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, "VisualElement.m_Manipulators");
        var list = field.GetValue(element) as System.Collections.IList;
        if (list == null)
            return null;
        foreach (object entry in list)
        {
            if (entry is TooltipManipulator tip)
                return tip;
        }
        return null;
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

    sealed class HoverHarness : System.IDisposable
    {
        readonly TargetWindowPropertyTooltips2936EditModeTests _owner;
        readonly GameObject _go;
        readonly GameObject _tipGo;
        public readonly VisualElement Root;
        public readonly TargetWindow Window;
        public VisualElement NpcInfo => Root.Q("NpcInfo");

        HoverHarness(TargetWindowPropertyTooltips2936EditModeTests owner, GameObject go, GameObject tipGo, VisualElement root, TargetWindow window)
        {
            _owner = owner;
            _go = go;
            _tipGo = tipGo;
            Root = root;
            Window = window;
        }

        public static HoverHarness Create(TargetWindowPropertyTooltips2936EditModeTests owner, bool expanded)
        {
            VisualElement root = LoadTargetWnd();
            owner.AttachToPanel(root, expanded ? 76f : 46f);
            InterludeHudLeftFrameRail.PaintRootGutter(root, "TargetStatusWnd");

            var go = new GameObject("TargetWindow2936");
            TargetWindow window = go.AddComponent<TargetWindow>();
            ReflectSet(window, "_windowEle", root);
            ReflectSet(window, "_nameLabel", root.Q<Label>("UserName"));
            ReflectSet(window, "_expandButton", root.Q<Button>("ExpandBtn"));
            ReflectSet(window, "_propertiesRow", root.Q("NpcInfo"));
            ReflectSet(window, "_effectsRow", root.Q("EffectsRow"));
            ReflectSet(window, "_clanRows", root.Q("ClanRows"));
            ReflectSet(window, "_HPBarBG", root.Q("barHP"));
            ReflectSet(window, "_HPBar", root.Q("barHP__fill"));

            root.AddManipulator(new DragManipulator(root, root));
            MethodInfo expandPressed = typeof(TargetWindow).GetMethod("OnExpandPressed", BindingFlags.Instance | BindingFlags.NonPublic);
            root.Q<Button>("ExpandBtn")?.RegisterCallback<MouseDownEvent>(evt =>
                expandPressed.Invoke(window, new object[] { evt }), TrickleDown.TrickleDown);

            var tipGo = new GameObject("L2ToolTip-2936");
            L2ToolTip tip = tipGo.AddComponent<L2ToolTip>();
            MethodInfo loadAssets = typeof(L2ToolTip).GetMethod("LoadAssets", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo buildWindow = typeof(L2ToolTip).GetMethod("BuildWindow", BindingFlags.Instance | BindingFlags.NonPublic);
            loadAssets.Invoke(tip, null);
            IEnumerator build = (IEnumerator)buildWindow.Invoke(tip, new object[] { owner._panel.visualTree });
            while (build != null && build.MoveNext()) { }
            HudCorePacketServices.Bind(toolTip: tip);

            if (expanded)
            {
                ReflectSet(window, "_expanded", true);
                root.AddToClassList("expanded");
                root.Q<Button>("ExpandBtn")?.AddToClassList("expanded");
            }

            var h = new HoverHarness(owner, go, tipGo, root, window);
            return h;
        }

        public void BindMob(int npcId, string name)
        {
            BindTarget(MobLikeTarget(npcId, name, EntityType.Monster));
        }

        public void BindSummon(int npcId, string name)
        {
            BindTarget(MobLikeTarget(npcId, name, EntityType.NPC, owned: true, summon: true));
        }

        static TargetData MobLikeTarget(int npcId, string name, EntityType entityType, bool owned = false, bool summon = false)
        {
            var identity = new EntityIdentity
            {
                Id = 91_001 + npcId,
                NpcId = npcId,
                EntityType = entityType,
                Owned = owned,
                Name = name,
                SummonState = summon ? (byte)1 : (byte)0,
            };
            var data = new TargetData(null);
            ReflectSet(data, "_identity", identity);
            return data;
        }

        public void BindTarget(TargetData data)
        {
            MethodInfo mi = typeof(TargetWindow).GetMethod("BindTarget", BindingFlags.Instance | BindingFlags.NonPublic);
            mi.Invoke(Window, new object[] { data });
            _owner.ForceLayout();
        }

        public IEnumerator HoverFirstPropertyIconCoroutine()
        {
            Assert.Greater(NpcInfo.childCount, 0, "target must expose at least one property icon");
            VisualElement icon = NpcInfo[0];
            L2ToolTip tip = HudCorePacketServices.ToolTip;
            tip.ForceHide();
            PickAtIconMustHitPropertyIcon(icon);

            using (PointerEnterEvent enter = PointerEnterEvent.GetPooled())
            {
                enter.target = icon;
                SendImmediate(icon, enter);
            }
            using (MouseOverEvent over = MouseOverEvent.GetPooled())
            {
                over.target = icon;
                SendImmediate(icon, over);
            }

            for (int i = 0; i < 8; i++)
                yield return null;
        }

        public void PickAtIconMustHitPropertyIcon(VisualElement icon)
        {
            _owner.ForceLayout();
            Rect bounds = icon.worldBound;
            Assert.Greater(bounds.width, 0.5f, "icon must have width for pick");
            Assert.Greater(bounds.height, 0.5f, "icon must have height for pick");
            Vector2 world = bounds.center;
            VisualElement picked = Root.panel.Pick(world);
            Assert.IsNotNull(picked, "nothing picked at icon center");
            Assert.IsTrue(IsSelfOrDescendant(picked, icon),
                "pick at property icon must hit the icon, got " + picked?.name);
        }

        static bool IsSelfOrDescendant(VisualElement picked, VisualElement expected)
        {
            for (VisualElement p = picked; p != null; p = p.parent)
            {
                if (p == expected)
                    return true;
            }
            return false;
        }

        public void Dispose()
        {
            Root.RemoveFromHierarchy();
            if (_tipGo != null)
                Object.DestroyImmediate(_tipGo);
            if (_go != null)
                Object.DestroyImmediate(_go);
        }

        static void ReflectSet(object target, string fieldName, object value)
        {
            System.Type t = target.GetType();
            while (t != null)
            {
                FieldInfo fi = t.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
                if (fi != null)
                {
                    fi.SetValue(target, value);
                    return;
                }
                t = t.BaseType;
            }
            Assert.Fail("Field '" + fieldName + "' not found on " + target.GetType().Name);
        }
    }

    void AttachToPanel(VisualElement root, float height)
    {
        if (_panel == null)
        {
            System.Type panelType = typeof(IPanel).Assembly.GetType("UnityEngine.UIElements.Panel");
            MethodInfo createEditorPanel = panelType.GetMethod("CreateEditorPanel",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            _panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            ThemeStyleSheet theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(
                "Assets/Resources/Unity/UI Toolkit/UnityDefaultRuntimeTheme.tss");
            Assert.IsNotNull(theme);
            _panelSettings.themeStyleSheet = theme;
            _panel = (IPanel)createEditorPanel.Invoke(null, new object[] { _panelSettings });
            _panel.visualTree.style.width = 640;
            _panel.visualTree.style.height = 480;

            StyleSheet sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(StyleSheetAssetPath);
            Assert.IsNotNull(sheet);
            if (!_panel.visualTree.styleSheets.Contains(sheet))
                _panel.visualTree.styleSheets.Add(sheet);
        }

        root.style.left = 120f;
        root.style.top = 60f;
        root.style.translate = new Translate(0f, 0f);
        root.style.height = height;
        _panel.visualTree.Add(root);
        ForceLayout();
    }

    void ForceLayout()
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        MethodInfo applyStyles = _panel.GetType().GetMethod("ApplyStyles", flags);
        MethodInfo validateLayout = _panel.GetType().GetMethod("ValidateLayout", flags);
        applyStyles.Invoke(_panel, null);
        validateLayout.Invoke(_panel, null);
    }
}