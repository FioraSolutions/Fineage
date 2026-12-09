#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static partial class L2InterludeTileBakePipeline
{
    public static L2InterludeTileBakeResult RunSingleTile(string tileId, L2InterludeBakeStep steps)
    {
        L2InterludeTileBakeResult result = new L2InterludeTileBakeResult { tileId = tileId };

        try
        {
            // A baked tile always has its dump: the t3d is the only placement input, and every
            // committed tile carries one. A missing file is a broken bake input, not an empty
            // level, so this throws naming the tile and the path it expected instead of logging a
            // skip and carrying on (#2087 review point 5).
            string t3dAbs = L2InterludeMapPaths.RequireT3dAbsolutePath(tileId);
            string t3dAsset = L2InterludeMapPaths.T3dAssetPath(tileId);

            if ((steps & L2InterludeBakeStep.ImportBrushTextures) != 0)
            {
                string brushesJson = Path.GetFullPath(Path.Combine(Application.dataPath, "..", L2InterludeMapPaths.BrushesJsonAssetPath(tileId)));
                if (File.Exists(brushesJson))
                {
                    L2JSONBrushImporter.ImportBrushTexturesFromJson(brushesJson, false);
                    result.log.Add("Import brush textures from Brushes.json");
                }
                else
                {
                    result.log.Add("Skip brush textures: Brushes.json missing");
                }
            }

            if ((steps & L2InterludeBakeStep.ImportStaticMeshes) != 0)
            {
                // One bake input: the t3d the resolver located. The old actor-list fallback
                // (StaticMeshActorIndividuals.txt, and its misspelled copy) is gone with the
                // second dump path, and a tile without a t3d threw above.
                L2T3DStaticMeshImporter.ImportFromT3d(t3dAbs, false);
                result.log.Add("Import static mesh FBX/textures from t3d list");
            }

            if ((steps & L2InterludeBakeStep.GenerateMaterials) != 0)
            {
                L2MaterialBuilder.RunSetupMaterials();
                result.log.Add("Shnok/2 materials");
            }

            if ((steps & L2InterludeBakeStep.GenerateStaticMeshScene) != 0)
            {
                L2MapStaticMeshBuilder.MeshLocalYawFix = 90f; // +90 confirmed correct by visual check (bridge/ring)
                try { L2TerrainGeneratorTool.GenerateStaticMeshesForMap(tileId); }
                finally { L2MapStaticMeshBuilder.MeshLocalYawFix = 0f; }
                SaveScenePrefab(tileId, "StaticMeshes", "StaticMeshes.prefab");
                result.log.Add("Shnok/3 static mesh scene");
            }

            if ((steps & L2InterludeBakeStep.GenerateTerrain) != 0)
            {
                Terrain terrain = L2TerrainGeneratorTool.GenerateTerrainForMap(tileId);
                if (terrain != null)
                {
                    SaveTerrainPrefab(tileId, terrain.gameObject);
                    result.log.Add("Shnok/4 terrain + UnityTerrain prefab");
                }
                else
                {
                    result.log.Add("Terrain generation returned null");
                }
            }

            if ((steps & L2InterludeBakeStep.BuildBrushes) != 0)
            {
                GameObject brushes = L2BrushBuilder.BuildBrushesFromT3d(t3dAbs);
                if (brushes != null)
                {
                    SaveScenePrefab(tileId, brushes, "Brushes.prefab");
                    UnityEngine.Object.DestroyImmediate(brushes);
                    result.log.Add("Shnok/5 brushes");
                }
            }

            if ((steps & L2InterludeBakeStep.BuildSkyBackdrop) != 0)
            {
                GameObject sky = L2BrushBuilder.BuildSkyFromT3d(t3dAbs);
                SaveScenePrefab(tileId, sky, "SkyBackdrop.prefab");
                UnityEngine.Object.DestroyImmediate(sky);
                result.log.Add("UE2 PF_FakeBackdrop sky shell");
            }

            if ((steps & L2InterludeBakeStep.ImportAmbientSounds) != 0)
            {
                L2JSONAmbientSoundImporter.ImportFromT3d(t3dAbs);
                result.log.Add("Shnok/9 ambient sound file copy");
            }

            if ((steps & L2InterludeBakeStep.BuildAmbientSounds) != 0)
            {
                GameObject sounds = L2AmbientSoundBuilder.BuildAmbientSoundsFromT3d(t3dAbs);
                if (sounds != null)
                {
                    SaveScenePrefab(tileId, sounds, tileId + "_AmbientSounds.prefab");
                    UnityEngine.Object.DestroyImmediate(sounds);
                    result.log.Add("Shnok/9.1 ambient sounds prefab");
                }
            }

            if ((steps & L2InterludeBakeStep.ConvertTerrainToMesh) != 0)
            {
                if (TerrainConverter.ConvertTerrainToMeshForMap(tileId))
                {
                    result.log.Add("Shnok/6 terrain mesh");
                }
                else
                {
                    result.log.Add("Skip Shnok/6: terrain prefab missing");
                }
            }

            if ((steps & L2InterludeBakeStep.GenerateDecoLayerMesh) != 0)
            {
                if (TerrainConverter.GenerateDecoLayerMeshForMap(tileId))
                {
                    result.log.Add("Shnok/7 deco layer");
                }
                else
                {
                    result.log.Add("Skip Shnok/7: terrain prefab or t3d missing");
                }
            }

            if ((steps & L2InterludeBakeStep.BuildCameras) != 0)
            {
                GameObject cameras = L2CameraBuilder.BuildCamerasFromT3d(t3dAbs);
                if (cameras != null)
                {
                    SaveScenePrefab(tileId, cameras, "Cameras.prefab");
                    UnityEngine.Object.DestroyImmediate(cameras);
                    result.log.Add("Shnok/8 cameras");
                }
            }

            result.success = true;
        }
        catch (Exception ex)
        {
            result.success = false;
            result.log.Add("ERROR: " + ex.Message);
            Debug.LogException(ex);
        }

        return result;
    }
}
#endif
