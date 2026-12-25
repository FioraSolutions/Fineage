using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Native InventoryWindow.uxml contract (FIN-480): xdat control names, Interlude layout spec,
/// paperdoll bind map, henna rows, weight fill, bag grid chrome, and no removed templates.
/// </summary>
public sealed class InventoryWndNativeUxmlEditModeTests
{
    const string UxmlResource = "Data/UI/_Elements/Game/Inventory/InventoryWindow";
    const string UxmlPath = "Assets/Resources/Data/UI/_Elements/Game/Inventory/InventoryWindow.uxml";
    const string GearBindPath = "Assets/Scripts/UI/Game/Inventory/InventoryGearTab.Bind.Core.cs";
    const string WeightHelpersPath = "Assets/Scripts/UI/Game/Inventory/InventoryWindow.Weight.Helpers.cs";
    const string ActionsCorePath = "Assets/Scripts/UI/Game/Inventory/InventoryWindow.Actions.Core.cs";
    const string ThisTestFileRelative = "Editor/EditModeTests/InventoryWndNativeUxmlEditModeTests.cs";
    const string RemovedTemplateA = "WindowTemplate" + "InventoryInterlude";
    const string RemovedTemplateB = "Template/" + "InventorySlot.uxml";

    static readonly string[] EquipItemNames =
    {
        "EquipItem_Hair", "EquipItem_Head", "EquipItem_Hair2",
        "EquipItem_RHand", "EquipItem_Chest", "EquipItem_LHand",
        "EquipItem_Gloves", "EquipItem_Legs", "EquipItem_Feet",
        "EquipItem_Underwear", "EquipItem_Neck",
        "EquipItem_REar", "EquipItem_LEar",
        "EquipItem_RFinger", "EquipItem_LFinger",
    };

    static VisualElement LoadInventoryWnd()
    {
        VisualTreeAsset uxml = Resources.Load<VisualTreeAsset>(UxmlResource);
        Assert.IsNotNull(uxml, "InventoryWindow.uxml must load from Resources");
        VisualElement root = uxml.Instantiate().Q("InventoryWnd");
        Assert.IsNotNull(root, "InventoryWnd root element");
        return root;
    }

    [Test]
    public void Native_InventoryWnd_authors_all_xdat_controls_with_expected_types()
    {
        VisualElement root = LoadInventoryWnd();

        foreach (string name in EquipItemNames)
        {
            VisualElement slot = root.Q(name);
            Assert.IsNotNull(slot, "missing paperdoll slot " + name);
            Assert.IsNotNull(slot.Q("SlotBg"), name + " SlotBg");
        }

        Assert.IsNotNull(root.Q("HennaItem"), "HennaItem");
        Assert.IsNotNull(root.Q("Henna1"));
        Assert.IsNotNull(root.Q("Henna2"));
        Assert.IsNotNull(root.Q("Henna3"));

        Assert.IsNotNull(root.Q("InventoryTab"), "InventoryTab row host");
        Assert.IsNotNull(root.Q<Label>("ItemCount"), "ItemCount");
        Assert.IsNotNull(root.Q("tab-content-container"), "tab-content-container for InventoryItem/QuestItem pages");

        Assert.IsNotNull(root.Q("AdenaIcon"));
        Assert.IsNotNull(root.Q<Label>("AdenaText"));
        Assert.IsNotNull(root.Q("InvenWeight"));
        Assert.IsNotNull(root.Q("InvenWeight__fill"));
        Assert.IsNotNull(root.Q("InvenWeight__track"));
        Assert.IsNotNull(root.Q<Label>("InvenWeight__text"));
        Assert.IsNotNull(root.Q<Button>("TrashButton"));

        Assert.IsNull(root.Q("CrystallizeButton"), "CrystallizeButton is out of scope for FIN-480");
    }

    [Test]
    public void Native_InventoryWnd_uxml_has_no_inline_style_attributes()
    {
        string text = File.ReadAllText(UxmlPath);
        Assert.IsFalse(text.Contains("style=\""), "InventoryWindow.uxml must not use inline style attributes");
        Assert.IsFalse(text.Contains("<ui:Template"), "native InventoryWnd must not use chrome templates");
        Assert.IsFalse(text.Contains("<ui:Instance"), "native InventoryWnd must not use template instances");
    }

    [Test]
    public void Native_InventoryWnd_root_uses_interlude_screen_anchor_uss()
    {
        VisualElement root = LoadInventoryWnd();
        Assert.IsTrue(root.ClassListContains("il-native-inventory-window"));
        string uss = File.ReadAllText("Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss");
        StringAssert.Contains("width: 256px", uss);
        StringAssert.Contains("right: 46px", uss);
        StringAssert.Contains("translate: 0 -250px", uss);
    }

    [Test]
    public void Native_InventoryWnd_weight_fill_is_percent_fill_without_pixel_hacks_in_helpers()
    {
        VisualElement root = LoadInventoryWnd();
        VisualElement fill = root.Q("InvenWeight__fill");
        Assert.IsTrue(fill.ClassListContains("l2-bar-percent-fill"));

        string weightSource = File.ReadAllText(WeightHelpersPath);
        Assert.IsFalse(weightSource.Contains("104f"), "inventory weight must not use magic pixel fallback");
        Assert.IsFalse(weightSource.Contains("resolvedStyle.width"), "inventory weight must not read resolvedStyle width");
        Assert.IsFalse(weightSource.Contains("SetFillFixed"), "inventory weight must use SetFill");
        StringAssert.Contains("L2ResourceBarView.SetFill(_weightFill, _weightTrack", weightSource);
    }

    [Test]
    public void Native_InventoryWnd_title_uses_l10n_binder_for_locale_changes()
    {
        string source = File.ReadAllText(ActionsCorePath);
        StringAssert.Contains("L10nUiBinder.SetText(titleLabel, \"ui.window.inventory\")", source);
    }

    [Test]
    public void Native_InventoryWnd_paperdoll_bind_map_uses_xdat_equip_names()
    {
        string bind = File.ReadAllText(GearBindPath);
        foreach (string name in EquipItemNames)
            StringAssert.Contains("\"" + name + "\"", bind);
        Assert.IsFalse(bind.Contains("\"Hat1\""), "legacy Hat1 bind name must be gone");
        Assert.IsFalse(bind.Contains("\"Torso\""), "legacy Torso bind name must be gone");
    }

    [Test]
    public void Native_InventoryWnd_paperdoll_uses_explicit_row_end_and_last_row_classes()
    {
        VisualElement root = LoadInventoryWnd();
        Assert.IsTrue(root.Q("EquipItem_Hair2").ClassListContains("il-native-inventory-gear-slot-row-end"));
        Assert.IsTrue(root.Q("EquipItem_LHand").ClassListContains("il-native-inventory-gear-slot-row-end"));
        Assert.IsTrue(root.Q("EquipItem_Feet").ClassListContains("il-native-inventory-gear-slot-row-end"));
        Assert.IsTrue(root.Q("EquipItem_Feet").ClassListContains("il-native-inventory-gear-slot-last-row"));
        Assert.IsTrue(root.Q("EquipItem_Neck").ClassListContains("il-native-inventory-gear-slot-row-end"));
        Assert.IsTrue(root.Q("EquipItem_LFinger").ClassListContains("il-native-inventory-gear-slot-row-end"));
        Assert.IsTrue(root.Q("EquipItem_LFinger").ClassListContains("il-native-inventory-gear-slot-last-row"));

        string uss = File.ReadAllText("Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss");
        StringAssert.Contains(".il-native-inventory-gear-slot-row-end", uss);
        StringAssert.Contains(".il-native-inventory-gear-slot-last-row", uss);
        Assert.IsFalse(uss.Contains(".il-native-inventory-armor .il-native-inventory-gear-slot:nth-child"));
        Assert.IsFalse(uss.Contains(".il-native-inventory-bag-slot:nth-child"));
    }

    [Test]
    public void Native_InventoryWnd_henna_cells_use_mark_art_and_last_row_has_no_trailing_gap()
    {
        VisualElement root = LoadInventoryWnd();
        VisualElement henna3 = root.Q("Henna3");
        Assert.IsTrue(henna3.ClassListContains("il-native-inventory-henna-cell-last"));

        string uss = File.ReadAllText("Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss");
        StringAssert.Contains(".il-native-inventory-henna-cell-last", uss);
        StringAssert.Contains("margin-bottom: 0", uss.Split(".il-native-inventory-henna-cell-last")[1].Split('}')[0]);
        StringAssert.Contains("Inventory_Interlude_Mark", uss);
    }

    [Test]
    public void Native_InventoryWnd_bag_slot_template_is_inventory_specific_37x35()
    {
        VisualTreeAsset slot = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/Inventory/InventoryBagSlot");
        Assert.IsNotNull(slot, "InventoryBagSlot.uxml");
        VisualElement ele = slot.Instantiate();
        VisualElement host = ele.Q(className: "il-native-inventory-bag-slot") ?? ele;
        Assert.IsTrue(host.ClassListContains("il-native-inventory-bag-slot"));
        Assert.IsNotNull(host.Q("SlotDiabled"), "SlotDiabled overlay must exist for disabled last slot");

        string bagSlotUxml = File.ReadAllText("Assets/Resources/Data/UI/_Elements/Game/Inventory/InventoryBagSlot.uxml");
        Assert.IsFalse(bagSlotUxml.Contains("style=\""));

        string uss = File.ReadAllText("Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss");
        StringAssert.Contains(".il-native-inventory-bag-slot", uss);
        StringAssert.Contains("width: 37px", uss.Split(".il-native-inventory-bag-slot {")[1].Split('}')[0]);
        StringAssert.Contains("height: 35px", uss.Split(".il-native-inventory-bag-slot {")[1].Split('}')[0]);
        StringAssert.Contains("margin: 0", uss.Split(".il-native-inventory-bag-slot {")[1].Split('}')[0]);
        StringAssert.Contains(".il-native-inventory-bag-slot .il-native-inventory-bag-slot-bg", uss);
        StringAssert.Contains("background-image: none", uss.Split(".il-native-inventory-bag-slot .il-native-inventory-bag-slot-bg")[1].Split('}')[0]);
        StringAssert.Contains("ItemWindow_IconDisable", uss);
    }

    [Test]
    public void Native_InventoryWnd_tab_scroll_uses_right_column_class()
    {
        VisualTreeAsset tab = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/Inventory/InventoryTab");
        Assert.IsNotNull(tab);
        ScrollView scroll = tab.Instantiate().Q<ScrollView>("ScrollView");
        Assert.IsNotNull(scroll);
        Assert.IsTrue(scroll.ClassListContains("l2-scroll-view--right-column"));
    }

    [Test]
    public void Native_InventoryWnd_layout_spec_matches_InventoryWnd_json_footer_and_tabs()
    {
        string uss = File.ReadAllText("Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss");
        // Footer row starts at plate y=331; adena icon y=335 → stats margin-top 4 inside the row.
        StringAssert.Contains(".il-native-inventory-footer-stats", uss);
        StringAssert.Contains("margin-top: 4px", uss.Split(".il-native-inventory-footer-stats")[1].Split('}')[0]);
        StringAssert.Contains("margin-left: 98px", uss.Split(".il-native-inventory-footer-stats")[1].Split('}')[0]);
        StringAssert.Contains("width: 16px", uss.Split(".il-native-inventory-adena-icon")[1].Split('}')[0]);
        StringAssert.Contains("height: 12px", uss.Split(".il-native-inventory-adena-icon")[1].Split('}')[0]);
        StringAssert.Contains("width: 85px", uss.Split(".il-native-inventory-weight")[1].Split('}')[0]);
        StringAssert.Contains("margin-right: 14px", uss.Split(".il-native-inventory-trash-btn")[1].Split('}')[0]);
        StringAssert.Contains("margin-top: 13px", uss.Split(".il-native-inventory-tab-row")[1].Split('}')[0]);
        StringAssert.Contains("padding-left: 12px", uss.Split(".il-native-inventory-tab-row")[1].Split('}')[0]);
        StringAssert.Contains("height: 49px", uss.Split(".il-native-inventory-footer {")[1].Split('}')[0]);
    }

    [Test]
    public void Native_InventoryWnd_world_bounds_match_back_texture_interlude_coords()
    {
        VisualElement root = BuildLaidOutInventoryWndForMeasure();
        try
        {
            VisualElement back = root.Q("BackTexture");
            Assert.IsNotNull(back);
            ForceLayout(root);

            AssertBackLocal(back, root.Q("EquipItem_Hair2"), 92f, 16f);
            AssertBackLocal(back, root.Q("EquipItem_Feet"), 92f, 92f);
            AssertBackLocal(back, root.Q("EquipItem_LFinger"), 176f, 92f);
            // Original Tab "InventoryTab" is x=12 w=189; the row host spans the full plate and holds
            // tab-headers (the tabs) plus ItemCount, so the xdat rect belongs to tab-headers.
            VisualElement tabHeaders = root.Q("InventoryTab").Q("tab-headers");
            AssertBackLocal(back, tabHeaders, 12f, 139f);
            Assert.AreEqual(189f, tabHeaders.worldBound.width, 1f, "tab-headers width (xdat InventoryTab)");
            Assert.AreEqual(23f, tabHeaders.worldBound.height, 1f, "tab-headers height (xdat InventoryTab)");
            AssertBackLocal(back, root.Q("AdenaIcon"), 98f, 335f);
            AssertBackLocal(back, root.Q("InvenWeight"), 117f, 352f);
            AssertBackLocal(back, root.Q("TrashButton"), 208f, 331f);

            VisualElement inventoryItem = root.Q("InventoryItem");
            VisualElement questItem = root.Q("QuestItem");
            VisualElement content = inventoryItem.Q("Content");
            IList<VisualElement> slots = content.Children().ToList();
            Assert.GreaterOrEqual(slots.Count, 7, "fixture needs at least seven bag slots");
            AssertBackLocal(back, slots[0], 9f, 168f);
            AssertBackLocal(back, slots[5], 194f, 168f);
            AssertBackLocal(back, slots[6], 9f, 203f);

            questItem.AddToClassList("unselected-tab");
            inventoryItem.RemoveFromClassList("unselected-tab");
            ForceLayout(root);
            Assert.AreEqual(DisplayStyle.Flex, inventoryItem.resolvedStyle.display, "InventoryItem page visible");
            Assert.AreEqual(DisplayStyle.None, questItem.resolvedStyle.display, "QuestItem page hidden");

            inventoryItem.AddToClassList("unselected-tab");
            questItem.RemoveFromClassList("unselected-tab");
            ForceLayout(root);
            Assert.AreEqual(DisplayStyle.None, inventoryItem.resolvedStyle.display, "InventoryItem page hidden after switch");
            Assert.AreEqual(DisplayStyle.Flex, questItem.resolvedStyle.display, "QuestItem page visible after switch");
        }
        finally
        {
            TearDownMeasureHost(root);
        }
    }

    [Test]
    public void Removed_inventory_chrome_templates_are_not_referenced_in_repo()
    {
        string assetsRoot = Application.dataPath;
        string thisTestFile = Path.GetFullPath(Path.Combine(assetsRoot, ThisTestFileRelative)).Replace("\\", "/");
        var offenders = new List<string>();
        foreach (string path in Directory.EnumerateFiles(assetsRoot, "*.cs", SearchOption.AllDirectories))
        {
            if (path.Contains("/Library/"))
                continue;
            if (Path.GetFullPath(path).Replace("\\", "/") == thisTestFile)
                continue;
            string text = File.ReadAllText(path);
            if (text.Contains(RemovedTemplateA))
                offenders.Add(path);
            if (text.Contains(RemovedTemplateB))
                offenders.Add(path);
        }

        Assert.IsEmpty(offenders, "Removed templates must not be referenced: " + string.Join(", ", offenders.Take(8)));
    }

    [Test]
    public void Henna_slots_show_two_before_second_class_and_three_after_in_uxml_tree()
    {
        VisualElement root = LoadInventoryWnd();
        var h1 = root.Q("Henna1");
        var h2 = root.Q("Henna2");
        var h3 = root.Q("Henna3");
        var hennaRoot = new VisualElement { name = "HennaHost" };
        hennaRoot.Add(h1);
        hennaRoot.Add(h2);
        hennaRoot.Add(h3);

        InterludeHennaSlots.ApplySlotVisibility(hennaRoot, (int)ClassId.ORC_FIGHTER);
        Assert.AreEqual(DisplayStyle.Flex, h1.style.display.value);
        Assert.AreEqual(DisplayStyle.Flex, h2.style.display.value);
        Assert.AreEqual(DisplayStyle.None, h3.style.display.value);

        InterludeHennaSlots.ApplySlotVisibility(hennaRoot, (int)ClassId.TYRANT);
        Assert.AreEqual(DisplayStyle.Flex, h3.style.display.value);
    }

    static IPanel s_measurePanel;
    static PanelSettings s_measureOwner;

    static VisualElement InstantiateInventoryTabPage(VisualTreeAsset tabTemplate, string pageName, bool hidden)
    {
        TemplateContainer tree = tabTemplate.Instantiate();
        VisualElement page = tree.Q("Tab") ?? tree[0];
        page.name = pageName;
        if (hidden)
            page.AddToClassList("unselected-tab");
        return page;
    }

    static VisualElement BuildLaidOutInventoryWndForMeasure()
    {
        StyleSheet sheet = Resources.Load<StyleSheet>("Data/UI/_Elements/L2StyleSheet");
        Assert.IsNotNull(sheet, "L2StyleSheet.uss");

        VisualElement root = LoadInventoryWnd();
        root.style.position = Position.Absolute;
        root.style.left = 0;
        root.style.top = 0;
        root.style.right = StyleKeyword.Undefined;
        root.style.translate = new StyleTranslate(new Translate(0, 0));
        root.styleSheets.Add(sheet);

        VisualTreeAsset tabTemplate = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/Inventory/InventoryTab");
        VisualTreeAsset bagSlotTemplate = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/Inventory/InventoryBagSlot");
        Assert.IsNotNull(tabTemplate);
        Assert.IsNotNull(bagSlotTemplate);

        VisualElement inventoryItem = InstantiateInventoryTabPage(tabTemplate, "InventoryItem", hidden: false);
        VisualElement questItem = InstantiateInventoryTabPage(tabTemplate, "QuestItem", hidden: true);
        root.Q("tab-content-container").Add(inventoryItem);
        root.Q("tab-content-container").Add(questItem);

        VisualElement content = inventoryItem.Q("Content");
        for (int i = 0; i < 7; i++)
            content.Add(bagSlotTemplate.Instantiate());

        DisposeMeasurePanel();
        // Standalone editor panel: no EditorWindow, so layout also works in -batchmode -nographics
        // (showing an EditorWindow there logs "No graphic device is available").
        System.Type panelType = typeof(IPanel).Assembly.GetType("UnityEngine.UIElements.Panel");
        Assert.IsNotNull(panelType, "UI Toolkit Panel type not found");
        System.Reflection.MethodInfo createEditorPanel = panelType.GetMethod(
            "CreateEditorPanel",
            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
        Assert.IsNotNull(createEditorPanel, "UI Toolkit Panel.CreateEditorPanel not found");
        s_measureOwner = ScriptableObject.CreateInstance<PanelSettings>();
        s_measurePanel = (IPanel)createEditorPanel.Invoke(null, new object[] { s_measureOwner });
        VisualElement panelRoot = s_measurePanel.visualTree;
        panelRoot.style.width = 400;
        panelRoot.style.height = 500;
        panelRoot.styleSheets.Add(sheet);
        panelRoot.Add(root);
        return root;
    }

    static void ForceLayout(VisualElement root)
    {
        // Nothing repaints in batchmode, so run the panel's layout pass synchronously
        // (otherwise worldBound stays NaN).
        IPanel panel = root.panel;
        Assert.IsNotNull(panel, "InventoryWnd must be attached to the measure panel");
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance
            | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
        System.Reflection.MethodInfo applyStyles = panel.GetType().GetMethod("ApplyStyles", flags);
        System.Reflection.MethodInfo validateLayout = panel.GetType().GetMethod("ValidateLayout", flags);
        Assert.IsNotNull(applyStyles, "UI Toolkit panel ApplyStyles not found");
        Assert.IsNotNull(validateLayout, "UI Toolkit panel ValidateLayout not found");
        applyStyles.Invoke(panel, null);
        validateLayout.Invoke(panel, null);
    }

    static void TearDownMeasureHost(VisualElement root)
    {
        root.RemoveFromHierarchy();
        DisposeMeasurePanel();
    }

    static void DisposeMeasurePanel()
    {
        (s_measurePanel as System.IDisposable)?.Dispose();
        s_measurePanel = null;
        if (s_measureOwner != null)
        {
            UnityEngine.Object.DestroyImmediate(s_measureOwner);
            s_measureOwner = null;
        }
    }

    static void AssertBackLocal(VisualElement back, VisualElement control, float x, float y, float tolerance = 1f)
    {
        Assert.IsNotNull(control, "control missing for layout assertion");
        Rect backRect = back.worldBound;
        Rect controlRect = control.worldBound;
        Assert.Greater(backRect.width, 1f, "BackTexture must be laid out");
        float localX = controlRect.xMin - backRect.xMin;
        float localY = controlRect.yMin - backRect.yMin;
        Assert.AreEqual(x, localX, tolerance, control.name + " x relative to BackTexture");
        Assert.AreEqual(y, localY, tolerance, control.name + " y relative to BackTexture");
    }

}
