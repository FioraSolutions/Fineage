using UnityEngine;

/// <summary>
/// Interlude inventory crystallize eligibility and client-side crystal preview.
/// Mirrors Fineage-Backend <see cref="Fineage.Game.CrystallizeRules"/> and Mobius
/// <c>ItemTemplate.getCrystalCount(int)</c> for preview text; the zone is authoritative.
/// </summary>
public static class InterludeCrystallizeRules
{
    public const int CrystallizeSkillId = 248;

    public static bool HasCrystallizeAbility()
    {
        int level = GetCrystallizeSkillLevel();
        return level > 0;
    }

    public static int GetCrystallizeSkillLevel()
    {
        SkillListWindow list = SkillLearnPacketServices.SkillList;
        if (list == null)
        {
            Debug.LogError(
                "[Crystallize] SkillListWindow is not bound; cannot read Crystallize skill "
                + CrystallizeSkillId
                + " level.");
            return 0;
        }

        SkillInstance skill = list.GetSkillInstanceBySkillId(CrystallizeSkillId);
        return skill != null ? skill.Level : 0;
    }

    public static bool SkillAllowsGrade(ItemGrade grade, int crystallizeSkillLevel) =>
        grade != ItemGrade.none && crystallizeSkillLevel >= RequiredSkillLevel(grade);

    public static int RequiredSkillLevel(ItemGrade grade) => (int)grade;

    public static bool TryResolveGrp(int itemId, out Abstractgrp grp, out ItemTableKind kind)
    {
        grp = null;
        kind = ItemTableKind.None;

        if (TablePacketServices.WeaponGrps != null
            && TablePacketServices.WeaponGrps.GetWeapon(itemId) is { } weapon)
        {
            grp = weapon;
            kind = ItemTableKind.Weapon;
            return true;
        }

        if (TablePacketServices.ArmorGrps != null
            && TablePacketServices.ArmorGrps.GetArmor(itemId) is { } armor)
        {
            grp = armor;
            kind = ItemTableKind.Armor;
            return true;
        }

        if (TablePacketServices.EtcItemGrps != null
            && TablePacketServices.EtcItemGrps.GetEtcItem(itemId) is { } etc)
        {
            grp = etc;
            kind = ItemTableKind.Etc;
            return true;
        }

        Debug.LogError(
            "[Crystallize] No weapongrp/armorgrp/etcitemgrp row for itemId="
            + itemId
            + "; cannot evaluate crystallize eligibility.");
        return false;
    }

    public static bool IsCrystallizableItem(int itemId)
    {
        if (!TryResolveGrp(itemId, out Abstractgrp grp, out _))
            return false;

        if (!grp.Crystallizable || grp.Grade == ItemGrade.none)
            return false;

        if (!ItemCrystallizeCountCatalog.TryGetBaseCrystalCount(itemId, out int baseCount) || baseCount < 1)
        {
            Debug.LogError(
                "[Crystallize] itemId="
                + itemId
                + " is flagged crystallizable but has no crystal_count row in "
                + ItemCrystallizeCountCatalog.InterludeRelativePath
                + ".");
            return false;
        }

        return true;
    }

    /// <summary>
    /// Interlude <c>InventoryWnd.uc</c> crystallize drop: <c>HasCrystallizeAbility</c> and
    /// <c>IsCrystallizable</c> only. Grade vs skill is enforced on the zone.
    /// </summary>
    public static bool AcceptsCrystallizeDrop(InventorySlot slot)
    {
        if (slot == null || slot.ItemCategory == ItemCategory.Quest)
            return false;

        if (!HasCrystallizeAbility())
            return false;

        int itemId = slot.ItemInstance != null ? slot.ItemInstance.ItemId : 0;
        return itemId > 0 && IsCrystallizableItem(itemId);
    }

    /// <summary>Client preview gate: crystallizable item and Crystallize skill level covers item grade.</summary>
    public static bool CanCrystallizeSlot(InventorySlot slot)
    {
        if (!AcceptsCrystallizeDrop(slot))
            return false;

        int itemId = slot.ItemInstance.ItemId;
        if (!TryResolveGrp(itemId, out Abstractgrp grp, out _))
            return false;

        return SkillAllowsGrade(grp.Grade, GetCrystallizeSkillLevel());
    }

    public static bool TryBuildCrystalPreview(
        int itemId,
        int enchantLevel,
        out int crystalItemId,
        out int crystalCount)
    {
        crystalItemId = 0;
        crystalCount = 0;

        if (!IsCrystallizableItem(itemId))
            return false;

        if (!TryResolveGrp(itemId, out Abstractgrp grp, out ItemTableKind kind))
            return false;

        if (!ItemCrystallizeCountCatalog.TryGetBaseCrystalCount(itemId, out int baseCount))
            return false;

        crystalItemId = ItemEnchantSessionState.CrystalItemIdForGrade(grp.Grade);
        if (crystalItemId <= 0)
        {
            Debug.LogError(
                "[Crystallize] No Interlude crystal item id for grade="
                + grp.Grade
                + " itemId="
                + itemId);
            return false;
        }

        crystalCount = CrystalCountAt(kind, grp.Grade, baseCount, enchantLevel);
        return crystalCount > 0;
    }

    /// <summary>Mobius <c>ItemTemplate.getCrystalCount(int)</c> (weapon/armor bonuses).</summary>
    public static int CrystalCountAt(ItemTableKind kind, ItemGrade grade, int baseCrystalCount, int enchantLevel)
    {
        if (baseCrystalCount < 1)
            return 0;

        int bonus = kind switch
        {
            ItemTableKind.Weapon => WeaponBonus(grade),
            ItemTableKind.Armor => ArmorBonus(grade),
            _ => 0
        };

        if (bonus == 0 || kind is not (ItemTableKind.Weapon or ItemTableKind.Armor))
            return baseCrystalCount;

        if (enchantLevel > 3)
        {
            int steps = kind == ItemTableKind.Weapon
                ? (2 * enchantLevel) - 3
                : (3 * enchantLevel) - 6;
            return baseCrystalCount + (bonus * steps);
        }

        if (enchantLevel <= 0)
            return baseCrystalCount;
        return baseCrystalCount + (bonus * enchantLevel);
    }

    public static int WeaponBonus(ItemGrade grade) => grade switch
    {
        ItemGrade.d => 90,
        ItemGrade.c => 45,
        ItemGrade.b => 67,
        ItemGrade.a => 145,
        ItemGrade.s => 250,
        _ => 0
    };

    public static int ArmorBonus(ItemGrade grade) => grade switch
    {
        ItemGrade.d => 11,
        ItemGrade.c => 6,
        ItemGrade.b => 11,
        ItemGrade.a => 20,
        ItemGrade.s => 25,
        _ => 0
    };

    public enum ItemTableKind
    {
        None,
        Weapon,
        Armor,
        Etc
    }
}