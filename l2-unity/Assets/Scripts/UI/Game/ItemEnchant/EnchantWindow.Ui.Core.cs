using System.Collections.Generic;
using UnityEngine;

public partial class EnchantWindow : L2PopupWindow
{
    private void OnDestroy()
    {
        StopEnchantAnim();
        _instance = null;
    }

    private void ClearGrid()
    {
        _selectedSlotIndex = -1;
        _selectItem = null;
        for (int i = 0; i < _slots.Count; i++)
        {
            _slots[i].UnSelectSlot();
            _slots[i].AssignEmpty();
        }
    }

    private void PopulateEnchantableItems(ItemInstance scroll)
    {
        ClearGrid();
        if (scroll == null || _slots.Count == 0)
            return;

        PlayerInventory inventory = InventoryPacketServices.Inventory;
        if (inventory == null)
            return;

        string scrollEtcType = GetScrollEtcType(scroll);
        ItemGrade scrollGrade = GetSafeGrade(scroll);

        var candidates = new List<ItemInstance>();
        var seenObjectIds = new HashSet<int>();

        CollectCandidates(inventory.GetPlayerInvetoryToList(), scroll.ObjectId, scrollEtcType, scrollGrade, candidates, seenObjectIds);
        CollectCandidates(inventory.GetPlayerEquipToList(), scroll.ObjectId, scrollEtcType, scrollGrade, candidates, seenObjectIds);

        int count = Mathf.Min(candidates.Count, _slots.Count);
        for (int i = 0; i < count; i++)
            _slots[i].AssignItem(candidates[i]);
    }

    private static void CollectCandidates(
        List<ItemInstance> source,
        int scrollObjectId,
        string scrollEtcType,
        ItemGrade scrollGrade,
        List<ItemInstance> output,
        HashSet<int> seenObjectIds)
    {
        if (source == null)
            return;

        for (int i = 0; i < source.Count; i++)
        {
            ItemInstance item = source[i];
            if (item == null || item.ObjectId <= 0 || item.ObjectId == scrollObjectId)
                continue;
            if (!seenObjectIds.Add(item.ObjectId))
                continue;

            bool isWeapon = item.Category == ItemCategory.Weapon;
            bool isArmorOrJewel = item.Category == ItemCategory.ShieldArmor || item.Category == ItemCategory.Jewel;
            if (!isWeapon && !isArmorOrJewel)
                continue;

            if (!string.IsNullOrEmpty(scrollEtcType)
                && !InterludeItemEnchantWnd.MatchesScrollType(scrollEtcType, isWeapon, isArmorOrJewel))
                continue;

            if (scrollGrade != ItemGrade.none && GetSafeGrade(item) != scrollGrade)
                continue;

            output.Add(item);
        }
    }

    private static string GetScrollEtcType(ItemInstance scroll)
    {
        EtcItem etc = scroll != null ? scroll.ItemData as EtcItem : null;
        return etc != null && etc.EtcItemgrp != null ? etc.EtcItemgrp.EtcItemType : null;
    }

    private static ItemGrade GetSafeGrade(ItemInstance item)
    {
        if (item == null || item.ItemData == null || item.ItemData.Itemgrp == null)
            return ItemGrade.none;
        return item.GetItemGrade();
    }
}
