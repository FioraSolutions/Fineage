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
    public readonly HashSet<string> ArmorMaterialTextureKeys =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    public readonly List<LobbyWaitClipPreloadEntry> LobbyWaitClipLoads =
        new List<LobbyWaitClipPreloadEntry>();
    public readonly List<string> AnimatorControllerResourcePaths =
        new List<string>();
}

public sealed class LobbyWaitClipPreloadEntry
{
    public string CacheKey;
    public List<string> ResourcePathsWithoutExtension;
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

    public static readonly CharacterRaceAnimation[] LoginWarmupPlayerRaces =
    {
        CharacterRaceAnimation.FElf,
        CharacterRaceAnimation.MElf,
        CharacterRaceAnimation.MDarkElf,
        CharacterRaceAnimation.FDarkElf,
        CharacterRaceAnimation.FDwarf,
        CharacterRaceAnimation.MDwarf,
        CharacterRaceAnimation.MShaman,
        CharacterRaceAnimation.FShaman,
        CharacterRaceAnimation.MOrc,
        CharacterRaceAnimation.FOrc,
        CharacterRaceAnimation.FMagic,
        CharacterRaceAnimation.MMagic,
        CharacterRaceAnimation.FFighter,
        CharacterRaceAnimation.MFighter,
    };

    /// <summary>
    /// Assets shared by most character-select pawns; safe to load while the player is still on the login screen.
    /// </summary>
    public static LobbyRosterAssetPlan BuildLoginScreenWarmupPlan()
    {
        var plan = new LobbyRosterAssetPlan();
        ItemTable items = TablePacketServices.Items;
        if (items == null)
            return plan;

        plan.AnimatorControllerResourcePaths.Add(LobbyPawnAnimatorSetup.LobbyBasicResourcesPath);
        var armorDedup = new HashSet<(int itemId, CharacterRaceAnimation race)>();
        for (int r = 0; r < LoginWarmupPlayerRaces.Length; r++)
        {
            CharacterRaceAnimation race = LoginWarmupPlayerRaces[r];
            CollectDefaultNakedForEmptySlots(
                plan,
                armorDedup,
                items,
                new CharSelectInfoPackage { CharacterRaceAnimation = race },
                race);
            CollectLobbyWaitClipForHand(plan, items, race);
        }

        return plan;
    }

    static void CollectLobbyWaitClipForHand(
        LobbyRosterAssetPlan plan,
        ItemTable items,
        CharacterRaceAnimation race)
    {
        var info = new CharSelectInfoPackage { CharacterRaceAnimation = race };
        CollectLobbyWaitClip(plan, items, info, race);
    }

    public static LobbyRosterAssetPlan Collect(IReadOnlyList<LobbyCharacter> roster)
    {
        var plan = new LobbyRosterAssetPlan();
        if (roster == null || roster.Count == 0)
            return plan;

        ItemTable items = TablePacketServices.Items;
        if (items == null)
            return plan;

        plan.AnimatorControllerResourcePaths.Add(LobbyPawnAnimatorSetup.LobbyBasicResourcesPath);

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
            CollectWeaponsForRow(plan, items, info, row);
            CollectDefaultNakedForEmptySlots(plan, armorDedup, items, info, race);
            CollectLobbyWaitClip(plan, items, info, race);
        }

        return plan;
    }

    static void CollectLobbyWaitClip(
        LobbyRosterAssetPlan plan,
        ItemTable items,
        CharSelectInfoPackage info,
        CharacterRaceAnimation race)
    {
        string weaponToken = LobbyPawnPresentation.ResolveWeaponTokenFromPaperdoll(
            race,
            info?.Appreance,
            items);
        if (!LobbyPlayerWaitClipResolver.TryBuildPreloadEntry(
                race,
                weaponToken,
                out LobbyWaitClipPreloadEntry waitEntry,
                out LobbyWaitClipPreloadEntry walkEntry))
            return;

        TryAddLobbyClipLoad(plan, waitEntry);
        TryAddLobbyClipLoad(plan, walkEntry);
    }

    static void TryAddLobbyClipLoad(LobbyRosterAssetPlan plan, LobbyWaitClipPreloadEntry entry)
    {
        if (entry == null)
            return;
        for (int i = 0; i < plan.LobbyWaitClipLoads.Count; i++)
        {
            if (string.Equals(plan.LobbyWaitClipLoads[i].CacheKey, entry.CacheKey, StringComparison.Ordinal))
                return;
        }

        plan.LobbyWaitClipLoads.Add(entry);
    }

    static void CollectDefaultNakedForEmptySlots(
        LobbyRosterAssetPlan plan,
        HashSet<(int, CharacterRaceAnimation)> armorDedup,
        ItemTable items,
        CharSelectInfoPackage info,
        CharacterRaceAnimation race)
    {
        PlayerAppearance appearance = info?.Appreance;
        if (appearance == null)
        {
            AddDefaultSlotArmor(plan, armorDedup, items, race, ItemSlot.chest);
            AddDefaultSlotArmor(plan, armorDedup, items, race, ItemSlot.legs);
            AddDefaultSlotArmor(plan, armorDedup, items, race, ItemSlot.gloves);
            AddDefaultSlotArmor(plan, armorDedup, items, race, ItemSlot.feet);
            return;
        }

        if (appearance.Chest == 0)
            AddDefaultSlotArmor(plan, armorDedup, items, race, ItemSlot.chest);
        if (appearance.Legs == 0)
            AddDefaultSlotArmor(plan, armorDedup, items, race, ItemSlot.legs);
        if (appearance.Gloves == 0)
            AddDefaultSlotArmor(plan, armorDedup, items, race, ItemSlot.gloves);
        if (appearance.Feet == 0)
            AddDefaultSlotArmor(plan, armorDedup, items, race, ItemSlot.feet);
    }

    static void AddDefaultSlotArmor(
        LobbyRosterAssetPlan plan,
        HashSet<(int, CharacterRaceAnimation)> armorDedup,
        ItemTable items,
        CharacterRaceAnimation race,
        ItemSlot slot)
    {
        foreach (int itemId in CharacterDefaultEquipment.GetDefaultItemsByItemSlot(slot))
            TryAddArmor(plan, armorDedup, items, itemId, race);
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

            TryAddArmor(plan, armorDedup, items, itemId, race);
        }

        TryAddArmor(plan, armorDedup, items, appearance.Chest, race);
        TryAddArmor(plan, armorDedup, items, appearance.Legs, race);
        TryAddArmor(plan, armorDedup, items, appearance.Gloves, race);
        TryAddArmor(plan, armorDedup, items, appearance.Feet, race);
    }

    static void TryAddArmor(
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
        CollectArmorMaterialKeys(plan, armor, race);
    }

    static void CollectArmorMaterialKeys(LobbyRosterAssetPlan plan, Armor armor, CharacterRaceAnimation race)
    {
        Armorgrp grp = armor.Armorgrp;
        if (grp?.FirstTexture == null)
            return;
        int raceIndex = (byte)race;
        if (raceIndex < 0 || raceIndex >= grp.FirstTexture.Length)
            return;
        AddTextureKey(plan, grp.FirstTexture[raceIndex]);
        if (grp.AllTextures != null && raceIndex < grp.AllTextures.Count)
        {
            List<string> all = grp.AllTextures[raceIndex];
            if (all != null)
            {
                for (int i = 0; i < all.Count; i++)
                    AddTextureKey(plan, all[i]);
            }
        }
    }

    static void AddTextureKey(LobbyRosterAssetPlan plan, string texture)
    {
        if (string.IsNullOrEmpty(texture) ||
            string.Equals(texture, "None", StringComparison.OrdinalIgnoreCase))
            return;
        plan.ArmorMaterialTextureKeys.Add(texture);
    }

    static void CollectWeapons(LobbyRosterAssetPlan plan, ItemTable items, CharSelectInfoPackage info)
    {
        TryAddWeaponModels(plan, items, info.Appreance.RHand);
        TryAddWeaponModels(plan, items, info.Appreance.LHand);
    }

    public static void CollectWeaponsForRow(
        LobbyRosterAssetPlan plan,
        ItemTable items,
        CharSelectInfoPackage info,
        LobbyCharacter row)
    {
        CollectWeapons(plan, items, info);
        if (info.Appreance.RHand == 0 && row != null && row.WeaponItemId > 0)
            TryAddWeaponModels(plan, items, row.WeaponItemId);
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