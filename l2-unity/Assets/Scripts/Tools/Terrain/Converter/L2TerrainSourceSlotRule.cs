#if UNITY_EDITOR
using System;
using System.Collections.Generic;

/// <summary>
/// Decides, from the source TerrainInfo / .t3d alone, what the terrain material writer does with each
/// <c>Layers(N)</c> slot. A null Unity texture is never the test for an empty slot: the parser leaves
/// <c>texture</c> null both for <c>Texture=None</c> and for a texture that failed to load, and those two
/// cases must not be treated the same.
///
/// <list type="bullet">
/// <item><c>Texture=None</c> or no Texture at all: empty slot, skipped; its slot number stays reserved.</item>
/// <item>Texture set, but the Unity texture did not load: error.</item>
/// <item>Texture set, overlay (slot &gt; 0) without AlphaMap: error.</item>
/// <item>Texture set, UScale == 0 or VScale == 0: error.</item>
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

    /// <summary>
    /// Classifies one parsed slot. Throws <see cref="InvalidOperationException"/> naming the tile, the
    /// slot and the reason when the source names a Texture but the slot cannot be painted as the source says.
    /// </summary>
    public static SlotKind Classify(string tile, L2TerrainLayer layer)
    {
        if (IsEmptyInSource(layer))
            return SlotKind.Empty;

        int slot = layer.sourceIndex;
        string reference = layer.diffuseTextureRef;

        if (layer.texture == null)
            throw Fail(tile, slot, "source names " + reference + " but its Unity texture did not load");

        if (slot > 0 && layer.alphaMap == null)
            throw Fail(tile, slot, "source names " + reference + " but the overlay has no AlphaMap");

        if (layer.uScale == 0f || layer.vScale == 0f)
            throw Fail(tile, slot, "source names " + reference + " but UScale=" + layer.uScale
                + " VScale=" + layer.vScale + " (zero scale)");

        return SlotKind.Painted;
    }

    /// <summary>
    /// Places every parsed layer at its source slot (<see cref="L2TerrainLayer.sourceIndex"/>), classifies it,
    /// and returns one entry per slot from 0 to the highest slot. Slots the dump does not list are null and
    /// count as empty, so later layers keep their official numbers. Throws on a duplicate slot.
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
        UnityEngine.Debug.LogError(message);
        return new InvalidOperationException(message);
    }
}
#endif
