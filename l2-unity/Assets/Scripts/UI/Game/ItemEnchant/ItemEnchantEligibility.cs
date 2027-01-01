using System;
using System.Text;
using UnityEngine;

/// <summary>
/// Shared Interlude ItemEnchantWnd target rules (retail client grid scan + aCis Interlude C6 exclusions).
/// </summary>
public static class ItemEnchantEligibility
{
    public enum GridRejection
    {
        None = 0,
        WrongCategory = 1,
        NoGrade = 2,
        WrongGrade = 3,
        Excluded = 4,
        BadKind = 5,
        MissingItemData = 6,
        ScrollSelf = 7,
        Duplicate = 8
    }

    public struct ScanCounters
    {
        public int WrongCategory;
        public int NoGrade;
        public int WrongGrade;
        public int Excluded;
        public int BadKind;
        public int MissingItemData;
        public int RejectedDuplicate;
        public int Accepted;

        public void Record(GridRejection reason)
        {
            switch (reason)
            {
                case GridRejection.WrongCategory: WrongCategory++; break;
                case GridRejection.NoGrade: NoGrade++; break;
                case GridRejection.WrongGrade: WrongGrade++; break;
                case GridRejection.Excluded: Excluded++; break;
                case GridRejection.BadKind: BadKind++; break;
                case GridRejection.MissingItemData: MissingItemData++; break;
                case GridRejection.Duplicate: RejectedDuplicate++; break;
            }
        }
    }

    /// <summary>Hero Infinity weapons and Wings of Destiny Circlet (6842).</summary>
    public const int HeroWeaponIdMin = 6611;
    public const int HeroWeaponIdMax = 6621;
    public const int HeroCircletItemId = 6842;

    /// <summary>Traveler / apprentice weapons (non-enchantable on aCis Interlude).</summary>
    public const int TravelerWeaponIdMin = 7816;
    public const int TravelerWeaponIdMax = 7831;

    public static bool TryAcceptForEnchantGrid(
        CharacterInventory.Row row,
        ItemInstance item,
        string scrollEtcType,
        ItemGrade scrollGrade,
        int scrollObjectId,
        out GridRejection rejection,
        out string rejectionDetail)
    {
        rejection = GridRejection.None;
        rejectionDetail = null;

        if (item == null || item.ItemData == null)
        {
            rejection = GridRejection.MissingItemData;
            rejectionDetail = "missing ItemData";
            return false;
        }

        if (item.ObjectId <= 0 || item.ObjectId == scrollObjectId)
        {
            rejection = GridRejection.ScrollSelf;
            rejectionDetail = "scroll or invalid objectId";
            return false;
        }

        if (!NetGearSession.TryGetCategoryFromZone(row, out ItemCategory category))
        {
            Debug.LogError(
                "[ItemEnchantWnd] Eligible-item scan: invalid Kind for objectId=" + item.ObjectId +
                " itemId=" + item.ItemId + " Kind=\"" + (row.Kind ?? "") + "\".");
            rejection = GridRejection.BadKind;
            rejectionDetail = "Kind=\"" + (row.Kind ?? "") + "\"";
            return false;
        }

        if (TryGetEnchantExclusion(item.ItemId, item, item.ItemData, out string exclusion))
        {
            rejection = GridRejection.Excluded;
            rejectionDetail = exclusion;
            return false;
        }

        ItemGrade itemGrade = item.GetItemGrade();
        if (itemGrade == ItemGrade.none)
        {
            rejection = GridRejection.NoGrade;
            rejectionDetail = "crystalGrade=none";
            return false;
        }

        if (!ItemEnchantSessionState.IsScrollEligibleForItem(
                scrollEtcType, scrollGrade, category, itemGrade, scrollObjectId, item.ObjectId))
        {
            if (scrollGrade != ItemGrade.none && itemGrade != scrollGrade)
            {
                rejection = GridRejection.WrongGrade;
                rejectionDetail = "scrollGrade=" + scrollGrade + " itemGrade=" + itemGrade;
            }
            else
            {
                rejection = GridRejection.WrongCategory;
                rejectionDetail = "category=" + category + " scrollEtcType=" + scrollEtcType;
            }
            return false;
        }

        return true;
    }

    /// <summary>aCis Interlude C6 <c>isEnchantable</c> exclusions for grid population.</summary>
    public static bool TryGetEnchantExclusion(int itemId, ItemInstance item, AbstractItem itemData, out string reason)
    {
        reason = null;
        if (itemId == HeroCircletItemId)
        {
            reason = "hero_circlet_6842";
            return true;
        }

        if (itemId >= HeroWeaponIdMin && itemId <= HeroWeaponIdMax)
        {
            reason = "hero_weapon_" + itemId;
            return true;
        }

        if (itemData is Weapon weapon && weapon.Weapongrp != null && weapon.Weapongrp.IsHeroWeapon)
        {
            reason = "hero_weapon_is_hero";
            return true;
        }

        if (itemId >= TravelerWeaponIdMin && itemId <= TravelerWeaponIdMax)
        {
            reason = "traveler_weapon_" + itemId;
            return true;
        }

        if (IsFishingRodWeapon(itemId, item))
        {
            reason = "fishing_rod";
            return true;
        }

        if (itemData is EtcItem)
        {
            reason = "etc_item";
            return true;
        }

        if (IsShadowItem(itemId, item))
        {
            reason = "shadow_item";
            return true;
        }

        return false;
    }

    static bool IsFishingRodWeapon(int itemId, ItemInstance item)
    {
        if (item?.ItemData is Weapon weapon && weapon.Weapongrp != null)
        {
            string model = weapon.Weapongrp.Model ?? "";
            if (model.IndexOf("fishing_rod", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        }

        return itemId == 7560 || (itemId >= 6529 && itemId <= 6534);
    }

    static bool IsShadowItem(int itemId, ItemInstance item)
    {
        string name = item.GetName();
        if (!string.IsNullOrEmpty(name)
            && name.StartsWith("Shadow Item:", StringComparison.Ordinal))
            return true;

        // Shadow exchange weapons/armor ids (8821+ band in retail itemname-e).
        return itemId >= 8821 && itemId <= 9180;
    }

    public static string DescribeItemDataType(AbstractItem itemData)
    {
        if (itemData == null)
            return "null";
        if (itemData is Weapon)
            return nameof(Weapon);
        if (itemData is Armor)
            return nameof(Armor);
        if (itemData is EtcItem)
            return nameof(EtcItem);
        return itemData.GetType().Name;
    }

    public static void AppendRejectedWeaponSample(
        StringBuilder sink,
        int maxSamples,
        ref int logged,
        CharacterInventory.Row row,
        ItemInstance item,
        ItemCategory category,
        GridRejection rejection,
        string rejectionDetail)
    {
        if (logged >= maxSamples || sink == null)
            return;
        if (rejection == GridRejection.None)
            return;

        logged++;
        sink.Append(" | reject#").Append(logged)
            .Append(" itemId=").Append(item.ItemId)
            .Append(" objectId=").Append(item.ObjectId)
            .Append(" Kind=\"").Append(row.Kind ?? "").Append('"')
            .Append(" category=").Append(category)
            .Append(" itemData=").Append(DescribeItemDataType(item.ItemData))
            .Append(" grade=").Append(item.GetItemGrade())
            .Append(" reason=").Append(rejection)
            .Append(" (").Append(rejectionDetail ?? "").Append(')');
    }

    public static string FormatPopulateDiagnostics(ScanCounters counters, string extraSamples)
    {
        return "wrongCategory=" + counters.WrongCategory
            + " noGrade=" + counters.NoGrade
            + " wrongGrade=" + counters.WrongGrade
            + " excluded=" + counters.Excluded
            + " badKind=" + counters.BadKind
            + " missingItemData=" + counters.MissingItemData
            + " rejected_duplicate=" + counters.RejectedDuplicate
            + " eligible=" + counters.Accepted
            + " build=" + FineageClientBuildInfo.DiagnosticLabel
            + (string.IsNullOrEmpty(extraSamples) ? "" : extraSamples);
    }
}