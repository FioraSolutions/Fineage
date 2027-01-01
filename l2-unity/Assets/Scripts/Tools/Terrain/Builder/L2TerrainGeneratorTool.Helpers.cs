#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public partial class L2TerrainGeneratorTool : MonoBehaviour
{
    public static Terrain GenerateTerrainForMap(string mapName) {
        List<MapGenerationData> mapsToGenerate = new List<MapGenerationData>();
        MapGenerationData data = new MapGenerationData();
        data.mapName = mapName;
        data.generateDecoLayers = true;
        data.generateUVLayers = true;
        data.generateHeightmaps = true;
        data.generateStaticMeshes = false;
        data.generationMode = GenerationMode.Generate;
        mapsToGenerate.Add(data);
        return GenerateMap(mapsToGenerate);
    }

    public static void ValidateTileStaticMeshT3dBeforeWrite(string mapName, IL2Ue2StaticMeshCollisionIndex index = null) {
        string t3dPath = StaticMeshUtils.GetT3DPath(mapName);
        if (!File.Exists(t3dPath))
        {
            throw new FileNotFoundException(
                "[StaticMeshCollider] pre-write validation failed for " + mapName + ": missing t3d at '" + t3dPath + "'",
                t3dPath);
        }
        L2TerrainInfo parsed = L2T3DInfoParser.LoadStaticMeshInfo(t3dPath);
        if (parsed == null || parsed.staticMeshes == null)
        {
            throw new InvalidDataException(
                "[StaticMeshCollider] pre-write validation failed for " + mapName + ": could not parse StaticMeshActors from '" + t3dPath + "'");
        }
        IL2Ue2StaticMeshCollisionIndex resolvedIndex = index ?? L2Ue2StaticMeshCollisionIndex.Default;
        foreach (L2StaticMesh actor in parsed.staticMeshes) {
            if (actor == null || string.IsNullOrEmpty(actor.staticMesh))
                continue;
            L2StaticMeshColliderBake.ValidateTileActorFlagsBeforeWrite(
                mapName,
                actor.actorName,
                actor.staticMesh,
                actor.collision,
                resolvedIndex);
        }
    }

    public static void GenerateStaticMeshesForMap(string mapName, float meshLocalYawFixDegrees) {
        L2TileStaticMeshAssetPreflight.ValidateUnityAssetsOrThrow(mapName);
        ValidateTileStaticMeshT3dBeforeWrite(mapName);
        List<MapGenerationData> mapsToGenerate = new List<MapGenerationData>();
        MapGenerationData data = new MapGenerationData();
        data.mapName = mapName;
        data.generateDecoLayers = false;
        data.generateUVLayers = false;
        data.generateHeightmaps = false;
        data.generateStaticMeshes = true;
        data.meshLocalYawFixDegrees = meshLocalYawFixDegrees;
        data.meshLocalYawFixSpecified = true;
        data.generationMode = GenerationMode.Generate;
        mapsToGenerate.Add(data);
        GenerateMap(mapsToGenerate);
    }

    private static Terrain GenerateMap(List<MapGenerationData> mapsToGenerate) {
        L2TerrainGenerator generator = new L2TerrainGenerator();
        terrainInfos = new List<L2TerrainInfo>();
        terrains = new List<Terrain>();
        terrainsDict = new Dictionary<string, Terrain>();

        Terrain lastTerrain = null;
        for (int i = 0; i < mapsToGenerate.Count; i++) {

            if (!mapsToGenerate[i].enabled) {
                continue;
            }

            L2TerrainInfo terrainInfo = L2T3DInfoParser.LoadMetadata(mapsToGenerate[i].mapName);
            terrainInfos.Add(terrainInfo);

            Terrain terrain = generator.InstantiateTerrain(mapsToGenerate[i], terrainInfo);

            terrains.Add(terrain);
            lastTerrain = terrain;

            terrainsDict.Add(mapsToGenerate[i].mapName, terrain);
        }

        // generator.StitchTerrainSeams(terrainsDict);
        //   generator.StitchTerrainSeams(terrainsDict);
        return lastTerrain;
    }
}
#endif
