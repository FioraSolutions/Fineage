using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

/// <summary>
/// #3015: AbnormalStatusWnd buff tooltips — single ToolTipSimple path, abnormal template, viewport clamp, live time.
/// </summary>
public sealed class AbnormalStatusTooltip3015EditModeTests
{
    const int BuffSlotPosition = 3;
    const int BuffSlotType = (int)SlotType.BuffPanel;

    const string StyleSheetAssetPath = "Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss";

    sealed class StubSkillNames : ISkillNameTable
    {
        readonly SkillNameData _row;

        public StubSkillNames(string name, string desc) =>
            _row = new SkillNameData { Name = name, Desc = desc };

        public SkillNameData GetName(int id, int level) => _row;
    }

    IPanel _layoutPanel;
    PanelSettings _layoutPanelSettings;

    sealed class StubBuffTray : BufferPanel
    {
        SkillInstance _skill;
        float _remaining;
        int _position = BuffSlotPosition;

        public void SetTrayCell(SkillInstance skill, float remainingSeconds, int position = BuffSlotPosition)
        {
            _skill = skill;
            _remaining = remainingSeconds;
            _position = position;
        }

        public override SkillInstance GetCellByPosition(int position) =>
            position == _position && _skill != null && _skill.SkillID > 0 ? _skill : null;

        public override float GetLeftTimeByPosition(int position) =>
            position == _position ? _remaining : 0f;

        public void SetRemaining(float seconds) => _remaining = seconds;
    }

    GameObject _uiHost;
    GameObject _tooltipGo;
    GameObject _l2TipGo;
    ToolTipSimple _tooltip;
    StubBuffTray _tray;
    VisualElement _slot;
    SysStringTable _savedSysStrings;

    [SetUp]
    public void SetUp()
    {
        _savedSysStrings = EditModeMainThreadDispatcherHarness.CaptureSysStringsBinding();
        EditModeMainThreadDispatcherHarness.BindInitializedSysStrings();

        var names = new SkillNameTable();
        names.Initialize();
        var grps = new SkillgrpTable();
        grps.Initialize();
        TablePacketServices.Bind(skillNames: names, skillGrps: grps);

        _uiHost = new GameObject("ui-3015");
        var panel = ScriptableObject.CreateInstance<PanelSettings>();
        var doc = _uiHost.AddComponent<UIDocument>();
        doc.panelSettings = panel;
        var root = doc.rootVisualElement;
        root.style.width = 1280;
        root.style.height = 720;

        _l2TipGo = new GameObject("L2ToolTip-3015");
        var l2 = _l2TipGo.AddComponent<L2ToolTip>();
        HudCorePacketServices.Bind(toolTip: l2);
        l2.AddWindow(root);

        _tooltipGo = new GameObject("ToolTipSimple-3015");
        _tooltip = _tooltipGo.AddComponent<ToolTipSimple>();
        ToolTipSimplePacketServices.Bind(_tooltip);
        _tooltip.AddWindow(root);

        _tray = _tooltipGo.AddComponent<StubBuffTray>();
        AuxiliaryGameUIPacketServices.Bind(buffer: _tray);

        _slot = new VisualElement
        {
            name = BuffSlotPosition + "_" + BuffSlotType,
            style =
            {
                width = 32,
                height = 32,
                position = Position.Absolute,
                left = 100,
                top = 100
            }
        };
        root.Add(_slot);
        _tooltip.RegisterCallback(SlotType.BuffPanel, _slot, BuffSlotPosition);
    }

    [TearDown]
    public void TearDown()
    {
        if (_layoutPanelSettings != null)
            UnityEngine.Object.DestroyImmediate(_layoutPanelSettings);
        _layoutPanel = null;
        _layoutPanelSettings = null;

        AuxiliaryGameUIPacketServices.Bind(buffer: null);
        ToolTipSimplePacketServices.Bind(window: null);
        HudCorePacketServices.Bind(toolTip: null);
        EditModeMainThreadDispatcherHarness.RestoreSysStringsBinding(_savedSysStrings);
        TablePacketServices.Bind(skillNames: null, skillGrps: null);
        if (_uiHost != null)
            UnityEngine.Object.DestroyImmediate(_uiHost);
        if (_l2TipGo != null)
            UnityEngine.Object.DestroyImmediate(_l2TipGo);
        if (_tooltipGo != null)
            UnityEngine.Object.DestroyImmediate(_tooltipGo);
    }

    static string ReadAssetsFile(string relativeFromAssets)
    {
        string path = Path.Combine(Application.dataPath, relativeFromAssets);
        Assert.IsTrue(File.Exists(path), "missing " + path);
        return File.ReadAllText(path);
    }

    static IEnumerator WaitForTooltipBuilt(ToolTipSimple tooltip, int maxFrames = 120)
    {
        for (int i = 0; i < maxFrames && (tooltip == null || !tooltip.IsWindowBuilt); i++)
            yield return null;
        Assert.IsTrue(tooltip != null && tooltip.IsWindowBuilt, "ToolTipSimple window did not finish building");
    }

    [Test]
    public void BuffPanel_hover_switches_to_abnormal_template_not_ToolTipSkill()
    {
        string switchCore = ReadAssetsFile("Scripts/UI/Game/ToolTip/ToolTipSimple.Switch.Core.cs");
        StringAssert.Contains("SwitchToAbnormalStatus()", switchCore);
        StringAssert.DoesNotContain("GetSkillContainer(instance)", switchCore);

        var abnormal = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/ToolTips/ToolTipAbnormalStatus");
        var skill = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/ToolTips/ToolTipSkill");
        Assert.NotNull(abnormal);
        Assert.NotNull(skill);
        string uxml = ReadAssetsFile("Resources/Data/UI/_Elements/Game/ToolTips/ToolTipAbnormalStatus.uxml");
        StringAssert.Contains(AbnormalStatusTooltipBinder.AbnormalTooltipClass, uxml);
    }

    [UnityTest]
    public IEnumerator Hover_shows_exactly_one_tooltip_and_not_L2ToolTip()
    {
        yield return WaitForTooltipBuilt(_tooltip);

        _tray.SetTrayCell(new SkillInstance(1068, 1, false, false), 59f);
        using (var enter = MouseOverEvent.GetPooled())
        {
            enter.target = _slot;
            _slot.SendEvent(enter);
        }

        for (int i = 0; i < 30; i++)
            yield return null;

        var l2 = HudCorePacketServices.ToolTip;
        Assert.IsFalse(l2 != null && l2.IsWindowVisible && l2.ContainsScreenPoint(new Vector2(110, 110)),
            "L2ToolTip must stay hidden on buff hover");

        var root = _uiHost.GetComponent<UIDocument>().rootVisualElement;
        int abnormalVisible = 0;
        root.Query(className: AbnormalStatusTooltipBinder.AbnormalTooltipClass).ForEach(e =>
        {
            if (e.resolvedStyle.display != DisplayStyle.None)
                abnormalVisible++;
        });
        Assert.AreEqual(1, abnormalVisible, "exactly one abnormal tooltip root must be visible");
    }

    [Test]
    public void ViewportLayout_prefers_above_and_never_overlaps_anchor()
    {
        var viewport = new Rect(0f, 0f, 640f, 480f);
        var icon = new Rect(80f, 400f, 32f, 32f);
        var size = new Vector2(200f, 80f);
        Vector2 pos = TooltipViewportLayout.ComputePosition(icon, size, viewport);
        var tipRect = new Rect(pos.x, pos.y, size.x, size.y);
        Assert.IsFalse(TooltipViewportLayout.RectsOverlap(tipRect, icon), "tooltip must not cover the icon (bottom edge)");
        Assert.LessOrEqual(tipRect.yMax, viewport.yMax + 0.01f);

        var topLeft = new Rect(4f, 4f, 32f, 32f);
        Vector2 topPos = TooltipViewportLayout.ComputePosition(topLeft, size, viewport);
        Assert.GreaterOrEqual(topPos.y, topLeft.yMax, "near top: tooltip flips below anchor");
        Assert.GreaterOrEqual(topPos.y + size.y, topLeft.yMax - 0.01f);

        var bottomRight = new Rect(600f, 440f, 32f, 32f);
        Vector2 brPos = TooltipViewportLayout.ComputePosition(bottomRight, size, viewport);
        Assert.LessOrEqual(brPos.x + size.x, viewport.xMax + 0.01f);
        Assert.GreaterOrEqual(brPos.x, viewport.xMin - 0.01f);
    }

    [UnityTest]
    public IEnumerator Buff_expiring_while_hovered_closes_or_updates_remaining_time()
    {
        yield return WaitForTooltipBuilt(_tooltip);

        _tray.SetTrayCell(new SkillInstance(1068, 1, false, false), 1f);
        using (var enter = MouseOverEvent.GetPooled())
        {
            enter.target = _slot;
            _slot.SendEvent(enter);
        }

        yield return null;
        yield return null;

        _tray.SetTrayCell(new SkillInstance(1204, 1, false, false), 45f);
        yield return new WaitForSecondsRealtime(0.35f);

        var root = _uiHost.GetComponent<UIDocument>().rootVisualElement;
        int visible = 0;
        root.Query(className: AbnormalStatusTooltipBinder.AbnormalTooltipClass).ForEach(e =>
        {
            if (e.resolvedStyle.display != DisplayStyle.None)
                visible++;
        });
        if (visible == 0)
            yield break;

        Label remainValue = root.Q<Label>("remainValue");
        Assert.IsNotNull(remainValue, "hover tooltip must expose remainValue after buff shift");
        Assert.AreEqual("45s", remainValue.text);
    }

    [Test]
    public void Unlimited_buff_shows_no_remain_row()
    {
        var abnormal = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/ToolTips/ToolTipAbnormalStatus");
        var tree = abnormal.CloneTree();
        AbnormalStatusTooltipBinder.Bind(
            tree,
            1068,
            1,
            0f,
            id => TablePacketServices.SysStrings.Get(id),
            TablePacketServices.SkillNames);
        var remainRow = tree.Q<VisualElement>("remainRow");
        Assert.IsNotNull(remainRow, "remainRow must exist in ToolTipAbnormalStatus");
        Assert.AreEqual(DisplayStyle.None, remainRow.style.display.value);
    }

    [Test]
    public void MakeBuffTimeStr_exact_formats_59_60_90_and_over_one_hour()
    {
        Func<int, string> en = id => TablePacketServices.SysStrings.Get(id);
        Assert.AreEqual("59s", BuffRemainingTimeFormatter.Format(59, en));
        Assert.AreEqual("1" + en(1111), BuffRemainingTimeFormatter.Format(60, en));
        Assert.AreEqual("1" + en(1111), BuffRemainingTimeFormatter.Format(90, en));
        Assert.AreEqual("2" + en(1110), BuffRemainingTimeFormatter.Format(7259, en));
    }

    [Test]
    public void Locale_english_has_no_cyrillic_russian_units_from_resolver()
    {
        Func<int, string> en = id => TablePacketServices.SysStrings.Get(id);
        string sample = en(1199) + " : " + BuffRemainingTimeFormatter.Format(59, en);
        Assert.IsFalse(Regex.IsMatch(sample, @"\p{IsCyrillic}"), "English abnormal tooltip must not contain Cyrillic");

        Func<int, string> ru = id => id switch
        {
            88 => "Ур.",
            1199 => "Оставшееся время",
            1110 => " ч.",
            1111 => " мин.",
            _ => "?"
        };
        string ruRemain = BuffRemainingTimeFormatter.Format(59, ru, " сек.");
        StringAssert.Contains("сек.", ruRemain);
        StringAssert.DoesNotContain("Remaining Time", BuffRemainingTimeFormatter.Format(60, ru, " сек."));
    }

    [Test]
    public void Long_buff_name_wraps_in_abnormal_template()
    {
        string uss = ReadAssetsFile("Resources/Data/UI/_Elements/L2StyleSheet.uss");
        StringAssert.Contains(".il-native-abnormal-tooltip-abnormalname {", uss);
        StringAssert.Contains("max-width: 280px;", uss);
        StringAssert.Contains("white-space: normal;", uss);

        var abnormal = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/ToolTips/ToolTipAbnormalStatus");
        var tree = abnormal.CloneTree();
        var name = tree.Q<Label>("abnormalName");
        Assert.NotNull(name);
        Assert.AreEqual(WhiteSpace.Normal, name.style.whiteSpace.value);
    }

    [Test]
    public void Abnormal_tooltip_shell_layout_fits_bound_name_and_wrapped_description()
    {
        const string longName =
            "Greater Battle Potion of Swift Attack Amplification Effect";
        const string longDesc =
            "Increases attack speed. This line is intentionally long so UI Toolkit must wrap "
            + "description text inside the abnormal tooltip instead of clipping it at the shell edge.";

        var shellAsset = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/ToolTips/ToolTipObject");
        var abnormalAsset = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/ToolTips/ToolTipAbnormalStatus");
        Assert.NotNull(shellAsset);
        Assert.NotNull(abnormalAsset);

        VisualElement shell = shellAsset.Instantiate();
        VisualElement controlBox = shell.Q(className: "control-box");
        Assert.NotNull(controlBox);
        var tree = abnormalAsset.CloneTree();
        controlBox.Add(tree);

        AbnormalStatusTooltipBinder.Bind(
            tree,
            1068,
            1,
            240f,
            id => TablePacketServices.SysStrings.Get(id),
            new StubSkillNames(longName, longDesc),
            BuffRemainingTimeFormatter.ResolveSecondsSuffix());

        AttachToLayoutPanel(shell);

        VisualElement root = tree.Q<VisualElement>(className: AbnormalStatusTooltipBinder.AbnormalTooltipClass);
        Label name = tree.Q<Label>("abnormalName");
        Label desc = tree.Q<Label>("abnormalDesc");
        Assert.NotNull(root);
        Assert.NotNull(name);
        Assert.NotNull(desc);

        Assert.AreEqual(longName, name.text);
        Assert.AreEqual(longDesc, desc.text);
        Assert.Greater(name.resolvedStyle.height, 0.5f, "skill name row must paint with non-zero height");
        Assert.Greater(desc.resolvedStyle.height, 14f, "description must wrap to multiple lines");
        Assert.LessOrEqual(name.worldBound.width, 281f);
        Assert.LessOrEqual(desc.worldBound.width, 281f);

        Rect box = root.worldBound;
        Assert.Greater(box.height, name.resolvedStyle.height + desc.resolvedStyle.height);
        AssertContainsVertically(box, name.worldBound, "abnormalName");
        AssertContainsVertically(box, desc.worldBound, "abnormalDesc");
        AssertContainsVertically(box, tree.Q<Label>("remainValue").worldBound, "remainValue");
    }

    [Test]
    public void ResolveSecondsSuffix_matches_player_language_for_subminute_remain()
    {
        string saved = PlayerLanguage.Tag;
        try
        {
            PlayerLanguage.SetTag("en");
            Assert.AreEqual("s", BuffRemainingTimeFormatter.ResolveSecondsSuffix());
            string enRemain = BuffRemainingTimeFormatter.Format(
                12,
                id => TablePacketServices.SysStrings.Get(id),
                BuffRemainingTimeFormatter.ResolveSecondsSuffix());
            Assert.IsFalse(Regex.IsMatch(enRemain, @"\p{IsCyrillic}"));
        }
        finally
        {
            PlayerLanguage.SetTag(saved);
        }
    }

    static void AssertContainsVertically(Rect outer, Rect inner, string label)
    {
        Assert.Greater(inner.height, 0.01f, label + " must have height");
        Assert.GreaterOrEqual(inner.yMin, outer.yMin - 0.5f, label + " must not clip above tooltip box");
        Assert.LessOrEqual(inner.yMax, outer.yMax + 0.5f, label + " must not clip below tooltip box");
    }

    void AttachToLayoutPanel(VisualElement root)
    {
        if (_layoutPanel == null)
        {
            Type panelType = typeof(IPanel).Assembly.GetType("UnityEngine.UIElements.Panel");
            Assert.IsNotNull(panelType, "UI Toolkit Panel type not found");
            MethodInfo createEditorPanel = panelType.GetMethod(
                "CreateEditorPanel",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.IsNotNull(createEditorPanel, "Panel.CreateEditorPanel not found");
            _layoutPanelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            ThemeStyleSheet theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(
                "Assets/Resources/Unity/UI Toolkit/UnityDefaultRuntimeTheme.tss");
            Assert.IsNotNull(theme, "Unity default runtime theme");
            _layoutPanelSettings.themeStyleSheet = theme;
            _layoutPanel = (IPanel)createEditorPanel.Invoke(null, new object[] { _layoutPanelSettings });
            _layoutPanel.visualTree.style.width = 640;
            _layoutPanel.visualTree.style.height = 480;

            StyleSheet sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(StyleSheetAssetPath);
            Assert.IsNotNull(sheet, "L2StyleSheet.uss");
            if (!_layoutPanel.visualTree.styleSheets.Contains(sheet))
                _layoutPanel.visualTree.styleSheets.Add(sheet);
        }

        _layoutPanel.visualTree.Clear();
        _layoutPanel.visualTree.Add(root);
        ForceLayout(root);
    }

    void ForceLayout(VisualElement root)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        MethodInfo applyStyles = _layoutPanel.GetType().GetMethod("ApplyStyles", flags);
        MethodInfo validateLayout = _layoutPanel.GetType().GetMethod("ValidateLayout", flags);
        Assert.IsNotNull(applyStyles, "panel ApplyStyles not found");
        Assert.IsNotNull(validateLayout, "panel ValidateLayout not found");
        applyStyles.Invoke(_layoutPanel, null);
        validateLayout.Invoke(_layoutPanel, null);
        Assert.IsNotNull(root.panel, "root must be attached to a panel");
    }

    [Test]
    public void Debuff_uses_same_abnormal_template_path_as_buff()
    {
        var abnormal = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/ToolTips/ToolTipAbnormalStatus");
        var tree = abnormal.CloneTree();
        AbnormalStatusTooltipBinder.Bind(
            tree,
            1204,
            1,
            30f,
            id => TablePacketServices.SysStrings.Get(id),
            TablePacketServices.SkillNames);
        Assert.IsNotNull(tree.Q<VisualElement>(className: AbnormalStatusTooltipBinder.AbnormalTooltipClass));
        Assert.AreEqual("30s", tree.Q<Label>("remainValue")?.text);
    }

    [Test]
    public void Skill_window_tooltip_still_uses_ToolTipSkill_provider()
    {
        string skillProvider = ReadAssetsFile("Scripts/UI/Game/ToolTip/Support/AbstractDataProvider.Skill.cs");
        StringAssert.Contains("TimeUtils.FormatTime(timeleft)", skillProvider);
        string buffBinding = ReadAssetsFile("Scripts/UI/Game/ToolTip/ToolTipSimple.BindingCore.Core.cs");
        StringAssert.DoesNotContain("TimeUtils.FormatTime", buffBinding);
        StringAssert.Contains("BuffRemainingTimeFormatter", ReadAssetsFile("Scripts/Fineage.UI/AbnormalStatusTooltipBinder.cs"));
    }

    [Test]
    public void DataCell_does_not_register_TooltipManipulator()
    {
        string dataCell = ReadAssetsFile("Scripts/UI/Game/Buffer/Model/DataCell.Core.cs");
        StringAssert.DoesNotContain("new TooltipManipulator", dataCell);
        StringAssert.Contains("ClearAbnormalTooltipManipulator", dataCell);
    }

}