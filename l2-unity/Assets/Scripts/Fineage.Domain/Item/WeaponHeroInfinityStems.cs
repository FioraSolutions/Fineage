using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Retail Interlude Infinity hero weapons (Weapongrp is_hero item ids 6611..6621) and blade-length axis overrides (#3021).
/// </summary>
public static class WeaponHeroInfinityStems
{
    public const int FirstItemId = 6611;
    public const int LastItemId = 6621;

    static readonly (int itemId, string prefabStem)[] Catalog =
    {
        (6611, "the_sword_of_hero_m00_wp"),
        (6612, "the_two_handed_sword_of_hero_m00_wp"),
        (6613, "the_axe_of_hero_m00_wp"),
        (6614, "the_mace_of_hero_m00_wp"),
        (6615, "the_hammer_of_hero_m00_wp"),
        (6616, "the_staff_of_hero_m00_wp"),
        (6617, "the_dagger_of_hero_m00_wp"),
        (6618, "the_fist_of_hero_m00_wp"),
        (6619, "the_bow_of_hero_m00_wp"),
        (6620, "the_dualsword_of_hero_m00_wp"),
        (6621, "the_pole_of_hero_m00_wp"),
    };

    static readonly Dictionary<int, string> ItemToStem = BuildItemMap();
    static readonly HashSet<string> ForcePositiveX = new HashSet<string> { "the_bow_of_hero_m00_wp" };
    static readonly HashSet<string> ForcePositiveY = new HashSet<string> { "the_fist_of_hero_m00_wp" };

    public static bool TryStemForItemId(int itemId, out string stem)
    {
        return ItemToStem.TryGetValue(itemId, out stem);
    }

    public static bool TryResolveStem(Transform weaponRoot, int itemIdHint, out string stem)
    {
        stem = null;
        if (itemIdHint != 0 && TryStemForItemId(itemIdHint, out stem))
            return true;

        if (weaponRoot == null)
            return false;

        string name = weaponRoot.name;
        if (name.StartsWith("the_") && name.EndsWith("_wp"))
        {
            stem = name;
            return true;
        }

        const string weaponPrefix = "weapon_";
        if (name.StartsWith(weaponPrefix) &&
            int.TryParse(name.Substring(weaponPrefix.Length), out int parsed) &&
            TryStemForItemId(parsed, out stem))
        {
            return true;
        }

        return false;
    }

    public static bool ForcesPositiveXLength(string prefabStem) =>
        !string.IsNullOrEmpty(prefabStem) && ForcePositiveX.Contains(prefabStem);

    public static bool ForcesPositiveYLength(string prefabStem) =>
        !string.IsNullOrEmpty(prefabStem) && ForcePositiveY.Contains(prefabStem);

    static Dictionary<int, string> BuildItemMap()
    {
        var map = new Dictionary<int, string>();
        for (int i = 0; i < Catalog.Length; i++)
            map[Catalog[i].itemId] = Catalog[i].prefabStem;
        return map;
    }
}