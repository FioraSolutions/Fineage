#if (UNITY_EDITOR) 
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public partial class L2TerrainGenerator
{
    public Terrain InstantiateTerrain(MapGenerationData generationData, L2TerrainInfo terrainInfo) {
        if (generationData == null)
            throw new ArgumentNullException(nameof(generationData));
        if (terrainInfo == null)
        {
            string msg = "[Interlude terrain] " + generationData.mapName + ": TerrainInfo metadata is null.";
            Debug.LogError(msg);
            throw new InvalidOperationException(msg);
        }

        string directoryPath = L2InterludeMapPaths.TerrainAssetFolder(generationData.mapName);

        if (generationData.generateStaticMeshes) {
            if (!Directory.Exists(directoryPath)) {
                Directory.CreateDirectory(directoryPath);
                AssetDatabase.Refresh();
            }

            if (!generationData.meshLocalYawFixSpecified) {
                throw new InvalidOperationException(
                    "[Terrain] " + generationData.mapName
                    + ": meshLocalYawFixDegrees was not set for static mesh generation; use "
                    + nameof(L2MapStaticMeshBuilder) + "." + nameof(L2MapStaticMeshBuilder.InterludeMeshLocalYawFixDegrees)
                    + " for Interlude tiles or "
                    + nameof(L2MapStaticMeshBuilder) + "." + nameof(L2MapStaticMeshBuilder.ShnokMeshLocalYawFixDegrees)
                    + " for legacy Shnok.");
            }

            GenerateStaticMeshes(terrainInfo, generationData.meshLocalYawFixDegrees);
        }

        if (!generationData.generateUVLayers && !generationData.generateHeightmaps) {
            return null;
        }

        // Pre-write validation: fail loud BEFORE creating or overwriting any existing UnityTerrain asset,
        // prefab, or TerrainLayer on disk so committed tile assets stay completely untouched on failure.
        L2Ue2Terrain.ValidateTerrainScale(terrainInfo.terrainScale, terrainInfo.mapName);

        TerrainGridSpec grid;
        try {
            grid = TerrainGridSpec.ReadHeightmap(terrainInfo.terrainMapPath, terrainInfo.mapName);
        } catch (Exception ex) {
            Debug.LogError(ex.Message);
            throw;
        }

        Vector3 locationUu = L2TerrainPlacement.RequireLocation(
            terrainInfo.mapName,
            L2InterludeMapPaths.TerrainInfo0AbsolutePath(terrainInfo.mapName),
            true,
            terrainInfo.location);

        if (generationData.generateUVLayers) {
            ValidateUVLayersBeforeWrite(terrainInfo.mapName, terrainInfo);
        }

        Vector3 terrainSizeUnity = L2Ue2Terrain.UnitySize(grid, terrainInfo.terrainScale, terrainInfo.mapName);
        Vector3 unityPos = L2Ue2Terrain.UnityCorner(
            locationUu,
            grid.SheetSizeUu(terrainInfo.terrainScale))
            * worldPositionOffset;

        // Build TerrainData in memory first (heightmap + size) before touching the asset path on disk.
        var terrainData = new TerrainData();
        terrainData.baseMapResolution = L2TerrainGeneratorTool.UV_LAYER_ALPHAMAP_SIZE;
        terrainData.alphamapResolution = L2TerrainGeneratorTool.UV_LAYER_ALPHAMAP_SIZE;
        terrainData.size = terrainSizeUnity;

        if (generationData.generateHeightmaps) {
            GenerateHeightmaps(terrainData, terrainInfo, grid);
            // Re-assert exact size after heightmapResolution assignment.
            terrainData.size = terrainSizeUnity;
        }

        if (!Directory.Exists(directoryPath)) {
            Directory.CreateDirectory(directoryPath);
            AssetDatabase.Refresh();
        }

        // All validation and heightmap generation succeeded. Persist the TerrainData asset BEFORE
        // GenerateUVLayers assigns terrainLayers/SetAlphamaps so Unity retains the alphamap weights.
        string savePath = Path.Combine(directoryPath, terrainInfo.mapName + ".asset");
        AssetDatabase.CreateAsset(terrainData, savePath);

        if (generationData.generateUVLayers) {
            GenerateUVLayers(terrainInfo.mapName, terrainData, terrainInfo, grid);
        }

        terrainData.size = terrainSizeUnity;
        EditorUtility.SetDirty(terrainData);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        TerrainData persistedData = AssetDatabase.LoadAssetAtPath<TerrainData>(savePath);
        GameObject terrainObj = Terrain.CreateTerrainGameObject(persistedData);
        terrainObj.name = terrainContainerName + terrainInfo.mapName;

        Terrain terrain = terrainObj.GetComponent<Terrain>();
        terrain.heightmapPixelError = 3;
        terrain.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        terrain.drawInstanced = true;
        terrain.detailObjectDistance = 150;
        terrain.terrainData = persistedData;

        terrain.transform.position = unityPos;
        terrain.transform.name = terrainInfo.mapName;

        return terrain;
    }
}
#endif
