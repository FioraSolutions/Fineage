#if (UNITY_EDITOR) 
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public partial class L2TerrainGenerator
{
    public void GenerateUVLayers(string mapID, TerrainData terrainData, L2TerrainInfo terrainInfo, TerrainGridSpec grid) {
        // Create terrain layers
        TerrainLayer[] terrainLayers = new TerrainLayer[terrainInfo.uvLayers.Count];
        terrainData.terrainLayers = new TerrainLayer[terrainInfo.uvLayers.Count];

        for (int i = 0; i < terrainInfo.uvLayers.Count; i++) {
            L2TerrainLayer uvLayer = terrainInfo.uvLayers[i];
            Texture2D diffuse = uvLayer.texture;
            if (diffuse == null) {
                string refText = string.IsNullOrEmpty(uvLayer.diffuseTextureRef) ? "(unknown)" : uvLayer.diffuseTextureRef.Trim();
                string assetPath = string.IsNullOrEmpty(refText) || refText == "(unknown)"
                    ? "?"
                    : TextureUtils.GetTexturePath(refText);
                string message =
                    $"Tile {mapID} UV layer {i} diffuse texture is missing (ref={refText}, assetPath={assetPath}). "
                    + "Re-run Phase A terrain texture extract or add the PNG under Assets/Resources/Data/Textures/.";
                Debug.LogError(message);
                throw new InvalidOperationException(message);
            }

            TerrainLayer terrainLayer = new TerrainLayer();
            terrainLayer.diffuseTexture = diffuse;
            terrainLayer.metallic = 0;
            terrainLayer.specular = Color.black;
            terrainLayer.smoothness = 0;
            //terrainLayer.smoothnessSource = TerrainLayerSmoothnessSource.Constant;
            terrainLayer.tileOffset = Vector2.zero;
            terrainLayer.tileSize = new Vector2(uvLayer.uScale, uvLayer.vScale) * L2TerrainGeneratorTool.MAP_SCALE * L2TerrainGeneratorTool.UV_TILE_SIZE;

            string savePath = Path.Combine(L2InterludeMapPaths.TerrainAssetFolder(mapID), mapID + "_layer_" + i + "_" + diffuse.name + ".asset");
            AssetDatabase.CreateAsset(terrainLayer, savePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            terrainLayers[i] = AssetDatabase.LoadAssetAtPath<TerrainLayer>(savePath);
        }

        // Set terrain layers to terrain data
        terrainData.terrainLayers = terrainLayers;

        // Flip vertically
        Texture2D[] flippedAlphaMaps = new Texture2D[terrainInfo.uvLayers.Count];
        for (int i = 0; i < terrainInfo.uvLayers.Count; i++) {
            if (terrainInfo.uvLayers[i].alphaMap != null) {
                flippedAlphaMaps[i] = TextureUtils.FlipTextureVertically(terrainInfo.uvLayers[i].alphaMap);
            }
        }

        // TerrainData alphamap texel (x,y) sits at sheet fraction (x+0.5)/size; the
        // AlphaMap of that layer is sampled at the texel centre its own size puts there.
        // Same law as TerrainGridSpec.MaskUv / L2_TerrainSplatUv, not a 256/257 fudge.
        int layers = terrainInfo.uvLayers.Count;
        float[,,] map = new float[terrainData.alphamapWidth, terrainData.alphamapHeight, layers];
        for (int y = 0; y < terrainData.alphamapHeight; y++) {
            for (int x = 0; x < terrainData.alphamapWidth; x++) {

                // Initialize all weights to zero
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
}
#endif