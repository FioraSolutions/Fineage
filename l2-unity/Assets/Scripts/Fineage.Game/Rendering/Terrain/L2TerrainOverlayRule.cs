using UnityEngine;

/// <summary>
/// The one rule for "this terrain overlay layer is on". Both the bake
/// (<c>TerrainConverter.GenerateMaterial</c>) and the runtime
/// (<c>L2TerrainLayerStack</c>) must ask here instead of each deciding on its own.
///
/// A layer paints only when it has both a diffuse and a mask, and — when the baked
/// arrays are bound — only when its slice exists in both arrays. Anything else is off.
/// The bake writes <c>_Layer_N_Enabled</c> from this rule, so the flag on the material
/// and the draw path cannot disagree; if they do, the runtime logs the tile by name
/// instead of dropping the layer quietly.
/// </summary>
public static class L2TerrainOverlayRule
{
    /// <summary>Overlay slots that carry a <c>_Layer_N_Enabled</c> toggle in the base shader.</summary>
    public const int ToggleSlotCount = 9;

    /// <summary>Two 2D layer slots: the layer paints when both are bound.</summary>
    public static bool IsEnabled(Texture diffuse, Texture mask)
    {
        return diffuse != null && mask != null;
    }

    /// <summary>Array path: the layer paints when its slice exists in both arrays.</summary>
    public static bool IsEnabled(Texture2DArray layers, Texture2DArray masks, int slice)
    {
        if (layers == null || masks == null || slice < 0)
            return false;
        return slice < layers.depth && slice < masks.depth;
    }

    /// <summary>Slice index of overlay layer <paramref name="layer"/> (layer i is slice i-1).</summary>
    public static int SliceOf(int layer)
    {
        return layer - 1;
    }
}
