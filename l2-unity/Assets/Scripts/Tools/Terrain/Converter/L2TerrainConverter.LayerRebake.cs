#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

public partial class TerrainConverter
{
    /// <summary>
    /// Rebakes only <c>_Layer.asset</c> in place and rebinds <c>_Layers</c> on the committed mat.
    /// Does not touch <c>_Alphamap.asset</c>, mesh, or prefab.
    /// </summary>
    public static bool RebakeLayerAssetForMap(string mapName)
    {
        if (!SystemInfo.SupportsTextureFormat(TextureFormat.BC7))
        {
            Debug.LogError("[TerrainLayerRebake] " + mapName + ": BC7 is not supported on this platform.");
            return false;
        }

        mapToConvert = mapName;
        L2TerrainInfo terrainInfo = L2TerrainInfoParser.ParseTerrainInfo0(mapName);
        if (terrainInfo == null)
        {
            Debug.LogError("[TerrainLayerRebake] " + mapName + ": no TerrainInfo0 metadata.");
            return false;
        }

        grid = TerrainGridSpec.ReadHeightmap(terrainInfo.terrainMapPath, mapName);
        string saveFolder = Path.Combine("Assets", "Resources", "Data", "Maps", mapName).Replace("\\", "/");
        string saveLayerPath = Path.Combine(saveFolder, mapName + "_Layer.asset").Replace("\\", "/");
        string matPath = Path.Combine(saveFolder, mapName + "_Mat.mat").Replace("\\", "/");

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            Debug.LogError("[TerrainLayerRebake] " + mapName + ": missing material at " + matPath);
            return false;
        }

        if (!TryCollectTightOverlayLayers(terrainInfo, out Texture2D[] layers))
            return false;

        if (layers.Length == 0)
        {
            Debug.LogError("[TerrainLayerRebake] " + mapName + ": no overlay layers to bake.");
            return false;
        }

        if (!L2TerrainOverlayArrayBakePolicy.TryComputeMaxOverlayDiffuseExtent(
                layers, mapName, out int layerMaxW, out int layerMaxH))
        {
            Debug.LogError("[TerrainLayerRebake] " + mapName + ": invalid overlay diffuse extents.");
            return false;
        }

        Texture2DArray persisted = L2TerrainLayerArrayBuilder.TryBuildAndPersistBc7Layers(
            saveLayerPath, mapName, layers, layerMaxW, layerMaxH);
        if (persisted == null)
        {
            Debug.LogError("[TerrainLayerRebake] " + mapName + ": BC7 _Layer.asset was not written; existing file left unchanged.");
            return false;
        }

        mat.SetTexture("_Layers", persisted);
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        Debug.Log("[TerrainLayerRebake] " + mapName + ": wrote " + saveLayerPath
            + " (" + persisted.width + "x" + persisted.height + "x" + persisted.depth + " " + persisted.format + ")");
        return true;
    }

    static bool TryCollectTightOverlayLayers(L2TerrainInfo terrainInfo, out Texture2D[] layers)
    {
        layers = Array.Empty<Texture2D>();
        L2TerrainLayer[] slots = L2TerrainSourceSlotRule.PlaceBySourceSlot(mapToConvert, terrainInfo.uvLayers);
        int slotCount = slots.Length;
        var alphaMaps = new Texture2D[Math.Max(slotCount - 1, 0)];
        layers = new Texture2D[Math.Max(slotCount - 1, 0)];

        for (int i = 0; i < slotCount; i++)
        {
            L2TerrainSourceSlotRule.SlotKind kind = L2TerrainSourceSlotRule.Classify(mapToConvert, slots, i);
            if (kind == L2TerrainSourceSlotRule.SlotKind.Empty
                || kind == L2TerrainSourceSlotRule.SlotKind.SkippedTrailingNoAlphaMap)
                continue;
            if (i > 0)
            {
                alphaMaps[i - 1] = slots[i].alphaMap;
                string overlayDiffuseContext = "Tile " + mapToConvert + " UV layer " + slots[i].sourceIndex + " diffuse";
                layers[i - 1] = TextureUtils.ResolveTerrainLayerDiffuseAsset(
                    slots[i].diffuseTextureRef, slots[i].texture, overlayDiffuseContext);
            }
        }

        int lastPaintable = -1;
        for (int i = 0; i < alphaMaps.Length; i++)
        {
            if (alphaMaps[i] != null && layers[i] != null)
                lastPaintable = i;
        }

        if (lastPaintable < 0)
            return true;

        var tightLayers = new Texture2D[lastPaintable + 1];
        int layerMaxW = 0, layerMaxH = 0;
        int maskW = 0, maskH = 0;
        for (int i = 0; i <= lastPaintable; i++)
        {
            if (layers[i] != null)
            {
                if (!L2TerrainOverlayArrayBakePolicy.TryGetOverlaySourceExtent(
                        layers[i], mapToConvert, i + 1, out int srcW, out int srcH))
                    return false;
                if (srcW > layerMaxW) layerMaxW = srcW;
                if (srcH > layerMaxH) layerMaxH = srcH;
            }

            if (alphaMaps[i] != null)
            {
                if (alphaMaps[i].width > maskW) maskW = alphaMaps[i].width;
                if (alphaMaps[i].height > maskH) maskH = alphaMaps[i].height;
            }
        }

        Texture2D holeLayer = null;
        for (int i = 0; i <= lastPaintable; i++)
        {
            tightLayers[i] = layers[i];
            if (tightLayers[i] == null)
            {
                if (holeLayer == null)
                    holeLayer = MakeIndexPlaceholderTexture(layerMaxW, layerMaxH);
                tightLayers[i] = holeLayer;
            }
        }

        layers = tightLayers;
        return true;
    }
}
#endif