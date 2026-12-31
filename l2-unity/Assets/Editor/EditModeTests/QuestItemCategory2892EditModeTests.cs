using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

/// <summary>
/// #2892 — quest items (Darin's Letter, 687) arrived with Kind = "quest" but the client mapped every
/// non-weapon/armor kind to ItemCategory.Item, so they landed in the Item tab instead of the Quest tab.
/// </summary>
public sealed class QuestItemCategory2892EditModeTests
{
    const int DarinsLetterId = 687;
    const int HealingPotionId = 1061;
    const BindingFlags AnyStatic = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    readonly List<GameObject> _spawned = new List<GameObject>();

    [TearDown]
    public void TearDown()
    {
        foreach (GameObject go in _spawned)
            if (go != null)
                UnityEngine.Object.DestroyImmediate(go);
        _spawned.Clear();
    }

    static CharacterInventory.Row Row(int objectId, int itemId, string kind)
    {
        return new CharacterInventory.Row
        {
            ObjectId = objectId,
            ItemId = itemId,
            Count = 1,
            EnchantLevel = 0,
            EquippedSlot = -1,
            BodySlot = "none",
            Kind = kind
        };
    }

    static ItemInstance Map(int itemId, string kind)
    {
        return NetGearSession.ToItemInstance(Row(1000 + itemId, itemId, kind), 0);
    }

    [TestCase("quest")]
    [TestCase("Quest")]
    [TestCase("QUEST")]
    public void Kind_quest_maps_to_ItemCategory_Quest(string kind)
    {
        Assert.AreEqual(ItemCategory.Quest, Map(DarinsLetterId, kind).Category);
    }

    [Test]
    public void Other_kinds_keep_their_categories()
    {
        Assert.AreEqual(ItemCategory.Item, Map(HealingPotionId, "etc").Category);
        // Empty Kind is a malformed inventory row: category falls back to Item but must log fail-loud.
        LogAssert.Expect(
            LogType.Error,
            new System.Text.RegularExpressions.Regex(
                "\\[CategoryFromZone\\].*itemId=" + HealingPotionId + ".*missing Kind"));
        Assert.AreEqual(ItemCategory.Item, Map(HealingPotionId, "").Category);
        Assert.AreEqual(ItemCategory.Adena, Map(57, "etc").Category);
    }

    [Test]
    public void Quest_items_appear_only_in_the_Quest_tab_and_not_in_the_Item_tab()
    {
        var go = new GameObject("inventory-2892");
        _spawned.Add(go);
        PlayerInventory inventory = go.AddComponent<PlayerInventory>();

        var rows = new List<CharacterInventory.Row>
        {
            Row(5001, HealingPotionId, "etc"),
            Row(5002, DarinsLetterId, "quest"),
            Row(5003, 688, "quest"),
        };

        LogAssert.ignoreFailingMessages = true;
        try
        {
            inventory.ReplaceFromServer(rows, 1);
        }
        finally
        {
            LogAssert.ignoreFailingMessages = false;
        }

        List<ItemInstance> bag = inventory.GetPlayerInvetoryToList();
        Assert.AreEqual(3, bag.Count, "all rows must be in the bag model");

        MethodInfo filterOutQuest = typeof(InventoryWindow).GetMethod("FilterOutQuestItems", AnyStatic);
        Assert.IsNotNull(filterOutQuest, "InventoryWindow.FilterOutQuestItems (Item tab filter) is missing");
        var itemTab = (List<ItemInstance>)filterOutQuest.Invoke(null, new object[] { bag });

        // Quest tab: prefab UI.prefab _tabs[1] "Quest" has _filteredCategories: 03 == ItemCategory.Quest.
        List<ItemInstance> questTab = inventory.FilterInventory(new List<ItemCategory> { ItemCategory.Quest });

        CollectionAssert.AreEquivalent(new[] { HealingPotionId }, itemTab.ConvertAll(i => i.ItemId),
            "Item tab must not list quest items");
        CollectionAssert.AreEquivalent(new[] { DarinsLetterId, 688 }, questTab.ConvertAll(i => i.ItemId),
            "Quest tab must list exactly the quest items");
    }

    [Test]
    public void Quest_category_round_trips_back_to_kind_quest()
    {
        MethodInfo kindFromCategory = typeof(PlayerInventory).GetMethod("KindFromCategory", AnyStatic);
        Assert.IsNotNull(kindFromCategory);
        Assert.AreEqual("quest", kindFromCategory.Invoke(null, new object[] { ItemCategory.Quest }));
        Assert.AreEqual("etc", kindFromCategory.Invoke(null, new object[] { ItemCategory.Item }));

        string kind = (string)kindFromCategory.Invoke(null, new object[] { Map(DarinsLetterId, "quest").Category });
        Assert.AreEqual(ItemCategory.Quest, Map(DarinsLetterId, kind).Category);
    }

    [Test]
    public void Quest_item_name_resolves_like_a_regular_etc_item()
    {
        var itemNames = new ItemNameTable();
        itemNames.Initialize();
        TablePacketServices.Bind(itemNames: itemNames);

        string questName = Map(DarinsLetterId, "quest").GetName();
        Assert.IsFalse(string.IsNullOrEmpty(questName), "quest item name must not be empty");
        Assert.AreEqual(Map(DarinsLetterId, "etc").GetName(), questName);
    }

    static void SetField(object target, string name, object value)
    {
        FieldInfo field = target.GetType().GetField(name, AnyInstance);
        Assert.IsNotNull(field, target.GetType().Name + "." + name + " is missing");
        field.SetValue(target, value);
    }

    static object Invoke(object target, string name, params object[] args)
    {
        MethodInfo method = target.GetType().GetMethod(name, AnyInstance);
        Assert.IsNotNull(method, target.GetType().Name + "." + name + " is missing");
        return method.Invoke(target, args);
    }

    [Test]
    public void Quest_item_tooltip_uses_the_same_container_as_a_regular_etc_item()
    {
        VisualTreeAsset accessories = Resources.Load<VisualTreeAsset>("Data/UI/_Elements/Game/ToolTips/ToolTipAccessories");
        Assert.IsNotNull(accessories, "ToolTipAccessories template is missing");

        var go = new GameObject("tooltip-2892");
        _spawned.Add(go);
        ToolTipSimple tooltip = go.AddComponent<ToolTipSimple>();
        SetField(tooltip, "_content", new VisualElement());
        SetField(tooltip, "_windowTemplateAcccesories", accessories);

        ItemInstance quest = Map(DarinsLetterId, "quest");
        ItemInstance etc = Map(HealingPotionId, "etc");

        object questInventory = Invoke(tooltip, "GetInventoryContainer", quest);
        object etcInventory = Invoke(tooltip, "GetInventoryContainer", etc);
        Assert.IsNotNull(questInventory, "quest item must get an inventory tooltip container");
        Assert.AreEqual(etcInventory.GetType(), questInventory.GetType());

        Assert.IsNotNull(Invoke(tooltip, "GetContainer", quest), "quest item must get a tooltip container");

        var multiSell = new MultiSellToolTips(new TooltipDataProvider());
        multiSell.SetTemplate(null, accessories, null, null);
        Assert.IsNotNull(multiSell.GetContainer(quest), "quest item must get a multisell tooltip container");
    }
}
