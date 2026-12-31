using System;
using System.Collections.Generic;
using Fineage.Net.Contract;
using UnityEngine;

public static partial class NetGearSession
{
    static void NormalizeEquippedIdentity(ref ItemCategory category, ref ItemSlot slot)
    {
        if (slot != ItemSlot.lhand_shield)
            return;
        slot = ItemSlot.lhand;
        category = ItemCategory.ShieldArmor;
    }

    static bool IsJewelItemSlot(ItemSlot slot)
    {
        switch (slot)
        {
            case ItemSlot.neck:
            case ItemSlot.lear:
            case ItemSlot.rear:
            case ItemSlot.lfinger:
            case ItemSlot.rfinger:
                return true;
            default:
                return false;
        }
    }

    static ItemCategory CategoryFromZone(NetItemEntry row) =>
        CategoryFromZone(row, logInvalidKind: true);

    static ItemCategory CategoryFromZone(NetItemEntry row, bool logInvalidKind)
    {
        if (row.ItemId == 57)
            return ItemCategory.Adena;
        if (IsJewelBody(row.BodySlot))
            return ItemCategory.Jewel;
        string kind = row.Kind ?? "";
        if (kind.Length == 0 || kind == "etc")
            return ItemCategory.Item;
        if (kind == "weapon")
            return ItemCategory.Weapon;
        if (kind == "armor")
            return ItemCategory.ShieldArmor;
        // Backend ProtocolKind sends "quest" for quest-flagged etc items (Interlude type2 03-questitem).
        if (string.Equals(kind, "quest", StringComparison.OrdinalIgnoreCase))
            return ItemCategory.Quest;
        if (logInvalidKind)
        {
            if (string.IsNullOrEmpty(kind))
            {
                Debug.LogError(
                    "[CategoryFromZone] itemId=" + row.ItemId + " objectId=" + row.ObjectId +
                    " missing Kind; fix the server ProtocolKind for this row.");
            }
            else
            {
                Debug.LogError(
                    "[CategoryFromZone] itemId=" + row.ItemId + " objectId=" + row.ObjectId +
                    " unrecognized Kind=\"" + kind + "\"; fix the server ProtocolKind for this row.");
            }
        }
        return ItemCategory.Item;
    }

    /// <summary>True when <see cref="CategoryFromZone"/> accepts the row's Kind (or jewel/adena rules).</summary>
    public static bool TryGetCategoryFromZone(CharacterInventory.Row row, out ItemCategory category)
    {
        var entry = new NetItemEntry
        {
            ObjectId = row.ObjectId,
            ItemId = row.ItemId,
            BodySlot = row.BodySlot ?? "",
            Kind = row.Kind ?? ""
        };
        if (row.ItemId == 57)
        {
            category = ItemCategory.Adena;
            return true;
        }
        if (IsJewelBody(entry.BodySlot))
        {
            category = ItemCategory.Jewel;
            return true;
        }
        string kind = entry.Kind ?? "";
        if (string.IsNullOrEmpty(kind))
        {
            category = ItemCategory.Item;
            return false;
        }
        if (kind == "weapon" || kind == "armor" || kind == "etc"
            || string.Equals(kind, "quest", StringComparison.OrdinalIgnoreCase))
        {
            category = CategoryFromZone(entry, logInvalidKind: false);
            return true;
        }
        category = ItemCategory.Item;
        return false;
    }

    static ItemSlot SlotFromBodyToken(string bodySlot)
    {
        if (string.IsNullOrEmpty(bodySlot) || bodySlot == "none")
            return ItemSlot.none;
        switch (bodySlot)
        {
            case "neck":
                return ItemSlot.neck;
            case "head":
                return ItemSlot.head;
            case "lhand":
                return ItemSlot.lhand;
            case "lhand_shield":
                return ItemSlot.lhand_shield;
            case "gloves":
                return ItemSlot.gloves;
            case "chest":
                return ItemSlot.chest;
            case "rhand":
                return ItemSlot.rhand;
            case "lear":
                return ItemSlot.lear;
            case "feet":
                return ItemSlot.feet;
            case "legs":
                return ItemSlot.legs;
            case "lrhand":
                return ItemSlot.lrhand;
            case "fullarmor":
                return ItemSlot.fullarmor;
            case "rear":
                return ItemSlot.rear;
            case "lfinger":
                return ItemSlot.lfinger;
            case "rfinger":
                return ItemSlot.rfinger;
            case "underwear":
                return ItemSlot.underwear;
            case "both_ears":
                return ItemSlot.lear;
            case "both_fingers":
                return ItemSlot.lfinger;
            case "hair":
                return ItemSlot.hat1;
            case "hairall":
            case "dhair":
                return ItemSlot.hairall;
            case "hair2":
            case "face":
                return ItemSlot.hat2;
            case "alldress":
                return ItemSlot.chest;
            default:
                return ItemSlot.none;
        }
    }

    static bool IsJewelBody(string bodySlot)
    {
        switch (bodySlot)
        {
            case "neck":
            case "lear":
            case "rear":
            case "both_ears":
            case "lfinger":
            case "rfinger":
            case "both_fingers":
                return true;
            default:
                return false;
        }
    }

    static void ApplyUserPaperdoll(PlayerAppearance appearance, NetPaperdollSlot[] slots) =>
        NetPaperdollApply.ApplyUserPaperdoll(appearance, slots);
}
