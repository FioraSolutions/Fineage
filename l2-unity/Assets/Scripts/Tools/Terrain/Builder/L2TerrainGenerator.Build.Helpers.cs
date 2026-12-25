#if (UNITY_EDITOR) 
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public partial class L2TerrainGenerator
{
    /// <summary>
    /// Validates every paintable UV layer, its texture reference stem, and its persistent diffuse asset
    /// BEFORE any TerrainLayer or TerrainData asset is created or overwritten on disk.
    /// </summary>
    public static void ValidateUVLayersBeforeWrite(string mapID, L2TerrainInfo terrainInfo)
    {
        if (terrainInfo == null || terrainInfo.uvLayers == null)
        {
            string msg = "[Interlude terrain] " + mapID + ": TerrainInfo uvLayers missing.";
            Debug.LogError(msg);
            throw new InvalidOperationException(msg);
        }
        List<L2TerrainLayer> painted = SelectPaintableLayers(mapID, terrainInfo.uvLayers, out List<int> sourceIndices);
        for (int k = 0; k < painted.Count; k++)
        {
            L2TerrainLayer uvl = painted[k];
            int slot = sourceIndices[k];
            LayerTextureStem(mapID, uvl, slot);
            if (!TextureUtils.IsTerrainLayerDiffuseUnspecified(uvl.diffuseTextureRef))
            {
                TextureUtils.ResolveTerrainLayerDiffuseAsset(
                    uvl.diffuseTextureRef, uvl.texture, "Tile " + mapID + " UV layer " + slot + " diffuse");
            }
        }
    }

    public void GenerateUVLayers(string mapID, TerrainData terrainData, L2TerrainInfo terrainInfo, TerrainGridSpec grid) {
        List<L2TerrainLayer> painted = SelectPaintableLayers(mapID, terrainInfo.uvLayers, out List<int> sourceIndices);

        // Layer identity is the dump slot, not the position in this list: TerrainInfo declares
        // Layers[32] and the writer names both the asset and the alphamap channel by sourceIndex.
        TerrainLayer[] terrainLayers = new TerrainLayer[painted.Count];
        for (int k = 0; k < painted.Count; k++)
            terrainLayers[k] = WriteTerrainLayer(mapID, painted[k], sourceIndices[k]);

        terrainData.terrainLayers = terrainLayers;

        // Flip vertically
        Texture2D[] flippedAlphaMaps = new Texture2D[painted.Count];
        for (int k = 0; k < painted.Count; k++) {
            if (painted[k].alphaMap != null)
                flippedAlphaMaps[k] = TextureUtils.FlipTextureVertically(painted[k].alphaMap);
        }

        // TerrainData alphamap texel (x,y) sits at sheet fraction (x+0.5)/size; the
        // AlphaMap of that layer is sampled at the texel centre its own size puts there.
        // Same law as TerrainGridSpec.MaskUv / L2_TerrainSplatUv, not a 256/257 fudge.
        int layers = painted.Count;
        float[,,] map = new float[terrainData.alphamapWidth, terrainData.alphamapHeight, layers];
        for (int y = 0; y < terrainData.alphamapHeight; y++) {
            for (int x = 0; x < terrainData.alphamapWidth; x++) {
                for (int i = 0; i < layers; i++)
                    map[x, y, i] = 0;

                float remainingWeight = 1; // keep track of the remaining weight available

                for (int i = layers - 1; i >= 0; i--) {
                    float u = (x + 0.5f) / terrainData.alphamapWidth;
                    float v = (y + 0.5f) / terrainData.alphamapHeight;

                    float weight = 0;

                    if (flippedAlphaMaps[i] != null) {
                        Vector2 maskUv = grid.MaskUv(
                            new Vector2(u, v), flippedAlphaMaps[i].width, flippedAlphaMaps[i].height);
                        float maskValue = flippedAlphaMaps[i].GetPixelBilinear(maskUv.x, maskUv.y).grayscale;

                        // Calculate the weight for this layer, ensuring that it doesn't exceed the remaining available weight
                        weight = Mathf.Min(maskValue, remainingWeight);
                    }

                    map[x, y, i] = weight;

                    // Subtract the weight assigned to this layer from the remaining available weight
                    remainingWeight -= weight;
                }
            }

            terrainData.SetAlphamaps(0, 0, map);
        }
    }

    /// <summary>
    /// The official layers this tile actually paints, in dump order, with their original slots.
    ///
    /// UE2 draws a layer only when it has both a texture and a weight mask, so a slot with
    /// <c>Texture=None</c> or <c>AlphaMap=none</c> paints nothing and is dropped — but only if it sits
    /// at the tail. Dropping a slot that has painted slots after it would shift every later alphamap
    /// channel, so that case throws with the tile and slot instead.
    /// </summary>
    private static List<L2TerrainLayer> SelectPaintableLayers(
        string mapID,
        IList<L2TerrainLayer> uvLayers,
        out List<int> sourceIndices)
    {
        List<int> usedPositions = new List<int>(uvLayers.Count);
        List<int> emptyPositions = new List<int>(uvLayers.Count);
        List<int> masklessPositions = new List<int>(uvLayers.Count);

        for (int pos = 0; pos < uvLayers.Count; pos++)
        {
            L2TerrainLayer layer = uvLayers[pos];
            if (layer.texture == null)
            {
                if (layer.alphaMap != null)
                {
                    string refText = string.IsNullOrEmpty(layer.diffuseTextureRef)
                        ? "(unknown)"
                        : layer.diffuseTextureRef.Trim();
                    string message =
                        "Tile " + mapID + " UV layer " + layer.sourceIndex + " has an AlphaMap but no diffuse "
                        + "texture (ref=" + refText + ", assetPath=" + TextureUtils.GetTexturePath(refText) + "). "
                        + "Half a layer cannot be painted; re-run the terrain texture extract instead of "
                        + "letting the bake invent the missing side.";
                    Debug.LogError(message);
                    throw new InvalidOperationException(message);
                }

                emptyPositions.Add(pos);
                continue;
            }

            if (layer.alphaMap == null)
            {
                masklessPositions.Add(pos);
                continue;
            }

            usedPositions.Add(pos);
        }

        RefuseMidSheetGap(mapID, uvLayers, usedPositions, emptyPositions, "no texture");
        RefuseMidSheetGap(mapID, uvLayers, usedPositions, masklessPositions, "texture but AlphaMap=none");

        LogDroppedTail(mapID, uvLayers, emptyPositions, "an empty slot (no texture)");
        LogDroppedTail(mapID, uvLayers, masklessPositions,
            "a texture with AlphaMap=none, which paints nothing without a weight map");

        var painted = new List<L2TerrainLayer>(usedPositions.Count);
        sourceIndices = new List<int>(usedPositions.Count);
        for (int i = 0; i < usedPositions.Count; i++)
        {
            L2TerrainLayer layer = uvLayers[usedPositions[i]];
            painted.Add(layer);
            sourceIndices.Add(layer.sourceIndex);
        }

        return painted;
    }

    /// <summary>
    /// A dropped slot is only safe at the tail. If a painted slot exists after it, every alphamap
    /// channel from that point shifts by one and the ground paints with the wrong texture, so the
    /// bake stops and names the tile and slot instead of guessing.
    /// </summary>
    private static void RefuseMidSheetGap(
        string mapID,
        IList<L2TerrainLayer> uvLayers,
        List<int> usedPositions,
        List<int> droppedPositions,
        string reason)
    {
        for (int i = 0; i < droppedPositions.Count; i++)
        {
            int pos = droppedPositions[i];
            for (int j = 0; j < usedPositions.Count; j++)
            {
                if (usedPositions[j] < pos)
                    continue;

                string message =
                    "Tile " + mapID + " UV layer " + uvLayers[pos].sourceIndex + " has " + reason
                    + " but layer " + uvLayers[usedPositions[j]].sourceIndex + " after it is painted. "
                    + "Dropping the empty slot would shift every later alphamap channel; fix the layer "
                    + "data instead of letting the bake repaint the tile with the wrong textures.";
                Debug.LogError(message);
                throw new InvalidOperationException(message);
            }
        }
    }

    private static void LogDroppedTail(
        string mapID,
        IList<L2TerrainLayer> uvLayers,
        List<int> droppedPositions,
        string reason)
    {
        for (int i = 0; i < droppedPositions.Count; i++)
        {
            Debug.Log("[Interlude terrain] " + mapID + " layer slot "
                + uvLayers[droppedPositions[i]].sourceIndex + " is " + reason + "; not painted.");
        }
    }

    /// <summary>
    /// Writes the layer asset in place when it already exists. CreateAsset on an existing path mints a
    /// new GUID, which severs every TerrainData that referenced the old asset; mutating and marking the
    /// loaded asset dirty keeps the GUID, so a rebake does not disconnect the tile.
    /// </summary>
    private static TerrainLayer WriteTerrainLayer(string mapID, L2TerrainLayer uvLayer, int sourceIndex)
    {
        string stem = LayerTextureStem(mapID, uvLayer, sourceIndex);
        string savePath = Path.Combine(
                L2InterludeMapPaths.TerrainAssetFolder(mapID),
                mapID + "_layer_" + sourceIndex + "_" + stem + ".asset")
            .Replace('\\', '/');

        TerrainLayer terrainLayer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(savePath);
        bool isNew = terrainLayer == null;
        if (isNew)
            terrainLayer = new TerrainLayer();

        string diffuseContext = "Tile " + mapID + " UV layer " + sourceIndex + " diffuse";
        if (TextureUtils.IsTerrainLayerDiffuseUnspecified(uvLayer.diffuseTextureRef))
        {
            terrainLayer.diffuseTexture = null;
        }
        else
        {
            Texture2D diffuseAsset = TextureUtils.ResolveTerrainLayerDiffuseAsset(
                uvLayer.diffuseTextureRef, uvLayer.texture, diffuseContext);
            terrainLayer.diffuseTexture = diffuseAsset;
        }
        terrainLayer.metallic = 0;
        terrainLayer.specular = Color.black;
        terrainLayer.smoothness = 0;
        terrainLayer.tileOffset = Vector2.zero;
        terrainLayer.tileSize = new Vector2(uvLayer.uScale, uvLayer.vScale)
            * L2TerrainGeneratorTool.UV_TILE_SIZE;

        if (isNew)
            AssetDatabase.CreateAsset(terrainLayer, savePath);
        else
            EditorUtility.SetDirty(terrainLayer);

        return terrainLayer;
    }

    /// <summary>
    /// File stem of the layer's diffuse texture, taken from the Unreal reference
    /// (<c>Texture'T_Dion.DI_S2'</c> → <c>DI_S2</c>) rather than from <c>Texture2D.name</c>, which is
    /// empty for textures loaded through the raw-bytes fallback. A reference that does not parse, or an
    /// asset that is not on disk, stops the bake by tile and slot instead of producing an unnamed file.
    /// </summary>
    private static string LayerTextureStem(string mapID, L2TerrainLayer uvLayer, int sourceIndex)
    {
        string refText = uvLayer.diffuseTextureRef ?? string.Empty;
        int quote = refText.IndexOf('\'');
        int dot = refText.LastIndexOf('.');
        int endQuote = refText.LastIndexOf('\'');

        if (quote < 0 || dot <= quote || endQuote <= dot + 1)
        {
            string message =
                "Tile " + mapID + " UV layer " + sourceIndex + " has no texture reference (ref='" + refText
                + "'). The TerrainLayer asset is named from that reference; the bake stops instead of "
                + "writing a file whose name carries no texture.";
            Debug.LogError(message);
            throw new InvalidOperationException(message);
        }

        string stem = refText.Substring(dot + 1, endQuote - dot - 1);
        string assetPath = TextureUtils.GetTexturePath(refText);
        if (string.IsNullOrEmpty(assetPath)
            || !File.Exists(Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath))))
        {
            string message =
                "Tile " + mapID + " UV layer " + sourceIndex + " diffuse texture '" + stem + "' is not on disk "
                + "(ref=" + refText + ", assetPath=" + assetPath + "). Re-run the terrain texture extract; "
                + "the bake stops instead of naming a layer after a texture that does not exist.";
            Debug.LogError(message);
            throw new InvalidOperationException(message);
        }

        return stem;
    }
}
#endif
