using System;
using UnityEngine;

/// <summary>
/// Interlude material column → <see cref="ItemMaterial"/>.
///
/// The number is the original client's material id, and it does not match
/// <see cref="ItemMaterial"/>: the client enum is a Fineage-era ordering, while the original ids
/// are the Mobius <c>Material</c> ordinals. The table below is that enum, read off the Mobius CT 0
/// items (each id's <c>material</c> set) — e.g. 51 = FINE_STEEL, 8 = STEEL, 13 = WOOD, 18 = PAPER,
/// 53 = LIQUID. Codes the original data never uses are reported instead of being read as crystal.
/// </summary>
public static class InterludeItemMaterial
{
    /// <remarks>
    /// The numeric column is the Mobius <c>Material</c> ordinal, read off the Mobius CT 0 items:
    /// every id's <c>material</c> set maps 1:1 onto one code (51 = FINE_STEEL, 8 = STEEL,
    /// 13 = WOOD, 18 = PAPER, 19 = LEATHER, 53 = LIQUID, …), so this is that enum and nothing
    /// else. Codes the original data never uses are reported instead of being read as crystal.
    /// </remarks>
    public static ItemMaterial FromCode(int code, string owner, int id)
    {
        switch (code)
        {
            case 1: return ItemMaterial.oriharukon;
            case 2: return ItemMaterial.mithril;
            case 3: return ItemMaterial.gold;
            case 4: return ItemMaterial.silver;
            case 6: return ItemMaterial.bronze;
            case 8: return ItemMaterial.steel;
            case 13: return ItemMaterial.wood;
            case 14: return ItemMaterial.bone;
            case 17: return ItemMaterial.cloth;
            case 18: return ItemMaterial.paper;
            case 19: return ItemMaterial.leather;
            case 23: return ItemMaterial.crystal;
            case 33: return ItemMaterial.cloth;          // COTTON — the client has no own entry
            case 37: return ItemMaterial.cobweb;
            case 38: return ItemMaterial.dyestuff;
            case 46: return ItemMaterial.scale_of_dragon;
            case 47: return ItemMaterial.adamantite;
            case 48: return ItemMaterial.blood_steel;
            case 49: return ItemMaterial.chrysolite;
            case 50: return ItemMaterial.damascus;
            case 51: return ItemMaterial.fine_steel;
            case 52: return ItemMaterial.horn;
            case 53: return ItemMaterial.liquid;
            // FISH is its own Mobius material; the client has no fish surface, and the original
            // client encodes it in a different id group (0 for small fish, 1704448 for the rest).
            case 0:
            case 1704448:
                return ItemMaterial.crystal;
            default:
                Debug.LogError("[" + owner + "] item " + id + ": Interlude material " + code
                    + " has no ItemMaterial mapping. Add the original material ordinal to"
                    + " InterludeItemMaterial.FromCode; the client will not guess a surface.");
                return default;
        }
    }
}
