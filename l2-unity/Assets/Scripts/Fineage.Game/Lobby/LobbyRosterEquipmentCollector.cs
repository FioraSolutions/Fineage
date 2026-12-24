using System;
using System.Collections.Generic;

/// <summary>
/// Unique armor and weapon assets required to render the current character-select roster.
/// </summary>
public sealed class LobbyRosterAssetPlan
{
    public readonly List<LobbyRosterArmorRequirement> Armors = new List<LobbyRosterArmorRequirement>();
    public readonly HashSet<string> WeaponModelKeys =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase);
}

public readonly struct LobbyRosterArmorRequirement
{
    public LobbyRosterArmorRequirement(int itemId, CharacterRaceAnimation race)
    {
        ItemId = itemId;
        Race = race;
    }

    public int ItemId { get; }
    public CharacterRaceAnimation Race { get; }
}

public static class LobbyRosterEquipmentCollector
{
    static readonly int[] PaperdollSlots =
    {
        NetPaperdoll.RightHand,
        NetPaperdoll.LeftHand,
        NetPaperdoll.Gloves,
        NetPaperdoll.Chest,
        NetPaperdoll.Legs,
        NetPaperdoll.Feet,
    };

    public static LobbyRosterAssetPlan Collect(IReadOnlyList<LobbyCharacter> roster)
    {
        var plan = new LobbyRosterAssetPlan();
        if (roster == null || roster.Count == 0)
            return plan;

        ItemTable items = TablePacketServices.Items;
        if (items == null)
            return plan;

        int max = Math.Min(roster.Count, LobbyRosterVisualRebuildPlanner.MaxLobbyPawnSlots);
        var armorDedup = new HashSet<(int itemId, CharacterRaceAnimation race)>();
        for (int i = 0; i < max; i++)
        {
            LobbyCharacter row = roster[i];
            if (row == null)
                continue;

            CharSelectInfoPackage info = CharacterSelector.ToSelectPackage(row);
            CharacterRaceAnimation race = info.CharacterRaceAnimation;
            CollectPaperdoll(plan, armorDedup, items, info, race, row);
            CollectWeapons(plan, items, info);
        }

        return plan;
    }

    static void CollectPaperdoll(
        LobbyRosterAssetPlan plan,
        HashSet<(int, CharacterRaceAnimation)> armorDedup,
        ItemTable items,
        CharSelectInfoPackage info,
        CharacterRaceAnimation race,
        LobbyCharacter row)
    {
        PlayerAppearance appearance = info.Appreance;
        int[] doll = row.Paperdoll;
        foreach (int slot in PaperdollSlots)
        {
            int itemId = doll != null && slot < doll.Length
                ? NetPaperdoll.ItemIdAt(doll, slot)
                : 0;
            if (itemId == 0)
                continue;

            if (slot == NetPaperdoll.RightHand || slot == NetPaperdoll.LeftHand)
                continue;

            Armor armor = items.GetArmor(itemId);
            if (armor?.Armorgrp == null)
                continue;

            var key = (itemId, race);
            if (!armorDedup.Add(key))
                continue;
            plan.Armors.Add(new LobbyRosterArmorRequirement(itemId, race));
        }

        AddArmorIfPresent(plan, armorDedup, items, appearance.Chest, race);
        AddArmorIfPresent(plan, armorDedup, items, appearance.Legs, race);
        AddArmorIfPresent(plan, armorDedup, items, appearance.Gloves, race);
        AddArmorIfPresent(plan, armorDedup, items, appearance.Feet, race);
    }

    static void AddArmorIfPresent(
        LobbyRosterAssetPlan plan,
        HashSet<(int, CharacterRaceAnimation)> armorDedup,
        ItemTable items,
        int itemId,
        CharacterRaceAnimation race)
    {
        if (itemId == 0)
            return;
        Armor armor = items.GetArmor(itemId);
        if (armor?.Armorgrp == null)
            return;
        var key = (itemId, race);
        if (!armorDedup.Add(key))
            return;
        plan.Armors.Add(new LobbyRosterArmorRequirement(itemId, race));
    }

    static void CollectWeapons(LobbyRosterAssetPlan plan, ItemTable items, CharSelectInfoPackage info)
    {
        TryAddWeaponModels(plan, items, info.Appreance.RHand);
        TryAddWeaponModels(plan, items, info.Appreance.LHand);
    }

    static void TryAddWeaponModels(LobbyRosterAssetPlan plan, ItemTable items, int weaponId)
    {
        if (weaponId == 0)
            return;
        Weapon weapon = items.GetWeapon(weaponId);
        if (weapon?.Weapongrp == null)
            return;
        foreach (string model in WeapongrpHandMeshes.EnumerateModelKeys(weapon.Weapongrp))
        {
            if (!string.IsNullOrEmpty(model))
                plan.WeaponModelKeys.Add(model);
        }
    }
}