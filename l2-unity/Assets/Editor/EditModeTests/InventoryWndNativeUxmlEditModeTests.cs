using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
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
    public void Native_InventoryWnd_paperdoll_bind_map_uses_xdat_equip_names()
    {
        string bind = File.ReadAllText(GearBindPath);
        foreach (string name in EquipItemNames)
            StringAssert.Contains("\"" + name + "\"", bind);
        Assert.IsFalse(bind.Contains("\"Hat1\""), "legacy Hat1 bind name must be gone");
        Assert.IsFalse(bind.Contains("\"Torso\""), "legacy Torso bind name must be gone");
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

        string bagSlotUxml = File.ReadAllText("Assets/Resources/Data/UI/_Elements/Game/Inventory/InventoryBagSlot.uxml");
        Assert.IsFalse(bagSlotUxml.Contains("style=\""));

        string uss = File.ReadAllText("Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss");
        StringAssert.Contains(".il-native-inventory-bag-slot", uss);
        StringAssert.Contains("width: 37px", uss.Split(".il-native-inventory-bag-slot")[1].Split('}')[0]);
        StringAssert.Contains("height: 35px", uss.Split(".il-native-inventory-bag-slot")[1].Split('}')[0]);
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
        // Footer origin y=331: adena icon y=355 → +24, weight y=372 → +41 from footer row (margin-top 24 on stats block)
        StringAssert.Contains(".il-native-inventory-footer-stats", uss);
        StringAssert.Contains("margin-top: 24px", uss.Split(".il-native-inventory-footer-stats")[1].Split('}')[0]);
        StringAssert.Contains("margin-left: 98px", uss.Split(".il-native-inventory-footer-stats")[1].Split('}')[0]);
        StringAssert.Contains("width: 16px", uss.Split(".il-native-inventory-adena-icon")[1].Split('}')[0]);
        StringAssert.Contains("height: 12px", uss.Split(".il-native-inventory-adena-icon")[1].Split('}')[0]);
        StringAssert.Contains("width: 85px", uss.Split(".il-native-inventory-weight")[1].Split('}')[0]);
        StringAssert.Contains("margin-right: 14px", uss.Split(".il-native-inventory-trash-btn")[1].Split('}')[0]);
        StringAssert.Contains("margin-top: 13px", uss.Split(".il-native-inventory-tab-row")[1].Split('}')[0]);
        StringAssert.Contains("padding-left: 12px", uss.Split(".il-native-inventory-tab-row")[1].Split('}')[0]);
    }

    [Test]
    public void Native_InventoryWnd_paperdoll_last_row_has_zero_bottom_margin_in_uss()
    {
        string uss = File.ReadAllText("Assets/Resources/Data/UI/_Elements/L2StyleSheet.uss");
        StringAssert.Contains(".il-native-inventory-armor .il-native-inventory-gear-slot:nth-child(n+7)", uss);
        StringAssert.Contains("margin-bottom: 0", uss.Split("nth-child(n+7)")[1].Split('}')[0]);
    }

    [Test]
    public void Removed_inventory_chrome_templates_are_not_referenced_in_repo()
    {
        string assetsRoot = Application.dataPath;
        var offenders = new List<string>();
        foreach (string path in Directory.EnumerateFiles(assetsRoot, "*.*", SearchOption.AllDirectories))
        {
            if (path.Contains("/Library/"))
                continue;
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext is not (".cs" or ".uxml" or ".uss" or ".md" or ".json" or ".py" or ".sh" or ".yml"))
                continue;
            string text;
            try
            {
                text = File.ReadAllText(path);
            }
            catch
            {
                continue;
            }

            if (text.Contains("WindowTemplateInventoryInterlude"))
                offenders.Add(path);
            if (text.Contains("Template/InventorySlot.uxml"))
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
}