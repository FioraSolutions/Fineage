#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Overlay diffuse <see cref="Texture2DArray"/> bake sizing (#2818): per-axis maximum of source
/// texture extents (UE2 USize/VSize via importer), matching the _Splatmaps mask law.
/// </summary>
public static class L2TerrainOverlayArrayBakePolicy
{
    public const string HolePlaceholderName = "InterludeMissingOverlayPlaceholder";

    /// <summary>
    /// Returns per-axis maximum source diffuse extent across overlays (skips hole placeholders).
    /// Logs <see cref="Debug.LogError"/> and returns false when any overlay failed validation.
    /// </summary>
    public static bool TryComputeMaxOverlayDiffuseExtent(
        Texture2D[] overlays,
        string mapLabel,
        out int maxWidth,
        out int maxHeight)
    {
        maxWidth = 0;
        maxHeight = 0;
        if (overlays == null || overlays.Length == 0)
            return true;

        bool ok = true;
        for (int i = 0; i < overlays.Length; i++)
        {
            Texture2D tex = overlays[i];
            if (tex == null)
            {
                Debug.LogError("[Interlude terrain] " + mapLabel + ": overlay slice " + i + " is null; _Layers array is not built.");
                ok = false;
                continue;
            }

            if (tex.name == HolePlaceholderName)
                continue;

            if (!TryGetOverlaySourceExtent(tex, mapLabel, i + 1, out int srcW, out int srcH))
            {
                ok = false;
                continue;
            }

            if (srcW > maxWidth) maxWidth = srcW;
            if (srcH > maxHeight) maxHeight = srcH;
        }

        if (ok && overlays.Length > 0 && (maxWidth <= 0 || maxHeight <= 0))
        {
            Debug.LogError("[Interlude terrain] " + mapLabel + ": max overlay diffuse extent is " + maxWidth + "x" + maxHeight + ".");
            ok = false;
        }

        return ok;
    }

    /// <summary>
    /// Source file dimensions (committed PNG mip 0), not Unity's post-maxTextureSize import size.
    /// </summary>
    public static bool TryGetOverlaySourceExtent(
        Texture2D texture,
        string mapLabel,
        int overlaySlotOneBased,
        out int sourceWidth,
        out int sourceHeight)
    {
        sourceWidth = 0;
        sourceHeight = 0;
        if (texture == null)
        {
            Debug.LogError("[Interlude terrain] " + mapLabel + " overlay slot " + overlaySlotOneBased + ": texture is null.");
            return false;
        }

        string path = AssetDatabase.GetAssetPath(texture);
        if (string.IsNullOrEmpty(path))
        {
            Debug.LogError("[Interlude terrain] " + mapLabel + " overlay slot " + overlaySlotOneBased
                + ": texture '" + texture.name + "' is not a persistent import; cannot resolve source extent.");
            return false;
        }

        if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
        {
            Debug.LogError("[Interlude terrain] " + mapLabel + " overlay slot " + overlaySlotOneBased
                + ": no TextureImporter for " + path + ".");
            return false;
        }

        importer.GetSourceTextureWidthAndHeight(out sourceWidth, out sourceHeight);
        if (sourceWidth <= 0 || sourceHeight <= 0)
        {
            Debug.LogError("[Interlude terrain] " + mapLabel + " overlay slot " + overlaySlotOneBased
                + ": source size " + sourceWidth + "x" + sourceHeight + " at " + path + ".");
            return false;
        }

        int importedW = texture.width;
        int importedH = texture.height;
        if (importedW < sourceWidth || importedH < sourceHeight)
        {
            Debug.LogError("[Interlude terrain] " + mapLabel + " overlay slot " + overlaySlotOneBased
                + ": importer shrunk diffuse '" + texture.name + "' at " + path + " from source "
                + sourceWidth + "x" + sourceHeight + " to imported " + importedW + "x" + importedH
                + " (maxTextureSize=" + importer.maxTextureSize + "). Fix import or re-extract before rebake.");
            return false;
        }

        return true;
    }

    /// <summary>Max extent required of a baked <c>_Layers</c> array for committed overlay sources on a tile.</summary>
    public static bool TryComputeRequiredLayerArraySizeForTile(
        string tileId,
        L2TerrainLayer[] slots,
        out int maxWidth,
        out int maxHeight)
    {
        maxWidth = 0;
        maxHeight = 0;
        if (slots == null)
            return true;

        string mapLabel = tileId;
        for (int s = 1; s < slots.Length; s++)
        {
            L2TerrainLayer layer = slots[s];
            if (L2TerrainSourceSlotRule.IsEmptyInSource(layer) || layer.alphaMap == null)
                continue;

            string refText = layer.diffuseTextureRef;
            if (TextureUtils.IsTerrainLayerDiffuseUnspecified(refText))
                continue;

            string path = TextureUtils.GetTexturePath(refText);
            Texture2D asset = string.IsNullOrEmpty(path)
                ? null
                : AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (asset == null)
                continue;

            if (!TryGetOverlaySourceExtent(asset, mapLabel, s, out int w, out int h))
                return false;
            if (w > maxWidth) maxWidth = w;
            if (h > maxHeight) maxHeight = h;
        }

        return true;
    }
}
#endif