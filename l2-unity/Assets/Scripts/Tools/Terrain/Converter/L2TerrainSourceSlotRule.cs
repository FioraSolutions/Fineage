#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Decides, from the source TerrainInfo / .t3d alone, what the terrain material writer does with each
/// <c>Layers(N)</c> slot. A null Unity texture is never the test for an empty slot: the parser leaves
/// <c>texture</c> null both for <c>Texture=None</c> and for a texture that failed to load, and those two
/// cases must not be treated the same.
///
/// <list type="bullet">
/// <item><c>Texture=None</c> or no Texture at all: empty slot, skipped; its slot number stays reserved.</item>
/// <item>Texture set, but the Unity texture did not load: hard error.</item>
/// <item>Texture set, overlay (slot &gt; 0) without AlphaMap:
///   if source explicitly names an AlphaMap texture that failed to load -&gt; hard error;
///   if a real layer follows it (middle of stack) -&gt; hard error;
///   if source has no AlphaMap / <c>AlphaMap=None</c> AND it is a trailing slot (e.g. 16_25 slot 10 WR_02,
///   confirmed <c>AlphaMap=None</c> in original 16_25.unr) -&gt; skip with <see cref="Debug.LogWarning"/>.</item>
/// <item>Texture set, UScale == 0 or VScale == 0: hard error.</item>
/// </list>
/// </summary>
public static class L2TerrainSourceSlotRule
{
    public enum SlotKind
    {
        /// <summary>Source says Texture=None or names no Texture. Not painted; slot number preserved.</summary>
        Empty,
        /// <summary>Source names a Texture and every requirement of that slot holds.</summary>
        Painted,
        /// <summary>Trailing overlay slot whose source has no AlphaMap / AlphaMap=None (paints nothing; skipped with warning).</summary>
        SkippedTrailingNoAlphaMap,
    }

    /// <summary>True when the source line marks the slot empty (<c>Texture=None</c>) or carries no Texture reference.</summary>
    public static bool IsEmptyInSource(L2TerrainLayer layer)
    {
        if (layer == null)
            return true;
        string reference = layer.diffuseTextureRef;
        if (string.IsNullOrWhiteSpace(reference))
            return true;
        return reference.IndexOf("Texture=None", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    /// <summary>True when the source line has no AlphaMap or explicitly says <c>AlphaMap=None</c>.</summary>
    public static bool IsAlphaMapUnspecifiedInSource(L2TerrainLayer layer)
    {
        if (layer == null)
            return true;
        string alphaRef = layer.alphaMapTextureRef;
        if (string.IsNullOrWhiteSpace(alphaRef))
            return true;
        return alphaRef.IndexOf("AlphaMap=None", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    /// <summary>
    /// Classifies one slot in isolation (treats a missing overlay AlphaMap as non-trailing unless the full
    /// slot array is passed via <see cref="Classify(string, L2TerrainLayer[], int)"/>).
    /// </summary>
    public static SlotKind Classify(string tile, L2TerrainLayer layer)
    {
        return Classify(tile, layer, hasRealLayerAfter: true);
    }

    /// <summary>
    /// Classifies <paramref name="slots"/>[<paramref name="slotIndex"/>] with full knowledge of whether any
    /// real layer follows it.
    /// </summary>
    public static SlotKind Classify(string tile, L2TerrainLayer[] slots, int slotIndex)
    {
        if (slots == null || slotIndex < 0 || slotIndex >= slots.Length)
            return SlotKind.Empty;
        bool hasRealAfter = false;
        for (int j = slotIndex + 1; j < slots.Length; j++)
        {
            if (!IsEmptyInSource(slots[j]))
            {
                hasRealAfter = true;
                break;
            }
        }
        return Classify(tile, slots[slotIndex], hasRealAfter);
    }

    public static SlotKind Classify(string tile, L2TerrainLayer layer, bool hasRealLayerAfter)
    {
        if (IsEmptyInSource(layer))
            return SlotKind.Empty;

        int slot = layer.sourceIndex;
        string reference = layer.diffuseTextureRef;

        if (layer.texture == null)
            throw Fail(tile, slot, "source names " + reference + " but its Unity texture did not load");

        if (slot > 0 && layer.alphaMap == null)
        {
            if (!IsAlphaMapUnspecifiedInSource(layer))
            {
                throw Fail(tile, slot, "source names " + reference + " and AlphaMap " + layer.alphaMapTextureRef
                    + " but the AlphaMap Unity texture did not load");
            }
            if (hasRealLayerAfter)
            {
                throw Fail(tile, slot, "source names " + reference + " with no AlphaMap while a later layer follows it");
            }

            Debug.LogWarning(
                "[TerrainUv] " + (string.IsNullOrEmpty(tile) ? "(unknown tile)" : tile)
                + " layer slot " + slot + ": source names " + reference
                + " with no AlphaMap (trailing slot; paints nothing and is skipped).");
            return SlotKind.SkippedTrailingNoAlphaMap;
        }

        if (layer.uScale == 0f || layer.vScale == 0f)
            throw Fail(tile, slot, "source names " + reference + " but UScale=" + layer.uScale
                + " VScale=" + layer.vScale + " (zero scale)");

        return SlotKind.Painted;
    }

    /// <summary>
    /// Places every parsed layer at its source slot (<see cref="L2TerrainLayer.sourceIndex"/>) and returns
    /// one entry per slot from 0 to the highest slot. Slots the dump does not list are null and count as
    /// empty, so later layers keep their official numbers. Throws on a duplicate slot.
    /// </summary>
    public static L2TerrainLayer[] PlaceBySourceSlot(string tile, IList<L2TerrainLayer> layers)
    {
        if (layers == null || layers.Count == 0)
            return new L2TerrainLayer[0];

        int maxSlot = 0;
        foreach (L2TerrainLayer layer in layers)
        {
            if (layer == null)
                continue;
            if (layer.sourceIndex < 0)
                throw Fail(tile, layer.sourceIndex, "negative Layers(N) slot");
            if (layer.sourceIndex > maxSlot)
                maxSlot = layer.sourceIndex;
        }

        var bySlot = new L2TerrainLayer[maxSlot + 1];
        foreach (L2TerrainLayer layer in layers)
        {
            if (layer == null)
                continue;
            if (bySlot[layer.sourceIndex] != null)
                throw Fail(tile, layer.sourceIndex, "slot listed twice in the source");
            bySlot[layer.sourceIndex] = layer;
        }
        return bySlot;
    }

    static InvalidOperationException Fail(string tile, int slot, string reason)
    {
        string message = "[TerrainUv] " + (string.IsNullOrEmpty(tile) ? "(unknown tile)" : tile)
            + " layer slot " + slot + ": " + reason + ". The terrain material is not written.";
        Debug.LogError(message);
        return new InvalidOperationException(message);
    }
}
#endif
