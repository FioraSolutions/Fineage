#if (UNITY_EDITOR) 
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public partial class L2TerrainGenerator
{
    public Terrain InstantiateTerrain(MapGenerationData generationData, L2TerrainInfo terrainInfo) {
        string directoryPath = L2InterludeMapPaths.TerrainAssetFolder(generationData.mapName);
        // Create the directory if it doesn't exist
        if (!Directory.Exists(directoryPath)) {
            Directory.CreateDirectory(directoryPath);
            AssetDatabase.Refresh();
        }

        if (generationData.generateStaticMeshes) {
            if (!generationData.meshLocalYawFixSpecified) {
                throw new System.InvalidOperationException(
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

        // The sheet size is the heightmap size. Resolve it once and hand it to every
        // stage; a tile whose heightmap cannot be read fails here by name.
        TerrainGridSpec grid = TerrainGridSpec.ReadHeightmap(terrainInfo.terrainMapPath, terrainInfo.mapName);

        // Create the terrain object
        GameObject terrainObj = Terrain.CreateTerrainGameObject(new TerrainData());
        terrainObj.name = terrainContainerName + terrainInfo.mapName;

        // Get the Terrain component and TerrainData
        Terrain terrain = terrainObj.GetComponent<Terrain>();
        terrain.heightmapPixelError = 3;
        terrain.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        terrain.drawInstanced = true;
        terrain.detailObjectDistance = 150;

        TerrainData terrainData = terrain.terrainData;
        terrainData.baseMapResolution = L2TerrainGeneratorTool.UV_LAYER_ALPHAMAP_SIZE;
        terrainData.alphamapResolution = L2TerrainGeneratorTool.UV_LAYER_ALPHAMAP_SIZE;

        // Just to initialize
        terrainData.size = new Vector3(1015f, 603f, 1015f);

        // Save the terrainData asset
        string savePath = Path.Combine(directoryPath, terrainInfo.mapName + ".asset");
        AssetDatabase.CreateAsset(terrainData, savePath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // Assign the saved asset to the terrain object
        terrain.terrainData = AssetDatabase.LoadAssetAtPath<TerrainData>(savePath);

        if (generationData.generateUVLayers) {
            // Debug.Log(terrainInfo.mapName);
            // Debug.Log(terrainData);
            // Debug.Log(terrainInfo);
            GenerateUVLayers(terrainInfo.mapName, terrainData, terrainInfo, grid);
        }

        if (generationData.generateHeightmaps) {
            GenerateHeightmaps(terrainData, terrainInfo, grid);
        }

        float tx = terrainInfo.generatedSectorCounter * terrainInfo.terrainScale.y;
        float ty = terrainInfo.generatedSectorCounter * terrainInfo.terrainScale.z;
        float tz = terrainInfo.generatedSectorCounter * terrainInfo.terrainScale.x;
        terrainData.size = new Vector3(tx, ty, tz) * L2WorldUnits.UuToUnity;

        // Debug.Log("TerrainData Size:" + terrainData.size);

        Vector3 locationUu = L2TerrainPlacement.RequireLocation(
            terrainInfo.mapName,
            L2InterludeMapPaths.TerrainInfo0AbsolutePath(terrainInfo.mapName),
            true,
            terrainInfo.location);
        var unityPos = L2Ue2Terrain.UnityCorner(
            locationUu,
            terrainInfo.terrainScale,
            terrainInfo.generatedSectorCounter)
            * worldPositionOffset;

        terrain.transform.position = unityPos;
        terrain.transform.name = terrainInfo.mapName;

        return terrain;
    }
}
#endif