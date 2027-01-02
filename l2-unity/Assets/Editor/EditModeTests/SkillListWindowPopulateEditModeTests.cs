using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

/// <summary>
/// Skills window (MagicSkillWnd) must populate physical/magic/passive rows after SkillList.
/// </summary>
public sealed class SkillListWindowPopulateEditModeTests
{
    GameObject _tooltipHost;
    GameObject _skillListHost;

    [SetUp]
    public void SetUp()
    {
        DestroyAllSkillListWindows();
        SkillListWindow.EditModeResetSingletonForTests();
        _tooltipHost = new GameObject("EditMode_ToolTipSimple");
        var tooltip = _tooltipHost.AddComponent<ToolTipSimple>();
        ToolTipSimplePacketServices.Bind(tooltip);
    }

    static void DestroyAllSkillListWindows()
    {
        var existing = Object.FindObjectsByType<SkillListWindow>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        for (int i = 0; i < existing.Length; i++)
            Object.DestroyImmediate(existing[i].gameObject);
    }

    [TearDown]
    public void TearDown()
    {
        if (_skillListHost != null)
            Object.DestroyImmediate(_skillListHost);
        if (_tooltipHost != null)
            Object.DestroyImmediate(_tooltipHost);
        ToolTipSimplePacketServices.Bind(window: null);
        SkillListWindow.EditModeResetSingletonForTests();
    }

    [Test]
    public void ActiveSkillsHide_CreateSlots_populates_physical_and_magic_rows()
    {
        RunPopulateScenario(applyBeforeMount: false);
    }

    [Test]
    public void ActiveSkillsHide_CreateSlots_before_mount_produces_visible_slots_after_mount()
    {
        RunPopulateScenario(applyBeforeMount: true);
    }

    [Test]
    public void PassiveSkillsHide_CreateSlots_ability_section_uses_interlude_multi_column_row()
    {
        var passiveTemplate = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/SkillLearn/TabPassive");
        var boxRow = Resources.Load<VisualTreeAsset>(L2SkillsUiAssets.SkillsBoxRow);
        var gridRow = Resources.Load<VisualTreeAsset>(L2SkillsUiAssets.SkillsGridRow);
        var slot = Resources.Load<VisualTreeAsset>(L2SkillsUiAssets.SkillsSlot);
        Assert.NotNull(passiveTemplate, "TabPassive.uxml missing");
        Assert.NotNull(boxRow, "SkillsBoxRow missing");
        Assert.NotNull(gridRow, "SkillsGridRow missing");
        Assert.NotNull(slot, "SkillsSlot missing");

        var hide = new PassiveSkillsHide();
        hide.SetPassiveSkillTemplate(passiveTemplate, boxRow, gridRow, slot);

        var skillsPanel = new VisualElement();
        skillsPanel.AddToClassList(SkillListWindowCatalog.ContentClass);
        skillsPanel.style.width = 280;

        var tabHost = new VisualElement();
        tabHost.AddToClassList("unselected-tab");
        skillsPanel.Add(tabHost);

        var content = new VisualElement { name = "Content" };
        tabHost.Add(content);
        hide.GetOrCreateTab(content);

        var passiveSkills = new List<SkillInstance>
        {
            new SkillInstance(1320, 1, true, false),
            new SkillInstance(194, 1, true, false),
            new SkillInstance(210, 1, true, false),
            new SkillInstance(227, 1, true, false),
        };
        hide.CreateSlots(passiveSkills, 0);

        VisualElement rowAbility = content.Q("RowAbility");
        Assert.NotNull(rowAbility, "RowAbility missing");
        int expectedFirstRow = System.Math.Min(L2SkillsPanelLayout.ResolveGridColumns(), passiveSkills.Count);
        Assert.AreEqual(
            expectedFirstRow,
            CountSlotsInFirstGridRow(rowAbility),
            "passive ability row must pack up to Interlude MagicSkillWnd columns per row");
        AssertGridRowsHaveInterludeHeight(rowAbility);
        Assert.Greater(hide.CountVisibleSkillSlots(), 0, "expected visible passive skill slots");
    }

    [Test]
    public void SkillListWindow_apply_before_tab_build_flushes_active_and_passive_slots_on_open()
    {
        var windowAsset = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/SkillLearn/SkillListWindow");
        Assert.NotNull(windowAsset, "SkillListWindow.uxml missing");

        DestroyAllSkillListWindows();
        SkillListWindow.EditModeResetSingletonForTests();

        _skillListHost = new GameObject("SkillListWindowEditModeHost");
        var window = _skillListHost.AddComponent<SkillListWindow>();
        window.EditorTestClaimSingletonForTests();
        window.EditorTestLoadAssets();
        Assert.IsTrue(window.IsSkillListSingletonOwnerForTests, "test host must own SkillListWindow singleton");

        var visualRoot = windowAsset.Instantiate();
        var host = new VisualElement { name = "UITestRoot" };
        host.style.width = 420;
        host.style.height = 360;
        host.Add(visualRoot);

        window.EditorTestInitWindow(host);

        var skills = new List<SkillInstance>
        {
            new SkillInstance(3, 1, false, false),
            new SkillInstance(1177, 1, false, false),
            new SkillInstance(1320, 1, true, false),
            new SkillInstance(194, 1, true, false),
            new SkillInstance(210, 1, true, false),
        };

        window.UpdateSkillList(skills);
        Assert.Greater(window.PendingSkillCountForEditModeTests, 0, "packet before tab chrome should defer");
        Assert.AreEqual(skills.Count, window.AppliedSkillCountForEditModeTests);

        var content = window.EditorTestQueryContent();
        Assert.NotNull(content, "SkillListWindow content missing");
        VisualElement tabView = content.Q("InventoryTabView") ?? content;

        window.EditorFinishTabBuildForTests(tabView);

        Assert.AreEqual(0, window.PendingSkillCountForEditModeTests, "pending should flush after tab build");
        Assert.Greater(window.ActiveVisibleSkillSlotsForEditModeTests, 0, "active tab should expose slots");
        Assert.Greater(window.PassiveVisibleSkillSlotsForEditModeTests, 0, "passive tab should expose slots");

        VisualElement gridRow = FindFirstSkillGridRow(window.EditorTestQueryContent());
        Assert.NotNull(gridRow, "skills-grid-row missing after skill list populate");
        Assert.GreaterOrEqual(
            L2SkillsPanelLayout.ReadConfiguredRowHeight(gridRow),
            L2SkillsPanelLayout.RowHeight - 0.01f,
            "skill grid row must keep Interlude 36px row height");

        VisualElement rowAbility = window.EditorTestQueryContent()?.Q("RowAbility");
        Assert.NotNull(rowAbility, "RowAbility missing on passive tab template");
        int passiveCount = 3;
        int expectedPassiveRow = System.Math.Min(L2SkillsPanelLayout.ResolveGridColumns(), passiveCount);
        Assert.AreEqual(
            expectedPassiveRow,
            CountSlotsInFirstGridRow(rowAbility),
            "passive Ability skills first row must use Interlude column count (up to skill count)");
    }

    [Test]
    public void SkillListWindow_tab_headers_match_interlude_active_and_passive_only()
    {
        Assert.IsNull(
            Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/SkillLearn/TabLearn"),
            "TabLearn.uxml must stay removed; Interlude MagicSkillWnd has no Learn Skill tab");

        var windowAsset = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/SkillLearn/SkillListWindow");
        Assert.NotNull(windowAsset, "SkillListWindow.uxml missing");

        DestroyAllSkillListWindows();
        SkillListWindow.EditModeResetSingletonForTests();

        _skillListHost = new GameObject("SkillListWindowTabHeaderHost");
        var window = _skillListHost.AddComponent<SkillListWindow>();
        window.EditorTestClaimSingletonForTests();
        window.EditorTestLoadAssets();

        var visualRoot = windowAsset.Instantiate();
        var host = new VisualElement { name = "UITestRoot" };
        host.Add(visualRoot);
        window.EditorTestInitWindow(host);

        var content = window.EditorTestQueryContent();
        VisualElement tabView = content.Q("InventoryTabView") ?? content;
        window.EditorFinishTabBuildForTests(tabView);

        var headers = tabView.Query(className: "tab-header").ToList();
        Assert.AreEqual(2, headers.Count, "MagicSkillWnd must expose exactly Active and Passive tab headers");
    }

    [Test]
    public void SkillListWindow_update_before_embed_then_EmbedInto_refreshes_row_layout()
    {
        SkillListWindow window = CreateBuiltSkillListWindow(out VisualElement uiHost, out List<SkillInstance> skills, applySkills: false);
        window.UpdateSkillList(skills);
        Assert.Greater(window.PendingSkillCountForEditModeTests, 0);

        var embedHost = new VisualElement { name = "SkillsEmbedHost" };
        embedHost.style.width = 320;
        embedHost.style.height = 280;
        window.EmbedInto(embedHost);

        Assert.AreEqual(0, window.PendingSkillCountForEditModeTests);
        VisualElement panel = window.EditorTestQueryContent();
        Assert.NotNull(panel);
        Assert.AreEqual(embedHost, panel.hierarchy.parent);
        AssertGridRowsHaveInterludeHeight(FindFirstSkillGridRow(panel));
        LogAssert.NoUnexpectedReceived();
    }

    [Test]
    public void SkillListWindow_embedded_repeated_UpdateSkillList_keeps_interlude_row_height()
    {
        SkillListWindow window = CreateBuiltSkillListWindow(out _, out List<SkillInstance> skills);
        var embedHost = new VisualElement { name = "SkillsEmbedHost" };
        embedHost.style.width = 320;
        embedHost.style.height = 280;
        window.EmbedInto(embedHost);

        for (int i = 0; i < 5; i++)
            window.UpdateSkillList(skills);

        VisualElement panel = window.EditorTestQueryContent();
        Assert.NotNull(panel);
        AssertGridRowsHaveInterludeHeight(FindFirstSkillGridRow(panel));
        LogAssert.NoUnexpectedReceived();
    }

    [Test]
    public void SkillListWindow_rebuild_window_shell_after_embed_uses_fresh_content_root()
    {
        SkillListWindow window = CreateBuiltSkillListWindow(out VisualElement uiHost, out List<SkillInstance> skills);
        var embedHost = new VisualElement { name = "SkillsEmbedHost" };
        window.EmbedInto(embedHost);
        window.UpdateSkillList(skills);

        VisualElement stalePanel = window.EditorTestQueryContent();
        embedHost.Clear();
        uiHost.Clear();

        window.EditorTestInitWindow(uiHost);
        VisualElement freshContent = window.EditorTestQueryContent();
        Assert.NotNull(freshContent);
        Assert.AreNotSame(stalePanel, freshContent);

        VisualElement tabView = freshContent.Q("InventoryTabView") ?? freshContent;
        window.EditorFinishTabBuildForTests(tabView);
        window.UpdateSkillList(skills);

        AssertGridRowsHaveInterludeHeight(FindFirstSkillGridRow(window.EditorTestQueryContent()));
        LogAssert.NoUnexpectedReceived();
    }

    [Test]
    public void SkillListWindow_passive_tab_new_learned_skill_row_has_interlude_height()
    {
        SkillListWindow window = CreateBuiltSkillListWindow(out _, out List<SkillInstance> skills);
        VisualElement panel = window.EditorTestQueryContent();
        Assert.NotNull(panel);

        VisualElement passiveHeader = panel.Q("Passive");
        Assert.NotNull(passiveHeader, "Passive tab header missing");
        using (MouseDownEvent evt = MouseDownEvent.GetPooled())
        {
            evt.target = passiveHeader;
            passiveHeader.SendEvent(evt);
        }

        var withNewPassive = new List<SkillInstance>(skills);
        withNewPassive.Add(new SkillInstance(227, 1, true, false));
        window.UpdateSkillList(withNewPassive);

        VisualElement rowAbility = panel.Q("RowAbility");
        Assert.NotNull(rowAbility, "RowAbility missing after passive tab switch");
        int expectedFirstRow = System.Math.Min(L2SkillsPanelLayout.ResolveGridColumns(), 4);
        Assert.AreEqual(expectedFirstRow, CountSlotsInFirstGridRow(rowAbility));
        AssertGridRowsHaveInterludeHeight(rowAbility);
        LogAssert.NoUnexpectedReceived();
    }

    SkillListWindow CreateBuiltSkillListWindow(
        out VisualElement uiHost,
        out List<SkillInstance> skills,
        bool applySkills = true)
    {
        var windowAsset = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/SkillLearn/SkillListWindow");
        Assert.NotNull(windowAsset, "SkillListWindow.uxml missing");

        DestroyAllSkillListWindows();
        SkillListWindow.EditModeResetSingletonForTests();

        _skillListHost = new GameObject("SkillListWindowEditModeHost");
        var window = _skillListHost.AddComponent<SkillListWindow>();
        window.EditorTestClaimSingletonForTests();
        window.EditorTestLoadAssets();

        var visualRoot = windowAsset.Instantiate();
        uiHost = new VisualElement { name = "UITestRoot" };
        uiHost.style.width = 420;
        uiHost.style.height = 360;
        uiHost.Add(visualRoot);

        window.EditorTestInitWindow(uiHost);

        skills = new List<SkillInstance>
        {
            new SkillInstance(3, 1, false, false),
            new SkillInstance(1177, 1, false, false),
            new SkillInstance(1320, 1, true, false),
            new SkillInstance(194, 1, true, false),
            new SkillInstance(210, 1, true, false),
        };

        VisualElement content = window.EditorTestQueryContent();
        Assert.NotNull(content, "SkillListWindow content missing");
        VisualElement tabView = content.Q("InventoryTabView") ?? content;
        window.EditorFinishTabBuildForTests(tabView);

        if (applySkills)
            window.UpdateSkillList(skills);

        return window;
    }

    static void AssertGridRowsHaveInterludeHeight(VisualElement rowRoot)
    {
        VisualElement gridRow = FindFirstSkillGridRow(rowRoot);
        Assert.NotNull(gridRow, "skills-grid-row missing under category row");
        Assert.GreaterOrEqual(
            L2SkillsPanelLayout.ReadConfiguredRowHeight(gridRow),
            L2SkillsPanelLayout.RowHeight - 0.01f,
            "skill grid row must keep Interlude 36px row height");
    }

    static VisualElement FindFirstSkillGridRow(VisualElement rowRoot)
    {
        if (rowRoot == null)
            return null;

        if (rowRoot.ClassListContains("skills-grid-row"))
            return rowRoot;

        for (int i = 0; i < rowRoot.childCount; i++)
        {
            VisualElement found = FindFirstSkillGridRow(rowRoot[i]);
            if (found != null)
                return found;
        }

        return null;
    }

    static void RunPopulateScenario(bool applyBeforeMount)
    {
        var activeTemplate = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/SkillLearn/TabActive");
        var boxRow = Resources.Load<VisualTreeAsset>(L2SkillsUiAssets.SkillsBoxRow);
        var gridRow = Resources.Load<VisualTreeAsset>(L2SkillsUiAssets.SkillsGridRow);
        var slot = Resources.Load<VisualTreeAsset>(L2SkillsUiAssets.SkillsSlot);
        Assert.NotNull(activeTemplate, "TabActive.uxml missing");
        Assert.NotNull(boxRow, "SkillsBoxRow missing");
        Assert.NotNull(gridRow, "SkillsGridRow missing");
        Assert.NotNull(slot, "SkillsSlot missing");

        var hide = new ActiveSkillsHide();
        hide.SetActiveSkillTemplate(activeTemplate, boxRow, gridRow, slot);

        var host = new VisualElement();
        host.style.width = 260;

        var activeSkills = new List<SkillInstance>
        {
            new SkillInstance(3, 1, false, false),
            new SkillInstance(1177, 1, false, false),
        };

        if (applyBeforeMount)
            hide.CreateSlots(activeSkills, 0);

        hide.GetOrCreateTab(host);

        if (!applyBeforeMount)
            hide.CreateSlots(activeSkills, 0);

        VisualElement rowPhysical = host.Q("RowPhysical");
        VisualElement rowMagical = host.Q("RowMagical");
        Assert.NotNull(rowPhysical, "RowPhysical missing");
        Assert.NotNull(rowMagical, "RowMagical missing");
        Assert.Greater(rowPhysical.childCount, 0, "physical row has no slot panels");
        Assert.AreNotEqual(DisplayStyle.None, rowPhysical.style.display.value, "physical section collapsed");

        int physicalSlots = CountSkillSlots(rowPhysical);
        Assert.Greater(physicalSlots, 0, "physical active skills should create slots");
        AssertGridRowsHaveInterludeHeight(rowPhysical);

        Assert.Greater(hide.CountVisibleSkillSlots(), 0, "expected visible skill slots in hierarchy");
        Assert.IsFalse(DisplayHiddenUpChain(host), "tab host has DisplayStyle.None in ancestor chain");
    }

    static bool DisplayHiddenUpChain(VisualElement el)
    {
        while (el != null)
        {
            if (el.style.display == DisplayStyle.None)
                return true;
            el = el.hierarchy.parent;
        }

        return false;
    }

    static int CountSkillSlots(VisualElement rowRoot)
    {
        if (rowRoot == null)
            return 0;
        int n = 0;
        for (int b = 0; b < rowRoot.childCount; b++)
        {
            VisualElement box = rowRoot[b];
            for (int r = 0; r < box.childCount; r++)
            {
                VisualElement grid = box[r];
                VisualElement slotsHost = grid.Q("RowsVirtual");
                if (slotsHost != null)
                    n += slotsHost.childCount;
            }
        }

        return n;
    }

    static int CountSlotsInFirstGridRow(VisualElement rowRoot)
    {
        if (rowRoot == null || rowRoot.childCount == 0)
            return 0;

        VisualElement box = rowRoot[0];
        if (box == null || box.childCount == 0)
            return 0;

        VisualElement grid = box[0];
        VisualElement slotsHost = grid?.Q("RowsVirtual");
        return slotsHost != null ? slotsHost.childCount : 0;
    }
}