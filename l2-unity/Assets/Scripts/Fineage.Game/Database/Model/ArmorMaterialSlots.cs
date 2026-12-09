using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Per-slot resolution of an armour piece's materials.
///
/// An <c>armorgrp</c> row's race slot is a list of texture names, one per mesh of the piece: a
/// full body is upper + lower + gloves, a shield is a single mesh. Loading them as a set must not
/// be all-or-nothing — a slot whose <c>.mat</c> is missing used to abort the whole piece (and the
/// caller that only wanted slot 0 saw a silent <c>null</c>).
///
/// Rules, in one place so every caller behaves the same:
/// <list type="bullet">
/// <item>each non-empty slot is resolved on its own; the others still bind;</item>
/// <item>an empty name or the literal <c>None</c> is original data (no piece in that slot) and is
/// not an error;</item>
/// <item>a named slot that resolves to nothing is reported with the item, race slot and index;</item>
/// <item>that report is made once per texture per session: the same piece is cached for many
/// armorgrp rows and race slots, and the same missing texture used to be reported once per row
/// (hundreds of identical console errors that buried everything else).</item>
/// </list>
/// </summary>
public static class ArmorMaterialSlots
{
    // Textures already reported this session, compared the way UE2 compares names.
    static readonly HashSet<string> Reported = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    // Domain reload may be off in Play Mode; a stale set would hide the report in the next session.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSession() => Reported.Clear();

    /// <summary>Forget what was reported, so a test starts from a clean session.</summary>
    public static void ResetReportedForTests() => Reported.Clear();

    public readonly struct SlotSet
    {
        /// <summary>One entry per texture name; null where the slot is empty or did not resolve.</summary>
        public readonly Material[] Materials;
        public readonly IReadOnlyList<string> Errors;

        public SlotSet(Material[] materials, IReadOnlyList<string> errors)
        {
            Materials = materials;
            Errors = errors;
        }

        /// <summary>The first bound slot, or null when nothing in the piece bound.</summary>
        public Material FirstBound
        {
            get
            {
                for (int i = 0; i < Materials.Length; i++)
                {
                    if (Materials[i] != null)
                        return Materials[i];
                }
                return null;
            }
        }
    }

    // Where the importer puts a texture's material: the one place to look when this error shows up.
    static string ExpectedPath(string texture)
    {
        return SysTextureKey.TrySplit(texture, out string package, out string asset)
            ? " (expected Assets/Resources/Data/SysTextures/" + package + "/Materials/" + asset + ".mat)"
            : string.Empty;
    }

    public static bool IsEmpty(string texture)
    {
        return string.IsNullOrEmpty(texture)
            || string.Equals(texture, "None", StringComparison.OrdinalIgnoreCase);
    }

    /// <param name="context">Who is being resolved, for the error text (item name, id, body part).</param>
    /// <param name="raceSlot">Race slot index the texture list belongs to.</param>
    /// <param name="load">The project's one material loader (Resources lookup by texture name).</param>
    public static SlotSet Resolve(string context, int raceSlot, IReadOnlyList<string> textures,
        Func<string, Material> load)
    {
        if (load == null)
            throw new ArgumentNullException(nameof(load));

        if (textures == null || textures.Count == 0)
            return new SlotSet(Array.Empty<Material>(), Array.Empty<string>());

        var materials = new Material[textures.Count];
        var errors = new List<string>();
        for (int slot = 0; slot < textures.Count; slot++)
        {
            string texture = textures[slot];
            if (IsEmpty(texture))
                continue;

            Material material = load(texture);
            materials[slot] = material;
            if (material == null && Reported.Add(texture))
            {
                errors.Add("[ModelTable] armor " + context + " race slot " + raceSlot + " texture slot "
                    + slot + " asks for material '" + texture
                    + "' and no .mat resolves for it under Data/SysTextures" + ExpectedPath(texture) + ";"
                    + " the slot stays unbound while the other slots of this item still bind.");
            }
        }
        return new SlotSet(materials, errors);
    }
}
