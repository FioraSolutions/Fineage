using System;
using System.Collections;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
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
        var abnormal = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/ToolTips/ToolTipAbnormalStatus");
        var tree = abnormal.CloneTree();
        var name = tree.Q<Label>("abnormalName");
        Assert.NotNull(name);
        Assert.AreEqual(WhiteSpace.Normal, name.style.whiteSpace.value);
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