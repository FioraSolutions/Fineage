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
        Assert.IsNotNull(root.Q("InvenWeightIcon"));
        Assert.IsNotNull(root.Q("InvenWeight"));
        Assert.IsNotNull(root.Q("InvenWeight__fill"));
        Assert.IsNotNull(root.Q("InvenWeight__track"));
        Assert.IsNotNull(root.Q<Label>("InvenWeight__text"));
        Assert.IsNotNull(root.Q<Button>("TrashButton"));
        Assert.IsNotNull(root.Q<Button>("CrystallizeButton"), "CrystallizeButton (xdat InventoryWnd)");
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
        Assert.IsTrue(root.Q("EquipItem_Neck").ClassListContains("il-native-inventory-gear-slot-row-end"));
        Assert.IsTrue(root.Q("EquipItem_LFinger").ClassListContains("il-native-inventory-gear-slot-row-end"));

        // FIN-484 / #2872: paperdoll rows are explicit containers; the vertical gap is on the row.
        foreach (string rowName in new[] { "ArmorRow1", "ArmorRow2", "ArmorRow3", "JewelRow1", "JewelRow2", "JewelRow3" })
        {
            VisualElement row = root.Q(rowName);
            Assert.IsNotNull(row, "missing explicit paperdoll row " + rowName);
            Assert.IsTrue(row.ClassListContains("il-native-inventory-gear-row"), rowName + " gear-row class");
        }
        Assert.IsTrue(root.Q("ArmorRow3").ClassListContains("il-native-inventory-gear-row--last"));
        Assert.IsTrue(root.Q("JewelRow3").ClassListContains("il-native-inventory-gear-row--last"));
        Assert.AreSame(root.Q("ArmorRow3"), root.Q("EquipItem_Legs").parent, "Legs lives in ArmorRow3");
        Assert.AreSame(root.Q("JewelRow3"), root.Q("EquipItem_LFinger").parent, "LFinger lives in JewelRow3");
        foreach (string name in EquipItemNames)
            Assert.IsFalse(root.Q(name).ClassListContains("il-native-inventory-gear-slot-last-row"), name + " must not carry a slot-level last-row class");

        string uss = File.ReadAllText("Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss");
        StringAssert.Contains(".il-native-inventory-gear-slot-row-end", uss);
        StringAssert.Contains(".il-native-inventory-gear-row--last", uss);
        Assert.IsFalse(uss.Contains(".il-native-inventory-gear-slot-last-row"), "slot-level last-row rule must be removed");
        // row-end must be declared after the slot rule so margin-right: 0 beats the slot margin shorthand.
        Assert.Greater(uss.IndexOf(".il-native-inventory-gear-slot-row-end {"), uss.IndexOf(".il-native-inventory-gear-slot {"));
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
        string adenaTextRule = uss.Split(".il-native-inventory-adena-text")[1].Split('}')[0];
        StringAssert.Contains("background-color: rgb(22, 22, 22)", adenaTextRule);
        StringAssert.Contains("border-width: 1px", adenaTextRule);
        StringAssert.Contains("border-color: rgb(59, 59, 59)", adenaTextRule);
        StringAssert.Contains("width: 16px", uss.Split(".il-native-inventory-weight-icon")[1].Split('}')[0]);
        string weightIconRule = uss.Split(".il-native-inventory-weight-icon")[1].Split('}')[0];
        StringAssert.Contains("height: 12px", weightIconRule);
        // NCInventoryWnd::OnPaint draws L2UI.WindowIcon.Weight 16x12 from the 16x16 texture (bottom 4 rows transparent).
        StringAssert.Contains("background-size: 16px 16px", weightIconRule);
        StringAssert.Contains("background-position: left top", weightIconRule);
        StringAssert.Contains("margin-left: 0", uss.Split(".il-native-inventory-weight-row")[1].Split('}')[0]);
        StringAssert.Contains("Inventory_Interlude_WindowIconWeight", uss.Split(".il-native-inventory-weight-icon")[1].Split('}')[0]);
        StringAssert.Contains("overflow: visible", uss.Split(".il-native-inventory-weight-row")[1].Split('}')[0]);
        StringAssert.Contains("width: 85px", uss.Split(".il-native-inventory-weight {")[1].Split('}')[0]);
        StringAssert.Contains("margin-left: 3px", uss.Split(".il-native-inventory-weight {")[1].Split('}')[0]);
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
            AssertBackLocal(back, root.Q("InvenWeightIcon"), 98f, 352f);
            Assert.AreEqual(16f, root.Q("InvenWeightIcon").worldBound.width, 1f, "L2UI.Weight icon width");
            Assert.AreEqual(12f, root.Q("InvenWeightIcon").worldBound.height, 1f, "L2UI.Weight icon height");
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
    public void Native_InventoryWnd_adena_text_uses_interlude_numeric_field_frame()
    {
        VisualElement root = LoadInventoryWnd();
        Label adena = root.Q<Label>("AdenaText");
        Assert.IsNotNull(adena);
        Assert.IsTrue(adena.ClassListContains("il-native-inventory-adena-text"));

        string uss = File.ReadAllText("Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss");
        string adenaRule = uss.Split(".il-native-inventory-adena-text")[1].Split('}')[0];
        StringAssert.Contains("background-color: rgb(22, 22, 22)", adenaRule);
        StringAssert.Contains("border-width: 1px", adenaRule);
        StringAssert.Contains("border-color: rgb(59, 59, 59)", adenaRule);
        // Same framed value chrome as il-native-inventory-weight-track and DealerWindow AdenaText.
        string weightTrackRule = uss.Split(".il-native-inventory-weight-track")[1].Split('}')[0];
        StringAssert.Contains("background-color: rgb(22, 22, 22)", weightTrackRule);
        StringAssert.Contains("border-color: rgb(59, 59, 59)", weightTrackRule);
    }

    [Test]
    public void Native_InventoryWnd_weight_icon_matches_original_WindowIcon_Weight()
    {
        const string pngPath = "Assets/Resources/Data/UI/Inventory/Inventory_Interlude_WindowIconWeight.png";
        Assert.IsTrue(File.Exists(pngPath), "missing " + pngPath);
        // The imported texture is not readable (isReadable: 0), so decode the raw PNG bytes instead.
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            Assert.IsTrue(tex.LoadImage(File.ReadAllBytes(pngPath)), "weight icon PNG must decode");
            Assert.AreEqual(16, tex.width, "L2UI.WindowIcon.Weight width");
            Assert.AreEqual(16, tex.height, "L2UI.WindowIcon.Weight height");
            // Texture2D rows start at the bottom: the bottom 4 rows of the 16x16 texture are transparent.
            for (int y = 0; y < 4; y++)
            for (int x = 0; x < tex.width; x++)
                Assert.AreEqual(0f, tex.GetPixel(x, y).a, 0.001f, "bottom row " + y + " x " + x + " must be transparent");

            bool hasVisiblePixel = false;
            for (int y = 4; y < tex.height && !hasVisiblePixel; y++)
            for (int x = 0; x < tex.width; x++)
                if (tex.GetPixel(x, y).a > 0f)
                {
                    hasVisiblePixel = true;
                    break;
                }
            Assert.IsTrue(hasVisiblePixel, "top 12 rows must contain the visible scales");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(tex);
        }

        string uss = File.ReadAllText("Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss");
        StringAssert.Contains("Inventory_Interlude_WindowIconWeight", uss.Split(".il-native-inventory-weight-icon")[1].Split('}')[0]);
        string uxml = File.ReadAllText(UxmlPath);
        Assert.IsFalse(uss.Contains("icon_df_common_weight"), "DF bag weight icon must not be used");
        Assert.IsFalse(uxml.Contains("icon_df_common_weight"), "DF bag weight icon must not be used");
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

    // ---- FIN-484 / #2872 regression: paperdoll grid must not depend on flex-wrap exact fit ----
    // PanelSettings Lineage2 uses ScaleWithScreenSize (1280x720); at 1920x1080 the panel scale is 1.5,
    // and pixel rounding turns the 5px slot gap into 8 device px (5.333pt), so 3 armor slots no longer
    // fit the 112px wrap container. Scales below cover 1.0 and the fractional scales seen in game.

    static readonly (string Name, float X, float Y)[] GearSlotExpected =
    {
        ("EquipItem_Hair", 14f, 16f), ("EquipItem_Head", 53f, 16f), ("EquipItem_Hair2", 92f, 16f),
        ("EquipItem_RHand", 14f, 54f), ("EquipItem_Chest", 53f, 54f), ("EquipItem_LHand", 92f, 54f),
        ("EquipItem_Gloves", 14f, 92f), ("EquipItem_Legs", 53f, 92f), ("EquipItem_Feet", 92f, 92f),
        ("EquipItem_Underwear", 137f, 16f), ("EquipItem_Neck", 176f, 16f),
        ("EquipItem_REar", 137f, 54f), ("EquipItem_LEar", 176f, 54f),
        ("EquipItem_RFinger", 137f, 92f), ("EquipItem_LFinger", 176f, 92f),
    };

    static readonly string[][] ArmorRows =
    {
        new[] { "EquipItem_Hair", "EquipItem_Head", "EquipItem_Hair2" },
        new[] { "EquipItem_RHand", "EquipItem_Chest", "EquipItem_LHand" },
        new[] { "EquipItem_Gloves", "EquipItem_Legs", "EquipItem_Feet" },
    };

    static readonly string[][] JewelRows =
    {
        new[] { "EquipItem_Underwear", "EquipItem_Neck" },
        new[] { "EquipItem_REar", "EquipItem_LEar" },
        new[] { "EquipItem_RFinger", "EquipItem_LFinger" },
    };

    static readonly float[] RowYs = { 16f, 54f, 92f };

    static void SetPanelScale(IPanel panel, float scale)
    {
        System.Reflection.PropertyInfo prop = panel.GetType().GetProperty("scale",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
        Assert.IsNotNull(prop, "UI Toolkit panel scale property not found");
        prop.SetValue(panel, scale);
        Assert.AreEqual(scale, panel.scaledPixelsPerPoint, 0.001f, "panel scale applied");
    }

    static float BackLocalY(VisualElement back, VisualElement e) => e.worldBound.yMin - back.worldBound.yMin;
    static float BackLocalX(VisualElement back, VisualElement e) => e.worldBound.xMin - back.worldBound.xMin;

    static string DescribeGear(VisualElement root, VisualElement back)
    {
        return string.Join("; ", EquipItemNames.Select(n =>
        {
            VisualElement e = root.Q(n);
            return n + "=(" + BackLocalX(back, e).ToString("F2") + "," + BackLocalY(back, e).ToString("F2") + ")";
        }));
    }

    static void AssertPaperdollFrame(VisualElement root, VisualElement back, string context)
    {
        VisualElement paperdoll = root.Q("Paperdoll");
        Assert.AreEqual(126f, paperdoll.worldBound.height, 1f, context + " paperdoll height " + DescribeGear(root, back));

        VisualElement tabHeaders = root.Q("InventoryTab").Q("tab-headers");
        Assert.AreEqual(139f, BackLocalY(back, tabHeaders), 1f, context + " tab-headers y");

        VisualElement bag = root.Q("BagHost");
        Assert.AreEqual(168f, BackLocalY(back, bag), 1f, context + " BagHost y");

        ScrollView scroll = root.Q("InventoryItem").Q<ScrollView>("ScrollView");
        Assert.IsNotNull(scroll, "InventoryItem ScrollView");
        Assert.AreEqual(139f, scroll.worldBound.height, 1.5f, context + " item ScrollView height must span the bag, not one row");

        VisualElement footer = root.Q("FooterRow");
        float footerBottom = footer.worldBound.yMax - back.worldBound.yMin;
        Assert.LessOrEqual(footerBottom, 380f + 1f, context + " footer bottom must stay inside BackTexture");
        Assert.Greater(footer.worldBound.height, 1f, context + " footer laid out");
    }

    [Test]
    public void Native_InventoryWnd_paperdoll_grid_holds_at_panel_scale(
        [Values(1f, 1.25f, 1.5f, 1.75f, 2f)] float scale)
    {
        VisualElement root = BuildRuntimeLikeInventoryWndForMeasure(scale, extraGearSlotMarginLeft: 0f);
        try
        {
            VisualElement back = root.Q("BackTexture");
            ForceLayout(root);
            string context = "scale " + scale.ToString("F3");
            foreach (var expected in GearSlotExpected)
            {
                VisualElement slot = root.Q(expected.Name);
                Assert.IsNotNull(slot, context + " missing " + expected.Name);
                Assert.AreEqual(expected.X, BackLocalX(back, slot), 1f, context + " " + expected.Name + " x");
                Assert.AreEqual(expected.Y, BackLocalY(back, slot), 1f, context + " " + expected.Name + " y");
            }
            AssertPaperdollFrame(root, back, context);
        }
        finally
        {
            TearDownMeasureHost(root);
        }
    }

    [Test]
    public void Native_InventoryWnd_paperdoll_grid_survives_extra_gear_slot_margin_left(
        [Values(1f, 1.5f)] float scale)
    {
        VisualElement root = BuildRuntimeLikeInventoryWndForMeasure(scale, extraGearSlotMarginLeft: 1f);
        try
        {
            VisualElement back = root.Q("BackTexture");
            ForceLayout(root);
            string context = "scale " + scale.ToString("F3") + " + margin-left 1px";
            AssertRowsShareY(root, back, ArmorRows, 3, context + " armor");
            AssertRowsShareY(root, back, JewelRows, 2, context + " jewels");
            AssertPaperdollFrame(root, back, context);
        }
        finally
        {
            TearDownMeasureHost(root);
        }
    }

    [Test]
    public void Native_InventoryWnd_paperdoll_rows_do_not_wrap_at_fractional_scale_1_3333()
    {
        const float scale = 1.3333f;
        VisualElement root = BuildRuntimeLikeInventoryWndForMeasure(scale, extraGearSlotMarginLeft: 0f);
        try
        {
            VisualElement back = root.Q("BackTexture");
            ForceLayout(root);
            string context = "scale " + scale.ToString("F4");
            AssertRowsShareY(root, back, ArmorRows, 3, context + " armor", tolerance: 2f);
            AssertRowsShareY(root, back, JewelRows, 2, context + " jewels", tolerance: 2f);
        }
        finally
        {
            TearDownMeasureHost(root);
        }
    }

    static void AssertRowsShareY(VisualElement root, VisualElement back, string[][] rows, int perRow, string context, float tolerance = 1f)
    {
        for (int r = 0; r < rows.Length; r++)
        {
            Assert.AreEqual(perRow, rows[r].Length);
            float prevX = float.NegativeInfinity;
            foreach (string name in rows[r])
            {
                VisualElement slot = root.Q(name);
                Assert.AreEqual(RowYs[r], BackLocalY(back, slot), tolerance,
                    context + " " + name + " must stay on row " + (r + 1) + " y=" + RowYs[r] + " " + DescribeGear(root, back));
                float x = BackLocalX(back, slot);
                Assert.Greater(x, prevX, context + " " + name + " must stay right of the previous slot in its row " + DescribeGear(root, back));
                prevX = x;
            }
        }
    }

    /// <summary>
    /// Measure tree built the way InventoryWindow builds it at runtime: runtime theme from the Lineage2
    /// PanelSettings, shared title bar + outer border, Item/Quest tab headers, tab pages, and 81 bag slots
    /// instantiated through L2SlotGridLayout.InstantiateSlot.
    /// </summary>
    static VisualElement BuildRuntimeLikeInventoryWndForMeasure(float scale, float extraGearSlotMarginLeft)
    {
        StyleSheet sheet = Resources.Load<StyleSheet>("Data/UI/_Elements/L2StyleSheet");
        Assert.IsNotNull(sheet, "L2StyleSheet.uss");
        ThemeStyleSheet theme = Resources.Load<ThemeStyleSheet>("Unity/UI Toolkit/UnityThemes/UnityDefaultRuntimeTheme");
        Assert.IsNotNull(theme, "UnityDefaultRuntimeTheme (Lineage2 PanelSettings theme)");

        VisualElement root = LoadInventoryWnd();
        root.style.position = Position.Absolute;
        root.style.left = 0;
        root.style.top = 0;
        root.style.right = StyleKeyword.Undefined;
        root.style.translate = new StyleTranslate(new Translate(0, 0));
        root.styleSheets.Add(sheet);

        InterludeWindowTitleChrome.EnsureTitleBar(root, string.Empty, absolutePositioned: false);
        InterludeWindowTitleChrome.ApplyOuterBorderOverlay(root);

        VisualTreeAsset tabTemplate = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/Inventory/InventoryTab");
        VisualTreeAsset bagSlotTemplate = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/Inventory/InventoryBagSlot");
        VisualTreeAsset headerTemplate = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/Inventory/InventoryTabHeader");
        Assert.IsNotNull(tabTemplate);
        Assert.IsNotNull(bagSlotTemplate);
        Assert.IsNotNull(headerTemplate);

        VisualElement headerHost = root.Q("tab-headers");
        foreach (string headerName in new[] { "Items", "Quest" })
        {
            VisualElement header = headerTemplate.Instantiate()[0];
            header.name = headerName;
            headerHost.Add(header);
        }

        VisualElement inventoryItem = InstantiateInventoryTabPage(tabTemplate, "InventoryItem", hidden: false);
        VisualElement questItem = InstantiateInventoryTabPage(tabTemplate, "QuestItem", hidden: true);
        root.Q("tab-content-container").Add(inventoryItem);
        root.Q("tab-content-container").Add(questItem);

        VisualElement content = inventoryItem.Q("Content");
        for (int i = 0; i < 81; i++)
            L2SlotGridLayout.InstantiateSlot(bagSlotTemplate, content);

        if (extraGearSlotMarginLeft > 0f)
        {
            foreach (string name in EquipItemNames)
                root.Q(name).style.marginLeft = extraGearSlotMarginLeft;
        }

        DisposeMeasurePanel();
        System.Type panelType = typeof(IPanel).Assembly.GetType("UnityEngine.UIElements.Panel");
        Assert.IsNotNull(panelType, "UI Toolkit Panel type not found");
        System.Reflection.MethodInfo createEditorPanel = panelType.GetMethod(
            "CreateEditorPanel",
            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
        Assert.IsNotNull(createEditorPanel, "UI Toolkit Panel.CreateEditorPanel not found");
        s_measureOwner = ScriptableObject.CreateInstance<PanelSettings>();
        s_measurePanel = (IPanel)createEditorPanel.Invoke(null, new object[] { s_measureOwner });
        SetPanelScale(s_measurePanel, scale);
        VisualElement panelRoot = s_measurePanel.visualTree;
        panelRoot.style.width = 1280;
        panelRoot.style.height = 720;
        panelRoot.styleSheets.Add(theme);
        panelRoot.styleSheets.Add(sheet);
        panelRoot.Add(root);
        return root;
    }
}
