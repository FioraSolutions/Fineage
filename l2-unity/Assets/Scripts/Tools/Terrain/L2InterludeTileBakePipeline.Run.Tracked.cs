#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static partial class L2InterludeTileBakePipeline
{
    public static L2InterludeTileBakeTrackedResult RunSingleTileTracked(
        string tileId,
        L2InterludeBakeStep steps,
        bool runPreflight = true)
    {
        L2InterludeBakeStep expanded = ResolveStepsWithDependencies(steps);
        var result = new L2InterludeTileBakeTrackedResult { tileId = tileId };

        if (runPreflight && !TryPreflight(tileId, expanded, out string preflightError))
        {
            result.preflightFailed = true;
            result.success = false;
            result.log.Add("PREFLIGHT: " + preflightError);
            foreach (L2InterludeBakeStep ordered in CanonicalStepOrder)
            {
                result.steps.Add(new L2InterludeTileBakeStepOutcome
                {
                    step = ordered,
                    state = L2InterludeTileBakeStepRunState.SkippedNotRun,
                    detail = "preflight failed",
                });
            }

            return result;
        }

        bool anyFailed = false;
        foreach (L2InterludeBakeStep ordered in CanonicalStepOrder)
        {
            if ((expanded & ordered) == 0)
            {
                result.steps.Add(new L2InterludeTileBakeStepOutcome
                {
                    step = ordered,
                    state = L2InterludeTileBakeStepRunState.SkippedNotRun,
                });
                continue;
            }

            if (!TryRunStep(tileId, ordered, out string detail, out bool succeeded))
            {
                anyFailed = true;
                result.steps.Add(new L2InterludeTileBakeStepOutcome
                {
                    step = ordered,
                    state = L2InterludeTileBakeStepRunState.Failed,
                    detail = detail,
                });
                result.log.Add(ordered + " ERROR: " + detail);
                continue;
            }

            result.steps.Add(new L2InterludeTileBakeStepOutcome
            {
                step = ordered,
                state = L2InterludeTileBakeStepRunState.Succeeded,
                detail = string.IsNullOrEmpty(detail) ? null : detail,
            });
            if (!string.IsNullOrEmpty(detail))
                result.log.Add(ordered + ": " + detail);
        }

        result.success = !anyFailed;
        return result;
    }

    static bool TryRunStep(string tileId, L2InterludeBakeStep step, out string detail, out bool succeeded)
    {
        detail = null;
        succeeded = false;
        try
        {
            switch (step)
            {
                case L2InterludeBakeStep.ImportBrushTextures:
                    return TryImportBrushTextures(tileId, out detail, out succeeded);
                case L2InterludeBakeStep.ImportStaticMeshes:
                    return TryImportStaticMeshes(tileId, out detail, out succeeded);
                case L2InterludeBakeStep.GenerateMaterials:
                    RunGlobalGenerateMaterials();
                    succeeded = true;
                    detail = "global Shnok/2 materials";
                    return true;
                case L2InterludeBakeStep.GenerateStaticMeshScene:
                    return TryGenerateStaticMeshScene(tileId, out detail, out succeeded);
                case L2InterludeBakeStep.BindStaticMeshMaterials:
                    return TryBindStaticMeshMaterials(tileId, out detail, out succeeded);
                case L2InterludeBakeStep.StaticMeshColliders:
                    return TryStaticMeshColliders(tileId, out detail, out succeeded);
                case L2InterludeBakeStep.WaterVolumes:
                    return TryWaterVolumes(tileId, out detail, out succeeded);
                case L2InterludeBakeStep.GenerateTerrain:
                    return TryGenerateTerrain(tileId, out detail, out succeeded);
                case L2InterludeBakeStep.BuildBrushes:
                    return TryBuildBrushes(tileId, out detail, out succeeded);
                case L2InterludeBakeStep.BuildSkyBackdrop:
                    return TryBuildSkyBackdrop(tileId, out detail, out succeeded);
                case L2InterludeBakeStep.ImportAmbientSounds:
                    return TryImportAmbientSounds(tileId, out detail, out succeeded);
                case L2InterludeBakeStep.BuildAmbientSounds:
                    return TryBuildAmbientSounds(tileId, out detail, out succeeded);
                case L2InterludeBakeStep.ConvertTerrainToMesh:
                    return TryConvertTerrainToMesh(tileId, out detail, out succeeded);
                case L2InterludeBakeStep.GenerateDecoLayerMesh:
                    return TryGenerateDecoLayerMesh(tileId, out detail, out succeeded);
                case L2InterludeBakeStep.BuildCameras:
                    return TryBuildCameras(tileId, out detail, out succeeded);
                case L2InterludeBakeStep.BuildTileScene:
                    return TryBuildTileScene(tileId, out detail, out succeeded);
                default:
                    detail = "step not implemented in tracked runner: " + step;
                    return false;
            }
        }
        catch (Exception ex)
        {
            detail = ex.Message;
            Debug.LogException(ex);
            return false;
        }
    }

    static string RequireT3d(string tileId) => L2InterludeMapPaths.RequireT3dAbsolutePath(tileId);

    static bool TryImportBrushTextures(string tileId, out string detail, out bool succeeded)
    {
        string brushesJson = Path.GetFullPath(Path.Combine(
            Application.dataPath, "..", L2InterludeMapPaths.BrushesJsonAssetPath(tileId)));
        if (!File.Exists(brushesJson))
        {
            succeeded = true;
            detail = "Brushes.json missing; skipped brush texture import";
            return true;
        }

        L2JSONBrushImporter.ImportBrushTexturesFromJson(brushesJson, false);
        succeeded = true;
        detail = "Import brush textures from Brushes.json";
        return true;
    }

    static bool TryImportStaticMeshes(string tileId, out string detail, out bool succeeded)
    {
        string t3dAbs = RequireT3d(tileId);
        L2T3DStaticMeshImporter.ImportFromT3d(t3dAbs, false);
        succeeded = true;
        detail = "Import static mesh FBX/textures from t3d list";
        return true;
    }

    static bool TryGenerateStaticMeshScene(string tileId, out string detail, out bool succeeded)
    {
        L2TerrainGeneratorTool.GenerateStaticMeshesForMap(
            tileId,
            L2MapStaticMeshBuilder.InterludeMeshLocalYawFixDegrees);
        SaveScenePrefab(tileId, "StaticMeshes", "StaticMeshes.prefab");
        succeeded = true;
        detail = "Shnok/3 static mesh scene";
        return true;
    }

    static bool TryBindStaticMeshMaterials(string tileId, out string detail, out bool succeeded)
    {
        if (BindStaticMeshMaterialsImpl == null)
        {
            detail = "BindStaticMeshMaterialsImpl hook not registered";
            succeeded = false;
            return false;
        }

        var matLog = new List<string>();
        succeeded = BindStaticMeshMaterialsImpl(tileId, matLog);
        detail = matLog.Count > 0 ? string.Join("; ", matLog) : null;
        return succeeded;
    }

    static bool TryStaticMeshColliders(string tileId, out string detail, out bool succeeded)
    {
        if (RunStaticMeshCollidersImpl == null)
        {
            detail = "RunStaticMeshCollidersImpl hook not registered";
            succeeded = false;
            return false;
        }

        detail = RunStaticMeshCollidersImpl(tileId);
        succeeded = true;
        return true;
    }

    static bool TryWaterVolumes(string tileId, out string detail, out bool succeeded)
    {
        if (RunWaterVolumesImpl == null)
        {
            detail = "RunWaterVolumesImpl hook not registered";
            succeeded = false;
            return false;
        }

        detail = RunWaterVolumesImpl(tileId);
        succeeded = true;
        return true;
    }

    static bool TryGenerateTerrain(string tileId, out string detail, out bool succeeded)
    {
        Terrain terrain = L2TerrainGeneratorTool.GenerateTerrainForMap(tileId);
        if (terrain == null)
        {
            detail = "Terrain generation returned null";
            succeeded = false;
            return false;
        }

        SaveTerrainPrefab(tileId, terrain.gameObject);
        succeeded = true;
        detail = "Shnok/4 terrain + UnityTerrain prefab";
        return true;
    }

    static bool TryBuildBrushes(string tileId, out string detail, out bool succeeded)
    {
        string t3dAbs = RequireT3d(tileId);
        GameObject brushes = L2BrushBuilder.BuildBrushesFromT3d(t3dAbs);
        if (brushes == null)
        {
            detail = "brush build returned null";
            succeeded = false;
            return false;
        }

        SaveScenePrefab(tileId, brushes, "Brushes.prefab");
        UnityEngine.Object.DestroyImmediate(brushes);
        succeeded = true;
        detail = "Shnok/5 brushes";
        return true;
    }

    static bool TryBuildSkyBackdrop(string tileId, out string detail, out bool succeeded)
    {
        string t3dAbs = RequireT3d(tileId);
        GameObject sky = L2BrushBuilder.BuildSkyFromT3d(t3dAbs);
        SaveScenePrefab(tileId, sky, "SkyBackdrop.prefab");
        UnityEngine.Object.DestroyImmediate(sky);
        succeeded = true;
        detail = "UE2 PF_FakeBackdrop sky shell";
        return true;
    }

    static bool TryImportAmbientSounds(string tileId, out string detail, out bool succeeded)
    {
        string t3dAbs = RequireT3d(tileId);
        L2JSONAmbientSoundImporter.ImportFromT3d(t3dAbs);
        succeeded = true;
        detail = "Shnok/9 ambient sound file copy";
        return true;
    }

    static bool TryBuildAmbientSounds(string tileId, out string detail, out bool succeeded)
    {
        string t3dAbs = RequireT3d(tileId);
        GameObject sounds = L2AmbientSoundBuilder.BuildAmbientSoundsFromT3d(t3dAbs);
        if (sounds == null)
        {
            detail = "ambient sound build returned null";
            succeeded = false;
            return false;
        }

        SaveScenePrefab(tileId, sounds, tileId + "_AmbientSounds.prefab");
        UnityEngine.Object.DestroyImmediate(sounds);
        succeeded = true;
        detail = "Shnok/9.1 ambient sounds prefab";
        return true;
    }

    static bool TryConvertTerrainToMesh(string tileId, out string detail, out bool succeeded)
    {
        if (!TerrainConverter.ConvertTerrainToMeshForMap(tileId))
        {
            detail = "terrain prefab missing or conversion failed";
            succeeded = false;
            return false;
        }

        succeeded = true;
        detail = "Shnok/6 terrain mesh";
        return true;
    }

    static bool TryGenerateDecoLayerMesh(string tileId, out string detail, out bool succeeded)
    {
        if (!TerrainConverter.GenerateDecoLayerMeshForMap(tileId))
        {
            detail = "terrain prefab or t3d missing for deco layer";
            succeeded = false;
            return false;
        }

        succeeded = true;
        detail = "Shnok/7 deco layer";
        return true;
    }

    static bool TryBuildCameras(string tileId, out string detail, out bool succeeded)
    {
        string t3dAbs = RequireT3d(tileId);
        GameObject cameras = L2CameraBuilder.BuildCamerasFromT3d(t3dAbs);
        if (cameras == null)
        {
            detail = "camera build returned null";
            succeeded = false;
            return false;
        }

        SaveScenePrefab(tileId, cameras, "Cameras.prefab");
        UnityEngine.Object.DestroyImmediate(cameras);
        succeeded = true;
        detail = "Shnok/8 cameras";
        return true;
    }

    static bool TryBuildTileScene(string tileId, out string detail, out bool succeeded)
    {
        if (BuildTileSceneImpl == null)
        {
            detail = "BuildTileSceneImpl hook not registered";
            succeeded = false;
            return false;
        }

        succeeded = BuildTileSceneImpl(tileId);
        detail = succeeded ? "tile prefab verified" : "tile prefab verify failed";
        return succeeded;
    }
}
#endif