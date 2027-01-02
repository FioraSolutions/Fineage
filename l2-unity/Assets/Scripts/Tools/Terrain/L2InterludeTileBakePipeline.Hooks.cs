#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public static partial class L2InterludeTileBakePipeline
{
    /// <summary>Registered from Editor assembly (material bind, colliders, water, FMOD preflight).</summary>
    public static System.Func<string, L2InterludeBakeStep, string> PreflightEditorImpl;

    public static System.Func<string, List<string>, bool> BindStaticMeshMaterialsImpl;
    public static System.Func<string, (bool success, string log)> RunStaticMeshCollidersImpl;
    public static System.Func<string, (bool success, string log)> RunWaterVolumesImpl;
    public static System.Func<string, bool> BuildTileSceneImpl;

    public static bool TryPreflight(string tileId, L2InterludeBakeStep steps, out string error)
    {
        if (!TryPreflightCore(tileId, steps, out error))
            return false;

        if (PreflightEditorImpl == null)
        {
            error = "L2InterludeTileBakePipeline editor hooks are not registered (PreflightEditorImpl).";
            return false;
        }

        try
        {
            error = PreflightEditorImpl(tileId, steps);
        }
        catch (System.Exception ex)
        {
            error = ex.Message;
            return false;
        }

        return error == null;
    }

    internal static bool TryPreflightCore(string tileId, L2InterludeBakeStep steps, out string error)
    {
        error = null;
        if (steps == L2InterludeBakeStep.None)
        {
            error = "no bake steps selected";
            return false;
        }

        if (NeedsT3d(steps))
        {
            try
            {
                L2InterludeMapPaths.RequireT3dAbsolutePath(tileId);
            }
            catch (System.Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        if (NeedsUModelExport(steps))
        {
            if (!L2InterludeClientSettings.TryValidateUModelExportRoot(out error))
                return false;
        }

        if ((steps & L2InterludeBakeStep.GenerateStaticMeshScene) != 0)
        {
            if (!L2TileStaticMeshAssetPreflight.TryValidateUnityAssets(tileId, out error))
                return false;
        }

        L2InterludeBakeStep needsStaticMeshesPrefab =
            L2InterludeBakeStep.BindStaticMeshMaterials |
            L2InterludeBakeStep.StaticMeshColliders |
            L2InterludeBakeStep.WaterVolumes;
        if ((steps & needsStaticMeshesPrefab) != 0
            && (steps & L2InterludeBakeStep.GenerateStaticMeshScene) == 0)
        {
            string prefabAsset = L2InterludeMapPaths.StaticMeshesPrefabAssetPath(tileId);
            string prefabAbs = Path.GetFullPath(Path.Combine(Application.dataPath, "..", prefabAsset));
            if (!File.Exists(prefabAbs))
            {
                error = "preflight: " + tileId + " requires existing StaticMeshes.prefab at '"
                    + prefabAsset + "' (request GenerateStaticMeshScene or run a full bake first)";
                return false;
            }
        }

        L2InterludeBakeStep needsTerrainData =
            L2InterludeBakeStep.ConvertTerrainToMesh |
            L2InterludeBakeStep.GenerateDecoLayerMesh;
        if ((steps & needsTerrainData) != 0 && (steps & L2InterludeBakeStep.GenerateTerrain) == 0)
        {
            bool retailMissingHeight = L2TerrainHeightAvailability.TryReadUnavailable(tileId, out _, out _);
            bool convertOnlyShell =
                retailMissingHeight
                && (steps & L2InterludeBakeStep.ConvertTerrainToMesh) != 0
                && (steps & L2InterludeBakeStep.GenerateDecoLayerMesh) == 0;
            if (!convertOnlyShell)
            {
                string terrainPrefab = L2InterludeMapPaths.TerrainPrefabAssetPath(tileId);
                string terrainAbs = Path.GetFullPath(Path.Combine(Application.dataPath, "..", terrainPrefab));
                if (!File.Exists(terrainAbs))
                {
                    error = "preflight: " + tileId + " requires existing terrain prefab at '"
                        + terrainPrefab + "' (request GenerateTerrain or run a full bake first)";
                    return false;
                }
            }
        }

        if ((steps & L2InterludeBakeStep.BuildTileScene) != 0
            && (steps & L2InterludeBakeStep.ConvertTerrainToMesh) == 0)
        {
            string tilePrefab = Path.Combine(L2InterludeMapPaths.TileAssetFolder(tileId), tileId + ".prefab");
            string tileAbs = Path.GetFullPath(Path.Combine(Application.dataPath, "..", tilePrefab));
            if (!File.Exists(tileAbs))
            {
                error = "preflight: " + tileId + " requires existing streamable tile prefab at '"
                    + tilePrefab + "' (request ConvertTerrainToMesh or run a full bake first)";
                return false;
            }
        }

        return true;
    }

    static bool NeedsT3d(L2InterludeBakeStep steps) =>
        (steps & (
            L2InterludeBakeStep.ImportBrushTextures |
            L2InterludeBakeStep.ImportStaticMeshes |
            L2InterludeBakeStep.GenerateStaticMeshScene |
            L2InterludeBakeStep.BuildBrushes |
            L2InterludeBakeStep.BuildSkyBackdrop |
            L2InterludeBakeStep.ImportAmbientSounds |
            L2InterludeBakeStep.BuildAmbientSounds |
            L2InterludeBakeStep.BuildCameras)) != 0;

    static bool NeedsUModelExport(L2InterludeBakeStep steps) =>
        (steps & (
            L2InterludeBakeStep.ImportStaticMeshes |
            L2InterludeBakeStep.BindStaticMeshMaterials)) != 0;
}
#endif