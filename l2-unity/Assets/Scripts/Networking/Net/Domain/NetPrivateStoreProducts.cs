using System.Collections.Generic;
using Fineage.Net.Contract;
using UnityEngine;

/// <summary>Builds <see cref="Product"/> lists for private-store dealer flows.</summary>
public static class NetPrivateStoreProducts
{
    public static List<Product> FromSellList(NetPrivateStoreSellList list)
    {
        var products = new List<Product>();
        if (list.Items == null)
            return products;

        for (int i = 0; i < list.Items.Length; i++)
        {
            NetPrivateStoreSellRow row = list.Items[i];
            if (row.ItemId <= 0)
            {
                Debug.LogError(
                    "[PrivateStore] sell list row " + i + " on storeObjectId=" + list.StoreObjectId + " has itemId="
                    + row.ItemId);
                continue;
            }

            int count = row.Count < 1 ? 1 : (int)System.Math.Min(row.Count, int.MaxValue);
            int type2 = Type2FromItemId(row.ItemId);
            products.Add(new Product(
                0,
                row.InventoryObjectId,
                count,
                type2,
                0,
                0,
                row.EnchantLevel,
                (int)System.Math.Min(row.Price, int.MaxValue),
                row.ItemId));
        }

        return products;
    }

    public static List<Product> FromLocalInventory()
    {
        var products = new List<Product>();
        PlayerInventory inventory = InventoryPacketServices.Inventory;
        if (inventory == null)
        {
            Debug.LogError("[PrivateStore] PlayerInventory is not bound; cannot open sell-to-buy-store.");
            return products;
        }

        List<ItemInstance> bag = inventory.GetPlayerInvetoryToList();
        for (int i = 0; i < bag.Count; i++)
        {
            ItemInstance row = bag[i];
            if (row == null || row.Equipped)
                continue;

            int type2 = ItemsType.ParceCategory(row.Category);
            products.Add(new Product(
                0,
                row.ObjectId,
                row.Count,
                type2,
                0,
                0,
                row.EnchantLevel,
                0,
                row.ItemId));
        }

        return products;
    }

    static int Type2FromItemId(int itemId)
    {
        if (itemId == 57)
            return (int)EnumType2.TYPE2_MONEY;

        WeapongrpTable weapons = TablePacketServices.WeaponGrps;
        if (weapons != null && weapons.GetWeapon(itemId) != null)
            return (int)EnumType2.TYPE2_WEAPON;

        ArmorgrpTable armors = TablePacketServices.ArmorGrps;
        Armorgrp armor = armors != null ? armors.GetArmor(itemId) : null;
        if (armor != null)
        {
            if (armor.BodyPart == ItemSlot.neck
                || armor.BodyPart == ItemSlot.lear
                || armor.BodyPart == ItemSlot.rear
                || armor.BodyPart == ItemSlot.lfinger
                || armor.BodyPart == ItemSlot.rfinger)
                return (int)EnumType2.TYPE2_ACCESSORY;
            return (int)EnumType2.TYPE2_SHIELD_ARMOR;
        }

        return (int)EnumType2.TYPE2_OTHER;
    }
}