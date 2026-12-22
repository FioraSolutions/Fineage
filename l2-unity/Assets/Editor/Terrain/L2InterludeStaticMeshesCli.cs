#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Rebuild only StaticMeshes.prefab (+ colliders + tile scene) for Interlude tiles from Meta/&lt;tile&gt;.t3d.
/// Unity -batchmode -nographics -quit -executeMethod L2InterludeStaticMeshesCli.RunCli
/// Env: FINEAGE_INTERLUDE_TILES="20_19,20_20,21_19,21_20"
/// </summary>
public static class L2InterludeStaticMeshesCli
{
    public static void RunCli()
    {
        string tiles = Environment.GetEnvironmentVariable("FINEAGE_INTERLUDE_TILES") ?? "20_19,20_20,21_19,21_20";
        var list = tiles.Split(',').Select(t => t.Trim()).Where(t => t.Length > 0).ToList();
        bool ok = true;
        string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
        var bakeResults = new List<L2InterludeTileBakeResult>();
        foreach (string tile in list)
        {
            ApplyTileUModelExportRoot(repo, tile);
            bakeResults.Add(L2InterludeTileBakePipeline.RunSingleTile(
                tile,
                L2InterludeBakeStep.GenerateStaticMeshScene));
        }

        foreach (L2InterludeTileBakeResult r in bakeResults)
        {
            Debug.Log("[StaticMeshesCli] " + string.Join(" | ", r.log));
            if (!r.success)
                throw new InvalidOperationException("[StaticMeshesCli] tile bake failed: " + string.Join(" | ", r.log));
        }
        Debug.Log("[StaticMeshesCli] colliders: " + L2InterludeStaticMeshColliders.Run(list));
        // Water sheets (L2WaterVolumeSurface) live under StaticMeshes.prefab; a fresh prefab drops them.
        Debug.Log("[StaticMeshesCli] " + L2InterludeWaterVolumes.Run(list));
        foreach (var t in list)
            if (!L2InterludeTileSceneCli.BuildScene(t)) { Debug.LogError("[StaticMeshesCli] scene failed " + t); ok = false; }
        AssetDatabase.SaveAssets();
        EditorApplication.Exit(ok ? 0 : 1);
    }

    static void ApplyTileUModelExportRoot(string repoRoot, string tileId)
    {
        string export = Path.Combine(repoRoot, ".work", "umodel-export-" + tileId);
        if (!Directory.Exists(export))
        {
            export = Path.GetFullPath(Path.Combine(repoRoot, "..", "Fineage", ".work", "umodel-export-" + tileId));
        }

        if (!Directory.Exists(export))
        {
            string envExport = Environment.GetEnvironmentVariable(L2InterludeClientSettings.EnvUModelExportRoot);
            if (!string.IsNullOrEmpty(envExport) && Directory.Exists(envExport))
                export = envExport;
        }

        if (!Directory.Exists(export))
        {
            throw new DirectoryNotFoundException("[StaticMeshesCli] missing UModel export root for tile " + tileId
                + " at " + Path.Combine(repoRoot, ".work", "umodel-export-" + tileId)
                + "; run meshes phase or set " + L2InterludeClientSettings.EnvUModelExportRoot);
        }

        Environment.SetEnvironmentVariable(L2InterludeClientSettings.EnvUModelExportRoot, export);
        L2InterludeClientSettings.UModelExportRoot = export;
    }
}
#endif
