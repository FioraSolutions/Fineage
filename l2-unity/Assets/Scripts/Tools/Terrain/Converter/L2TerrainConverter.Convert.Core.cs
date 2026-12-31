#if (UNITY_EDITOR)
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

public partial class TerrainConverter
{
    internal static bool ConvertTerrainToMesh(L2TerrainInfo terrainInfo) {
        if (terrainInfo == null) {
            string msg = "[Interlude terrain] " + mapToConvert + ": terrainInfo is null; cannot convert terrain.";
            Debug.LogError(msg);
            throw new InvalidOperationException(msg);
        }
        L2Ue2Terrain.ValidateTerrainScale(terrainInfo.terrainScale, mapToConvert);

        currentTerrainInfo = terrainInfo;
        terrainToConvert = null;
        // The sheet size is the tile heightmap size, resolved once per bake. A tile whose
        // heightmap is unreadable fails here by name; no constant stands in for it.
        grid = TerrainGridSpec.ReadHeightmap(terrainInfo.terrainMapPath, mapToConvert);
        if (converterBakeHost != null)
            UnityEngine.Object.DestroyImmediate(converterBakeHost);
        converterBakeHost = new GameObject("_TerrainConverterBake_" + mapToConvert)
        {
            hideFlags = HideFlags.HideAndDontSave,
        };
        terrainToMesh = converterBakeHost.AddComponent<TerrainToMesh>();
        texture2DArrayGenerator = converterBakeHost.AddComponent<Texture2DArrayGenerator>();

        string saveFolder = Path.Combine("Assets", "Resources", "Data", "Maps", mapToConvert);
        if(saveAssets) {
            if(!Directory.Exists(saveFolder)) {
                Directory.CreateDirectory(saveFolder);
            }
        }

        bool terrainOk = true;
        GameObject terrainPrefabClone = null;
        bool needTerrainPrefab = convertTerrain || createMapSafenet;
        try {
            if (needTerrainPrefab) {
                GameObject map = L2InterludeMapPaths.LoadTerrainPrefab(mapToConvert);
                map = Instantiate(map);
                terrainPrefabClone = map;
                terrainToConvert = map.GetComponent<Terrain>();
                if (terrainToConvert == null) {
                    Debug.LogError("[Interlude terrain] " + mapToConvert + ": prefab has no Terrain");
                    terrainOk = false;
                }
            }

            if(terrainOk && convertTerrain) {
            // Build the mesh in memory FIRST so any mesh/scale/heightmap failure stops before
            // GenerateMaterial writes _Layer.asset or _Alphamap.asset to disk. Always destroy
            // destObject if an exception occurs so nothing leaks into the active scene.
                Material committedMat = null;
                if (!writeTerrainMaterial && saveAssets) {
                    string matPath = Path.Combine(saveFolder, mapToConvert + "_Mat.mat").Replace("\\", "/");
                    committedMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                    if (committedMat == null) {
                        throw new InvalidOperationException(
                            "[Interlude terrain] " + mapToConvert
                            + ": mesh-only rebake requires committed material at " + matPath);
                    }
                }

                if (writeTerrainMaterial)
                    EnsureBaseLayerReadyForMaterialWrite(mapToConvert, terrainInfo);

                GameObject destObject = null;
                try {
                destObject = GenerateMesh(terrainToConvert, committedMat, true, applyHoles: true);
                try {
                    Material terrainMat = committedMat;
                    if (writeTerrainMaterial) {
                        terrainMat = GenerateMaterial(saveFolder, terrainInfo);
                        if (terrainMat == null) {
                            throw new InvalidOperationException(
                                "[Interlude terrain] " + mapToConvert + ": terrain material was not built;"
                                + " see prior LogError for shader or layer assets.");
                        }

                        MeshRenderer destRenderer = destObject.GetComponent<MeshRenderer>();
                        if (destRenderer == null) {
                            throw new InvalidOperationException(
                                "[Interlude terrain] " + mapToConvert + ": terrain mesh has no MeshRenderer");
                        }
                        destRenderer.sharedMaterial = terrainMat;
                    }

                    if(saveAssets) {
                        // Persist heightmap mesh and bind it before prefab save; otherwise prefab
                        // keeps MeshFilter.m_Mesh {fileID:0} (runtime-only mesh) => white void.
                        Mesh savedMesh = SaveMesh(saveFolder, destObject, false);
                        if (savedMesh != null) {
                            destObject.GetComponent<MeshFilter>().sharedMesh = savedMesh;
                            MeshCollider mc = destObject.GetComponent<MeshCollider>();
                            if (mc != null) mc.sharedMesh = savedMesh;
                        }
                        if (writeTerrainMaterial) {
                            MeshRenderer destRenderer = destObject.GetComponent<MeshRenderer>();
                            Material persistedMat = SaveMaterial(saveFolder, terrainMat);
                            if (destRenderer != null)
                                destRenderer.sharedMaterial = persistedMat;
                        } else {
                            PatchRetailSplatGridOnCommittedMaterial(saveFolder, terrainInfo);
                            MeshRenderer destRenderer = destObject.GetComponent<MeshRenderer>();
                            if (destRenderer != null)
                                destRenderer.sharedMaterial = committedMat;
                        }
                        SaveTerrain(saveFolder, destObject);
                        UnityEngine.Object.DestroyImmediate(destObject);
                        destObject = null;
                    }
                } catch {
                    if (destObject != null)
                        UnityEngine.Object.DestroyImmediate(destObject);
                    throw;
                }
                } catch {
                    if (destObject != null)
                        UnityEngine.Object.DestroyImmediate(destObject);
                    throw;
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
        } catch {
            if (terrainPrefabClone != null)
                UnityEngine.Object.DestroyImmediate(terrainPrefabClone);
            terrainToConvert = null;
            throw;
        } finally {
            terrainToMesh = null;
            texture2DArrayGenerator = null;
            if (converterBakeHost != null)
            {
                UnityEngine.Object.DestroyImmediate(converterBakeHost);
                converterBakeHost = null;
            }
        }
    }
}
#endif
