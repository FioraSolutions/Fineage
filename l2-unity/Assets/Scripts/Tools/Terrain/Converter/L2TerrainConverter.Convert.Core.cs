#if (UNITY_EDITOR)
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

public partial class TerrainConverter
{
    static bool ConvertTerrainToMesh(L2TerrainInfo terrainInfo) {
        currentTerrainInfo = terrainInfo;
        terrainToConvert = null;
        // The sheet size is the tile heightmap size, resolved once per bake. A tile whose
        // heightmap is unreadable fails here by name; no constant stands in for it.
        grid = TerrainGridSpec.ReadHeightmap(
            terrainInfo == null ? null : terrainInfo.terrainMapPath, mapToConvert);
        terrainToMesh = new TerrainToMesh();
        texture2DArrayGenerator = new Texture2DArrayGenerator();

        string saveFolder = Path.Combine("Assets", "Resources", "Data", "Maps", mapToConvert);
        if(saveAssets) {
            if(!Directory.Exists(saveFolder)) {
                Directory.CreateDirectory(saveFolder);
            }
        }

        bool terrainOk = true;
        bool needTerrainPrefab = convertTerrain || createMapSafenet;
        if (needTerrainPrefab) {
            GameObject map = L2InterludeMapPaths.LoadTerrainPrefab(mapToConvert);
            map = Instantiate(map);
            terrainToConvert = map.GetComponent<Terrain>();
            if (terrainToConvert == null) {
                Debug.LogError("[Interlude terrain] " + mapToConvert + ": prefab has no Terrain");
                terrainOk = false;
            }
        }

        if(terrainOk && convertTerrain) {
            Material terrainMat = GenerateMaterial(saveFolder, terrainInfo);
            if (terrainMat == null) {
                throw new InvalidOperationException(
                    "[Interlude terrain] " + mapToConvert + ": terrain material was not built;"
                    + " see prior LogError for shader or layer assets.");
            }
            {
                GameObject destObject = GenerateMesh(terrainToConvert, terrainMat, true, applyHoles: true);

                if(saveAssets) {
                    // Persist heightmap mesh and bind it before prefab save; otherwise prefab
                    // keeps MeshFilter.m_Mesh {fileID:0} (runtime-only mesh) => white void.
                    Mesh savedMesh = SaveMesh(saveFolder, destObject, false);
                    if (savedMesh != null) {
                        destObject.GetComponent<MeshFilter>().sharedMesh = savedMesh;
                        MeshCollider mc = destObject.GetComponent<MeshCollider>();
                        if (mc != null) mc.sharedMesh = savedMesh;
                    }
                    Material persistedMat = SaveMaterial(saveFolder, terrainMat);
                    destObject.GetComponent<MeshRenderer>().sharedMaterial = persistedMat;
                    SaveTerrain(saveFolder, destObject);
                }
            }
        }

        if(terrainOk && createMapSafenet) {
            GameObject destObject = GenerateMesh(terrainToConvert, null, false, applyHoles: false);
            SaveMesh(saveFolder, destObject, true);
        }

        bool decoOk = true;
        if (convertDecoLayer)
            decoOk = L2DecoArchiveBake.WriteForMap(mapToConvert);

        if (terrainToConvert != null)
            terrainToConvert.gameObject.SetActive(false);
        return terrainOk && decoOk;
    }
}
#endif
